using System.Collections.Generic;
using UnityEngine;
using StreetLegends.Vehicle;

namespace StreetLegends.World
{
    /// <summary>
    /// Procedurally builds the driveable world: ground, a closed circuit of road segments
    /// with lane markings, city blocks, mountain backdrop, street lights and checkpoints.
    ///
    /// Everything is generated at startup from one waypoint loop, which means:
    ///  - no external scene or mesh assets are required
    ///  - traffic, police and missions all share the same road graph
    ///  - the whole world is one static batch of meshes per material (cheap draw calls)
    /// </summary>
    public sealed class WorldBuilder : MonoBehaviour
    {
        [Header("Generated at runtime")]
        public Transform[] Checkpoints;
        public Vector3[] RoadPath;
        public float TrackLength { get; private set; }
        public Vector3 SpawnPoint { get; private set; }
        public Quaternion SpawnRotation { get; private set; }

        private static readonly Color Asphalt = new Color(0.116f, 0.121f, 0.13f);
        private static readonly Color LanePaint = new Color(0.88f, 0.86f, 0.8f);
        private static readonly Color Concrete = new Color(0.36f, 0.35f, 0.34f);

        public static WorldBuilder Build(Transform parent)
        {
            var go = new GameObject("World");
            go.transform.SetParent(parent, false);
            var world = go.AddComponent<WorldBuilder>();
            world.Generate();
            return world;
        }

        private void Generate()
        {
            Vector3[] path = BuildCircuitPath();
            RoadPath = path;
            TrackLength = ComputeLength(path);

            BuildGround();
            BuildRoad(path);
            BuildCityBlocks(path);
            BuildBackdrop();
            BuildStreetLights(path);
            BuildCheckpoints(path);

            SpawnPoint = path[0] + Vector3.up * 0.9f;
            Vector3 dir = (path[1] - path[0]).normalized;
            SpawnRotation = Quaternion.LookRotation(dir, Vector3.up);
        }

        // ------------------------------------------------------------ road graph

        /// <summary>
        /// A closed circuit: long straights, one hairpin, one sweeping bend and an
        /// elevation change so the suspension has something to do.
        /// </summary>
        private static Vector3[] BuildCircuitPath()
        {
            var anchors = new[]
            {
                new Vector3(0f, 0f, 0f),
                new Vector3(0f, 0f, 240f),
                new Vector3(10f, 3f, 360f),
                new Vector3(120f, 6f, 430f),
                new Vector3(250f, 6f, 400f),
                new Vector3(320f, 3f, 300f),
                new Vector3(300f, 0f, 170f),
                new Vector3(220f, -2f, 90f),
                new Vector3(120f, -2f, 60f),
                new Vector3(60f, 0f, 90f),
                new Vector3(30f, 0f, 60f),
            };

            // Catmull-Rom resample for smooth, drivable curves.
            var result = new List<Vector3>(anchors.Length * 10);
            for (int i = 0; i < anchors.Length; i++)
            {
                Vector3 p0 = anchors[(i - 1 + anchors.Length) % anchors.Length];
                Vector3 p1 = anchors[i];
                Vector3 p2 = anchors[(i + 1) % anchors.Length];
                Vector3 p3 = anchors[(i + 2) % anchors.Length];

                const int steps = 12;
                for (int s = 0; s < steps; s++)
                {
                    float t = s / (float)steps;
                    result.Add(CatmullRom(p0, p1, p2, p3, t));
                }
            }

            return result.ToArray();
        }

