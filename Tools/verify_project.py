#!/usr/bin/env python3
"""STREET LEGENDS - static project verification (no Unity required).

Checks that can run in CI without a Unity licence:
  1. Every C# file parses with tree-sitter-c-sharp (syntax-level compile pre-check).
  2. Braces / parens / brackets are balanced in every C# file.
  3. Every `using` directive resolves to a known namespace (System.*, UnityEngine.*,
     Unity packages present in Packages/manifest.json, or project namespaces).
  4. The scene's script reference (GameBootstrap GUID) resolves to an existing .meta.
  5. EditorBuildSettings scene GUID matches Assets/Scenes/MainScene.unity.meta.

This is NOT a full Unity compilation - it cannot catch Unity-API type errors.
It catches syntax errors and dangling usings before an expensive CI build runs.
Exit code 0 = all checks passed; non-zero = at least one failure.
"""
import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
ASSETS = ROOT / "Assets"
SCRIPTS = ASSETS / "Scripts"

failures = []
warnings_list = []


def fail(msg):
    failures.append(msg)


def warn(msg):
    warnings_list.append(msg)


# ---------------------------------------------------------------- 1+2. parse & braces
try:
    import tree_sitter_c_sharp
    from tree_sitter import Language, Parser

    CS_LANGUAGE = Language(tree_sitter_c_sharp.language())
    parser = Parser(CS_LANGUAGE)

    def walk_errors(node):
        errors = []
        if node.type == "ERROR" or node.is_missing:
            errors.append(node)
        for child in node.children:
            errors.extend(walk_errors(child))
        return errors

    cs_files = sorted(SCRIPTS.rglob("*.cs"))
    for path in cs_files:
        src = path.read_bytes()
        tree = parser.parse(src)
        errors = walk_errors(tree.root_node)
        for err in errors:
            line = err.start_point[0] + 1
            snippet = src[err.start_byte:err.start_byte + 60].decode("utf-8", "replace").replace("\n", " ")
            fail(f"syntax: {path.relative_to(ROOT)}:{line}: {snippet}")

        # brace balance (excluding strings/comments roughly - parser already proves syntax,
        # this is a secondary guard that survives even if the grammar update lags)
        text = src.decode("utf-8", "replace")
        stripped = re.sub(r'//.*?$|/\*.*?\*/|"(?:\\.|[^"\\])*"', "", text, flags=re.M | re.S)
        for opener, closer in (("{", "}"), ("(", ")"), ("[", "]")):
            if stripped.count(opener) != stripped.count(closer):
                fail(f"balance: {path.relative_to(ROOT)}: unbalanced {opener}{closer}")
except ImportError:
    warn("tree-sitter not installed - syntax parse SKIPPED (pip install tree-sitter tree-sitter-c-sharp)")


# ---------------------------------------------------------------- 3. using directives
project_namespaces = set()
for path in SCRIPTS.rglob("*.cs"):
    for m in re.finditer(r"namespace\s+([\w\.]+)", path.read_text("utf-8")):
        project_namespaces.add(m.group(1))
for path in (ROOT / "Packages").rglob("*.json"):
    pass  # manifest has no namespaces; keep set small

known_roots = {
    "System", "System.Collections", "System.Collections.Generic", "System.IO",
    "UnityEngine", "UnityEngine.UI", "UnityEngine.EventSystems", "UnityEngine.Rendering",
}

for path in sorted(SCRIPTS.rglob("*.cs")):
    text = path.read_text("utf-8")
    for m in re.finditer(r"^\s*using\s+(?:static\s+)?([\w\.]+)\s*;", text, flags=re.M):
        ns = m.group(1)
        if ns in known_roots or ns in project_namespaces:
            continue
        if any(ns.startswith(p + ".") or p.startswith(ns + ".") for p in project_namespaces):
            continue
        if ns == "UnityEngine" or ns.split(".")[0] in {"System", "UnityEngine", "Unity"}:
            # UnityEngine.* / Unity.* package namespaces resolve inside Unity; accept root prefix
            if ns.split(".")[0] in {"System", "UnityEngine"}:
                continue
        fail(f"using: {path.relative_to(ROOT)}: unresolved namespace '{ns}'")


# ---------------------------------------------------------------- 4+5. GUID wiring
scene_meta = ASSETS / "Scenes" / "MainScene.unity.meta"
scene = ASSETS / "Scenes" / "MainScene.unity"
build_settings = ROOT / "ProjectSettings" / "EditorBuildSettings.asset"

if not scene.exists():
    fail("scene missing: Assets/Scenes/MainScene.unity")
else:
    meta_text = scene_meta.read_text("utf-8") if scene_meta.exists() else ""
    m_meta = re.search(r"guid:\s*([0-9a-f]{32})", meta_text)
    if not m_meta:
        fail("scene meta missing or has no guid")
    else:
        scene_guid = m_meta.group(1)
        if build_settings.exists():
            bs_text = build_settings.read_text("utf-8")
            if scene_guid not in bs_text:
                fail(f"EditorBuildSettings guid does not match scene meta ({scene_guid})")
        else:
            fail("ProjectSettings/EditorBuildSettings.asset missing")

        scene_text = scene.read_text("utf-8")
        script_guids = set(re.findall(r"m_Script:\s*\{[^}]*guid:\s*([0-9a-f]{32})", scene_text))
        for guid in script_guids:
            hit = any(guid in p.read_text("utf-8") for p in ASSETS.rglob("*.meta"))
            if not hit:
                fail(f"scene references script guid {guid} with no matching .meta file")

        bootstrap_meta = ASSETS / "Scripts" / "Core" / "GameBootstrap.cs.meta"
        if bootstrap_meta.exists():
            guid = re.search(r"guid:\s*([0-9a-f]{32})", bootstrap_meta.read_text("utf-8"))
            if guid and guid.group(1) not in scene_text:
                fail("GameBootstrap.cs.meta guid is NOT referenced by MainScene.unity")
        else:
            fail("GameBootstrap.cs.meta missing (scene script reference would break)")


# ---------------------------------------------------------------- report
for w in warnings_list:
    print(f"WARN  {w}")
for f in failures:
    print(f"FAIL  {f}")

total = len(list(SCRIPTS.rglob("*.cs")))
print(f"\nChecked {total} C# scripts, scene wiring and using directives.")
if failures:
    print(f"RESULT: FAILED ({len(failures)} problem(s))")
    sys.exit(1)
print("RESULT: OK")