        private static Vector3 CatmullRom(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
        {
            float t2 = t * t;
            float t3 = t2 * t;
            return 0.5f * ((2f * p1) + (-p0 + p2) * t +
                           (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 +
                           (-p0 + 3f * p1 - 3f * p2 + p3) * t3);
        }

        private static float ComputeLength(Vector3[] path)
        {
            float total = 0f;
            for (int i = 0; i < path.Length; i++)
                total += Vector3.Distance(path[i], path[(i + 1) % path.Length]);
            return total;
        }

        // ------------------------------------------------------------ geometry

        private void BuildGround()
        {
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Ground";
            ground.transform.SetParent(transform, false);
            ground.transform.localScale = new Vector3(120f, 1f, 120f); // 1200 x 1200 m
            ground.transform.position = new Vector3(150f, -0.05f, 200f);
            ground.GetComponent<MeshRenderer>().sharedMaterial =
                VehicleFactory.MakeMaterial("SL_Ground", new Color(0.145f, 0.15f, 0.14f), 0f, 0.15f);
        }

        private void BuildRoad(Vector3[] path)
        {
            const float halfWidth = 7.5f;
            var verts = new List<Vector3>(path.Length * 4);
            var uvs = new List<Vector2>(path.Length * 4);
            var tris = new List<int>(path.Length * 6);

            for (int i = 0; i < path.Length; i++)
            {
                Vector3 point = path[i];
                Vector3 next = path[(i + 1) % path.Length];
                Vector3 tangent = (next - point).normalized;
                Vector3 side = Vector3.Cross(Vector3.up, tangent).normalized;

                verts.Add(point - side * halfWidth + Vector3.up * 0.02f);
                verts.Add(point + side * halfWidth + Vector3.up * 0.02f);
                verts.Add(point - side * (halfWidth + 2.6f) + Vector3.up * 0.06f);
                verts.Add(point + side * (halfWidth + 2.6f) + Vector3.up * 0.06f);

                float v = i / 4f;
                uvs.Add(new Vector2(0f, v));
                uvs.Add(new Vector2(1f, v));
                uvs.Add(new Vector2(-0.35f, v));
                uvs.Add(new Vector2(1.35f, v));

                if (i < path.Length - 1)
                {
                    int a = i * 4;
                    int b = (i + 1) * 4;
                    // road surface
                    tris.Add(a); tris.Add(b); tris.Add(b + 1);
                    tris.Add(a); tris.Add(b + 1); tris.Add(a + 1);
                    // shoulders
                    tris.Add(a + 2); tris.Add(b + 2); tris.Add(b);
                    tris.Add(a + 2); tris.Add(b); tris.Add(a);
                    tris.Add(a + 1); tris.Add(b + 1); tris.Add(b + 3);
                    tris.Add(a + 1); tris.Add(b + 3); tris.Add(a + 3);
                }
            }

            // close the loop
            int last = (path.Length - 1) * 4;
            tris.Add(last); tris.Add(0); tris.Add(1);
            tris.Add(last); tris.Add(1); tris.Add(last + 1);
            tris.Add(last + 2); tris.Add(2); tris.Add(0);
            tris.Add(last + 2); tris.Add(0); tris.Add(last);
            tris.Add(last + 1); tris.Add(1); tris.Add(3);
            tris.Add(last + 1); tris.Add(3); tris.Add(last + 3);

            var mesh = new Mesh { name = "SL_Road" };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();

            var road = new GameObject("Road");
            road.transform.SetParent(transform, false);
            road.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = road.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = VehicleFactory.MakeMaterial("SL_Road", Asphalt, 0f, 0.55f);

            BuildLaneMarks(path, halfWidth);
        }

        private void BuildLaneMarks(Vector3[] path, float halfWidth)
        {
            var verts = new List<Vector3>();
            var tris = new List<int>();

            for (int i = 0; i < path.Length; i += 3)
            {
                Vector3 point = path[i];
                Vector3 next = path[(i + 1) % path.Length];
                Vector3 tangent = (next - point).normalized;
                Vector3 side = Vector3.Cross(Vector3.up, tangent).normalized;

                if (i % 9 == 0)
                {
                    // dashed centre line
                    Vector3 a = point + Vector3.up * 0.04f - tangent * 2.5f;
                    Vector3 b = point + Vector3.up * 0.04f + tangent * 2.5f;
                    int start = verts.Count;
                    verts.Add(a - side * 0.14f);
                    verts.Add(a + side * 0.14f);
                    verts.Add(b + side * 0.14f);
                    verts.Add(b - side * 0.14f);
                    tris.Add(start); tris.Add(start + 1); tris.Add(start + 2);
                    tris.Add(start); tris.Add(start + 2); tris.Add(start + 3);
                }

                if (i % 6 == 0)
                {
                    // edge lines
                    foreach (float sign in new[] { -1f, 1f })
                    {
                        Vector3 centre = point + side * (halfWidth - 0.5f) * sign + Vector3.up * 0.04f;
                        int start = verts.Count;
                        verts.Add(centre - side * 0.16f - tangent * 1.4f);
                        verts.Add(centre + side * 0.16f - tangent * 1.4f);
                        verts.Add(centre + side * 0.16f + tangent * 1.4f);
                        verts.Add(centre - side * 0.16f + tangent * 1.4f);
                        tris.Add(start); tris.Add(start + 1); tris.Add(start + 2);
                        tris.Add(start); tris.Add(start + 2); tris.Add(start + 3);
                    }
                }
            }

            var mesh = new Mesh { name = "SL_LaneMarks" };
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();

            var go = new GameObject("LaneMarks");
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial =
                VehicleFactory.MakeMaterial("SL_LanePaint", LanePaint, 0f, 0.4f);
        }

        private void BuildCityBlocks(Vector3[] path)
        {
            var blockMat = VehicleFactory.MakeMaterial("SL_Building", new Color(0.23f, 0.24f, 0.26f), 0f, 0.35f);
            var windowMat = VehicleFactory.MakeMaterial("SL_Window",
                new Color(0.95f, 0.78f, 0.45f), 0f, 0.9f);
            if (windowMat.HasProperty("_EmissionColor"))
            {
                windowMat.EnableKeyword("_EMISSION");
                windowMat.SetColor("_EmissionColor", new Color(0.95f, 0.72f, 0.35f) * 0.7f);
            }

            var blocks = new GameObject("CityBlocks");
            blocks.transform.SetParent(transform, false);

            // Deterministic scatter: buildings hug the outside of the circuit.
            var random = new System.Random(1971);
            for (int i = 0; i < 90; i++)
            {
                int index = random.Next(path.Length);
                Vector3 point = path[index];
                Vector3 tangent = (path[(index + 1) % path.Length] - point).normalized;
                Vector3 side = Vector3.Cross(Vector3.up, tangent).normalized;
                float sign = i % 2 == 0 ? 1f : -1f;

                float offset = 22f + (float)random.NextDouble() * 55f;
                float width = 8f + (float)random.NextDouble() * 16f;
                float depth = 8f + (float)random.NextDouble() * 16f;
                float height = 8f + (float)random.NextDouble() * 42f;

                Vector3 position = point + side * offset * sign;
                position.y = point.y;

                var building = GameObject.CreatePrimitive(PrimitiveType.Cube);
                building.name = "Block";
                building.transform.SetParent(blocks.transform, false);
                building.transform.position = position + Vector3.up * (height * 0.5f);
                building.transform.localScale = new Vector3(width, height, depth);
                building.transform.rotation = Quaternion.LookRotation(tangent);
                building.GetComponent<MeshRenderer>().sharedMaterial = blockMat;
                SetStatic(building);

                // window strip
                var strip = GameObject.CreatePrimitive(PrimitiveType.Cube);
                strip.name = "Windows";
                strip.transform.SetParent(building.transform, false);
                strip.transform.localPosition = new Vector3(0f, 0.1f, 0.52f);
                strip.transform.localScale = new Vector3(0.85f, 0.7f, 0.03f);
                Object.Destroy(strip.GetComponent<Collider>());
                strip.GetComponent<MeshRenderer>().sharedMaterial = windowMat;
            }

            // Trackside barriers: cheap, readable, and they stop the car leaving the world.
            var barrierMat = VehicleFactory.MakeMaterial("SL_Barrier", Concrete, 0f, 0.6f);
            var barriers = new GameObject("Barriers");
            barriers.transform.SetParent(transform, false);
            for (int i = 0; i < path.Length; i += 6)
            {
                Vector3 point = path[i];
                Vector3 tangent = (path[(i + 1) % path.Length] - point).normalized;
                Vector3 side = Vector3.Cross(Vector3.up, tangent).normalized;

                foreach (float sign in new[] { -1f, 1f })
                {
                    var barrier = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    barrier.name = "Barrier";
                    barrier.transform.SetParent(barriers.transform, false);
                    barrier.transform.position = point + side * 11.5f * sign + Vector3.up * 0.55f;
                    barrier.transform.rotation = Quaternion.LookRotation(tangent);
                    barrier.transform.localScale = new Vector3(0.4f, 1.1f, 9.5f);
                    barrier.GetComponent<MeshRenderer>().sharedMaterial = barrierMat;
                    SetStatic(barrier);
                }
            }
        }

        private void BuildBackdrop()
        {
            var mountainMat = VehicleFactory.MakeMaterial("SL_Mountain", new Color(0.19f, 0.2f, 0.22f), 0f, 0.1f);
            var mountains = new GameObject("Backdrop");
            mountains.transform.SetParent(transform, false);

            var random = new System.Random(4242);
            for (int i = 0; i < 14; i++)
            {
                float angle = i / 14f * Mathf.PI * 2f;
                float radius = 520f + (float)random.NextDouble() * 120f;
                var peak = GameObject.CreatePrimitive(PrimitiveType.Cube);
                peak.name = "Peak";
                peak.transform.SetParent(mountains.transform, false);
                peak.transform.position = new Vector3(150f + Mathf.Cos(angle) * radius, 30f, 200f + Mathf.Sin(angle) * radius);
                peak.transform.localScale = new Vector3(160f, 90f + (float)random.NextDouble() * 120f, 160f);
                peak.transform.rotation = Quaternion.Euler(0f, angle * Mathf.Rad2Deg, 0f);
                Object.Destroy(peak.GetComponent<Collider>());
                peak.GetComponent<MeshRenderer>().sharedMaterial = mountainMat;
                SetStatic(peak);
            }
        }

        private void BuildStreetLights(Vector3[] path)
        {
            var poleMat = VehicleFactory.MakeMaterial("SL_Pole", new Color(0.16f, 0.16f, 0.17f), 0.4f, 0.5f);
            var bulbMat = VehicleFactory.MakeMaterial("SL_Bulb", new Color(1f, 0.72f, 0.35f), 0f, 0.9f);
            if (bulbMat.HasProperty("_EmissionColor"))
            {
                bulbMat.EnableKeyword("_EMISSION");
                bulbMat.SetColor("_EmissionColor", new Color(1f, 0.66f, 0.28f) * 2.2f);
            }

            var lights = new GameObject("StreetLights");
            lights.transform.SetParent(transform, false);

            // Only a handful of real point lights (mobile budget); the rest are emissive.
            const int realLightBudget = 8;
            int realLights = 0;

            for (int i = 0; i < path.Length; i += 24)
            {
                Vector3 point = path[i];
                Vector3 tangent = (path[(i + 1) % path.Length] - point).normalized;
                Vector3 side = Vector3.Cross(Vector3.up, tangent).normalized;
                Vector3 basePos = point + side * 10.5f;

                var pole = new GameObject("Pole");
                pole.transform.SetParent(lights.transform, false);
                pole.transform.position = basePos + Vector3.up * 4f;
                pole.transform.rotation = Quaternion.LookRotation(tangent);

                var shaft = GameObject.CreatePrimitive(PrimitiveType.Cube);
                shaft.transform.SetParent(pole.transform, false);
                shaft.transform.localScale = new Vector3(0.18f, 8f, 0.18f);
                Object.Destroy(shaft.GetComponent<Collider>());
                shaft.GetComponent<MeshRenderer>().sharedMaterial = poleMat;

                var arm = GameObject.CreatePrimitive(PrimitiveType.Cube);
                arm.transform.SetParent(pole.transform, false);
                arm.transform.localPosition = new Vector3(0f, 3.9f, -1.6f);
                arm.transform.localScale = new Vector3(0.14f, 0.14f, 3.4f);
                Object.Destroy(arm.GetComponent<Collider>());
                arm.GetComponent<MeshRenderer>().sharedMaterial = poleMat;

                var bulb = GameObject.CreatePrimitive(PrimitiveType.Cube);
                bulb.transform.SetParent(pole.transform, false);
                bulb.transform.localPosition = new Vector3(0f, 3.75f, -3.2f);
                bulb.transform.localScale = new Vector3(0.6f, 0.12f, 1.1f);
                Object.Destroy(bulb.GetComponent<Collider>());
                bulb.GetComponent<MeshRenderer>().sharedMaterial = bulbMat;

                if (realLights < realLightBudget)
                {
                    var lightGo = new GameObject("PointLight");
                    lightGo.transform.SetParent(pole.transform, false);
                    lightGo.transform.localPosition = new Vector3(0f, 3.5f, -3.2f);
                    var light = lightGo.AddComponent<Light>();
                    light.type = LightType.Point;
                    light.color = new Color(1f, 0.72f, 0.4f);
                    light.intensity = 1.4f;
                    light.range = 22f;
                    light.shadows = LightShadows.None; // mobile: no extra shadow casters
                    realLights++;
                }
            }
        }

        private void BuildCheckpoints(Vector3[] path)
        {
            const int checkpointCount = 8;
            var parent = new GameObject("Checkpoints").transform;
            parent.SetParent(transform, false);

            var checkpoints = new Transform[checkpointCount];
            var archMat = VehicleFactory.MakeMaterial("SL_Checkpoint", new Color(1f, 0.478f, 0.094f), 0f, 0.8f);
            if (archMat.HasProperty("_EmissionColor"))
            {
                archMat.EnableKeyword("_EMISSION");
                archMat.SetColor("_EmissionColor", new Color(1f, 0.45f, 0.08f) * 1.6f);
            }

            for (int i = 0; i < checkpointCount; i++)
            {
                int index = Mathf.RoundToInt(i * (path.Length - 1) / checkpointCount);
                Vector3 point = path[index];
                Vector3 tangent = (path[(index + 1) % path.Length] - point).normalized;
                Quaternion rotation = Quaternion.LookRotation(tangent, Vector3.up);

                var marker = new GameObject($"Checkpoint_{i:D2}");
                marker.transform.SetParent(parent, false);
                marker.transform.SetPositionAndRotation(point, rotation);

                // Left / right post + lintel: readable arch without an asset.
                CreateArchPart(marker.transform, new Vector3(-8.5f, 3f, 0f), new Vector3(0.4f, 6f, 0.4f), archMat);
                CreateArchPart(marker.transform, new Vector3(8.5f, 3f, 0f), new Vector3(0.4f, 6f, 0.4f), archMat);
                CreateArchPart(marker.transform, new Vector3(0f, 6.1f, 0f), new Vector3(17.4f, 0.45f, 0.45f), archMat);

                var trigger = marker.AddComponent<SphereCollider>();
                trigger.isTrigger = true;
                trigger.radius = 12f;
                trigger.center = new Vector3(0f, 2f, 0f);

                checkpoints[i] = marker.transform;
            }

            Checkpoints = checkpoints;
        }

        private static void CreateArchPart(Transform parent, Vector3 localPos, Vector3 scale, Material mat)
        {
            var part = GameObject.CreatePrimitive(PrimitiveType.Cube);
            part.name = "ArchPart";
            part.transform.SetParent(parent, false);
            part.transform.localPosition = localPos;
            part.transform.localScale = scale;
            part.GetComponent<MeshRenderer>().sharedMaterial = mat;
            SetStatic(part);
        }

        private static void SetStatic(GameObject go)
        {
            go.isStatic = true;
        }

        /// <summary>Closest point on the road graph - used by traffic and police AI.</summary>
        public Vector3 ClosestRoadPoint(Vector3 worldPosition, out Vector3 tangent)
        {
            float best = float.MaxValue;
            Vector3 bestPoint = Vector3.zero;
            Vector3 bestTangent = Vector3.forward;

            for (int i = 0; i < RoadPath.Length; i++)
            {
                float d = (RoadPath[i] - worldPosition).sqrMagnitude;
                if (d >= best) continue;
                best = d;
                bestPoint = RoadPath[i];
                int next = (i + 1) % RoadPath.Length;
                bestTangent = (RoadPath[next] - RoadPath[i]).normalized;
            }

            tangent = bestTangent;
            return bestPoint;
        }

        /// <summary>Sample the road at a normalised length (0..1) - used by race missions.</summary>
        public void SamplePath(float t, out Vector3 position, out Quaternion rotation)
        {
            if (RoadPath == null || RoadPath.Length == 0)
            {
                position = Vector3.zero;
                rotation = Quaternion.identity;
                return;
            }

            float clamped = Mathf.Repeat(t, 1f);
            int index = Mathf.Min(RoadPath.Length - 1, Mathf.FloorToInt(clamped * RoadPath.Length));
            int next = (index + 1) % RoadPath.Length;
            position = RoadPath[index];
            rotation = Quaternion.LookRotation((RoadPath[next] - RoadPath[index]).normalized, Vector3.up);
        }
    }
}
