using UnityEngine;
using StreetLegends.Core;

namespace StreetLegends.Vehicle
{
    /// <summary>
    /// Builds a complete, drivable car from code: chassis mesh, cabin, aero parts,
    /// four WheelColliders with matching visual wheels, headlights and engine audio.
    /// No external art asset is required, so the project always opens and runs.
    /// Swap this out for authored prefabs later - <see cref="VehicleController"/> does not care.
    /// </summary>
    public static class VehicleFactory
    {
        private static readonly Color PaintFallback = new Color(1f, 0.478f, 0.094f); // sodium amber

        public static VehicleController CreatePlayer(VehicleData data, GameManager game, Transform parent)
        {
            var root = new GameObject("PlayerCar");
            root.transform.SetParent(parent, false);
            root.transform.position = new Vector3(0f, 1.2f, 8f);
            root.tag = "Player"; // built-in tag, used by traffic / police collision logic

            var rb = root.AddComponent<Rigidbody>();
            rb.mass = data.mass;
            rb.drag = 0.02f;
            rb.angularDrag = 0.6f;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            rb.constraints = RigidbodyConstraints.None;

            var controller = root.AddComponent<VehicleController>();
            controller.Data = data;

            BuildBody(root.transform, data, SaveSystem.Data.paintHex);

            var wheels = BuildWheels(root.transform, data);
            controller.WheelFL = wheels[0];
            controller.WheelFR = wheels[1];
            controller.WheelRL = wheels[2];
            controller.WheelRR = wheels[3];

            var nitro = root.AddComponent<NitroSystem>();
            nitro.Configure(data);
            controller.Nitro = nitro;

            var input = root.AddComponent<TouchVehicleInput>();
            controller.Input = input;

            root.AddComponent<StreetLegends.CameraRig.ChaseCamera>().SetTarget(root.transform);
            EngineAudio.Attach(root, data);

            // Trigger volume used by missions / police to detect wrong-way and shortcuts.
            var detector = root.AddComponent<SpeedTrigger>();

            return controller;
        }

        // ---------------------------------------------------------------- body

        private static void BuildBody(Transform root, VehicleData data, string paintHex)
        {
            var paint = ColorUtility.TryParseHtmlString(paintHex, out var c) ? c : PaintFallback;

            var bodyMat = MakeMaterial("SL_Paint", paint, metallic: 0.75f, smoothness: 0.85f);
            var glassMat = MakeMaterial("SL_Glass", new Color(0.05f, 0.07f, 0.09f, 0.85f), 0.2f, 0.95f);
            var trimMat = MakeMaterial("SL_Trim", new Color(0.055f, 0.06f, 0.067f), 0.35f, 0.55f);
            var lightMat = MakeMaterial("SL_Light", new Color(1f, 0.95f, 0.85f), 0f, 0.9f);

            // Lofted chassis: cross sections along Z give a tapered, semi-real silhouette.
            var chassis = BuildLoftedChassis();
            AttachMesh(root, "Chassis", chassis, bodyMat);

            AttachBox(root, "Cabin", new Vector3(0f, 0.72f, -0.25f), new Vector3(1.62f, 0.52f, 1.95f), glassMat);
            AttachBox(root, "Roof", new Vector3(0f, 0.99f, -0.35f), new Vector3(1.5f, 0.06f, 1.5f), bodyMat);
            AttachBox(root, "HoodScoop", new Vector3(0f, 0.62f, 1.25f), new Vector3(0.7f, 0.12f, 0.8f), trimMat);
            AttachBox(root, "FrontSplitter", new Vector3(0f, 0.2f, 2.15f), new Vector3(1.95f, 0.07f, 0.35f), trimMat);
            AttachBox(root, "RearDiffuser", new Vector3(0f, 0.24f, -2.15f), new Vector3(1.9f, 0.1f, 0.3f), trimMat);
            AttachBox(root, "Spoiler", new Vector3(0f, 0.92f, -2.0f), new Vector3(1.85f, 0.06f, 0.34f), trimMat);
            AttachBox(root, "SpoilerStrutL", new Vector3(-0.7f, 0.74f, -2.0f), new Vector3(0.07f, 0.32f, 0.12f), trimMat);
            AttachBox(root, "SpoilerStrutR", new Vector3(0.7f, 0.74f, -2.0f), new Vector3(0.07f, 0.32f, 0.12f), trimMat);

            // Head / tail lights
            AttachBox(root, "HeadlightL", new Vector3(-0.66f, 0.55f, 2.06f), new Vector3(0.5f, 0.16f, 0.08f), lightMat);
            AttachBox(root, "HeadlightR", new Vector3(0.66f, 0.55f, 2.06f), new Vector3(0.5f, 0.16f, 0.08f), lightMat);

            var tailMat = MakeMaterial("SL_Tail", new Color(0.85f, 0.12f, 0.09f), 0f, 0.7f);
            AttachBox(root, "TaillightL", new Vector3(-0.66f, 0.6f, -2.12f), new Vector3(0.5f, 0.14f, 0.07f), tailMat);
            AttachBox(root, "TaillightR", new Vector3(0.66f, 0.6f, -2.12f), new Vector3(0.5f, 0.14f, 0.07f), tailMat);

            // Real light cones (kept off by default for mobile; enabled by WeatherSystem at night)
            var headlightGo = new GameObject("Headlights");
            headlightGo.transform.SetParent(root, false);
            headlightGo.transform.localPosition = new Vector3(0f, 0.6f, 2.1f);
            var headlight = headlightGo.AddComponent<Light>();
            headlight.type = LightType.Spot;
            headlight.spotAngle = 78f;
            headlight.range = 32f;
            headlight.intensity = 0f;
            headlight.color = new Color(1f, 0.94f, 0.82f);
            headlightGo.SetActive(true);

            // Nitro flame sockets (billboards enabled while boosting)
            var flameMat = MakeMaterial("SL_NitroFlame", new Color(0.35f, 0.75f, 1f), 0f, 1f);
            AttachBox(root, "ExhaustL", new Vector3(-0.45f, 0.34f, -2.2f), new Vector3(0.14f, 0.14f, 0.2f), trimMat);
            AttachBox(root, "ExhaustR", new Vector3(0.45f, 0.34f, -2.2f), new Vector3(0.14f, 0.14f, 0.2f), trimMat);
            AttachBox(root, "NitroFlameL", new Vector3(-0.45f, 0.34f, -2.36f), new Vector3(0.1f, 0.1f, 0.34f), flameMat).SetActive(false);
            AttachBox(root, "NitroFlameR", new Vector3(0.45f, 0.34f, -2.36f), new Vector3(0.1f, 0.1f, 0.34f), flameMat).SetActive(false);

            // Box collider approximating the chassis for hit detection with traffic.
            var box = root.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, 0.55f, 0f);
            box.size = new Vector3(1.95f, 1.1f, 4.4f);
        }

        /// <summary>
        /// Builds a tapered chassis: sections define half-width, floor and roof height at a
        /// given Z. Front is narrow and low, rear is wide - a simple but readable car body.
        /// </summary>
        private static Mesh BuildLoftedChassis()
        {
            Vector2[] section = // x = half width, y = top height (floor is constant)
            {
                new Vector2(0.80f, 0.58f), // front bumper  z = +2.2
                new Vector2(0.95f, 0.72f), // nose
                new Vector2(0.99f, 0.78f), // front wheel arch
                new Vector2(0.97f, 0.76f), // mid
                new Vector2(0.99f, 0.80f), // rear arch
                new Vector2(0.93f, 0.74f), // tail
                new Vector2(0.82f, 0.62f), // rear bumper
            };

            const float floorY = 0.28f;
            float length = 4.4f;
            float step = length / (section.Length - 1);
            float startZ = length * 0.5f;

            var verts = new Vector3[section.Length * 4];
            var normals = new Vector3[section.Length * 4];
            var uvs = new Vector2[section.Length * 4];

            for (int i = 0; i < section.Length; i++)
            {
                float z = startZ - i * step;
                float hw = section[i].x;
                float top = section[i].y;

                verts[i * 4 + 0] = new Vector3(-hw, floorY, z);
                verts[i * 4 + 1] = new Vector3(-hw, top, z);
                verts[i * 4 + 2] = new Vector3(hw, top, z);
                verts[i * 4 + 3] = new Vector3(hw, floorY, z);

                for (int k = 0; k < 4; k++)
                {
                    normals[i * 4 + k] = Vector3.up;
                    uvs[i * 4 + k] = new Vector2(k * 0.25f, i / (float)(section.Length - 1));
                }
            }

            var tris = new System.Collections.Generic.List<int>();
            for (int i = 0; i < section.Length - 1; i++)
            {
                int a = i * 4;
                int b = (i + 1) * 4;

                // left side, right side, top
                AddQuad(tris, a + 0, b + 0, b + 1, a + 1);
                AddQuad(tris, a + 3, a + 2, b + 2, b + 3);
                AddQuad(tris, a + 1, b + 1, b + 2, a + 2);
                // underside
                AddQuad(tris, a + 0, a + 3, b + 3, b + 0);
            }

            // front + rear caps
            AddQuad(tris, 0, 1, 2, 3);
            int last = (section.Length - 1) * 4;
            AddQuad(tris, last + 3, last + 2, last + 1, last + 0);

            var mesh = new Mesh { name = "SL_Chassis" };
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            return mesh;
        }

        private static void AddQuad(System.Collections.Generic.List<int> tris,
                                    int a, int b, int c, int d)
        {
            tris.Add(a); tris.Add(b); tris.Add(c);
            tris.Add(a); tris.Add(c); tris.Add(d);
        }

        private static GameObject AttachMesh(Transform parent, string name, Mesh mesh, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var filter = go.AddComponent<MeshFilter>();
            var renderer = go.AddComponent<MeshRenderer>();
            filter.sharedMesh = mesh;
            renderer.sharedMaterial = mat;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            renderer.receiveShadows = true;
            return go;
        }

        private static GameObject AttachBox(Transform parent, string name, Vector3 localPos,
                                            Vector3 size, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = size;

            var col = go.GetComponent<Collider>();
            if (col != null) Object.Destroy(col);

            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            return go;
        }

        // ---------------------------------------------------------------- wheels

        private static WheelCollider[] BuildWheels(Transform root, VehicleData data)
        {
            var tireMat = MakeMaterial("SL_Tire", new Color(0.07f, 0.07f, 0.075f), 0f, 0.25f);
            var rimMat = MakeMaterial("SL_Rim", new Color(0.72f, 0.73f, 0.75f), 0.9f, 0.85f);

            var layout = new[]
            {
                new { name = "Wheel_FL", pos = new Vector3(-0.86f, 0.36f, 1.42f), steer = true,  motor = false },
                new { name = "Wheel_FR", pos = new Vector3( 0.86f, 0.36f, 1.42f), steer = true,  motor = false },
                new { name = "Wheel_RL", pos = new Vector3(-0.88f, 0.36f, -1.45f), steer = false, motor = true  },
                new { name = "Wheel_RR", pos = new Vector3( 0.88f, 0.36f, -1.45f), steer = false, motor = true  },
            };

            var colliders = new WheelCollider[4];
            for (int i = 0; i < layout.Length; i++)
            {
                var anchor = new GameObject(layout[i].name);
                anchor.transform.SetParent(root, false);
                anchor.transform.localPosition = layout[i].pos;

                var wc = anchor.AddComponent<WheelCollider>();
                wc.radius = 0.34f;
                wc.suspensionDistance = 0.24f;
                wc.mass = 22f;
                wc.wheelDampingRate = 0.35f;
                wc.suspensionSpring = new JointSpring
                {
                    spring = 32000f,
                    damper = 3400f,
                    targetPosition = 0.5f
                };
                wc.forwardFriction = FrictionCurve(data.gripFront);
                wc.sidewaysFriction = FrictionCurve(layout[i].motor ? data.EffectiveGripRear : data.gripFront);
                wc.forceAppPointDistance = 0.25f;

                var visual = BuildWheelVisual(anchor.transform, tireMat, rimMat);
                var driver = anchor.AddComponent<WheelVisual>();
                driver.Bind(wc, visual, layout[i].steer, layout[i].motor);

                colliders[i] = wc;
            }

            return colliders;
        }

        private static WheelFrictionCurve FrictionCurve(float grip)
        {
            return new WheelFrictionCurve
            {
                extremumSlip = 0.4f,
                extremumValue = 1f,
                asymptoteSlip = 0.8f,
                asymptoteValue = 0.9f,
                stiffness = 1f + grip
            };
        }

        private static Transform BuildWheelVisual(Transform anchor, Material tireMat, Material rimMat)
        {
            var visual = new GameObject("Visual");
            visual.transform.SetParent(anchor, false);
            visual.transform.localPosition = Vector3.zero;

            var tire = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            tire.name = "Tire";
            tire.transform.SetParent(visual.transform, false);
            tire.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            tire.transform.localScale = new Vector3(0.68f, 0.11f, 0.68f);
            Object.Destroy(tire.GetComponent<Collider>());
            tire.GetComponent<MeshRenderer>().sharedMaterial = tireMat;

            var rim = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            rim.name = "Rim";
            rim.transform.SetParent(visual.transform, false);
            rim.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            rim.transform.localScale = new Vector3(0.44f, 0.13f, 0.44f);
            Object.Destroy(rim.GetComponent<Collider>());
            rim.GetComponent<MeshRenderer>().sharedMaterial = rimMat;

            return visual.transform;
        }

        // ---------------------------------------------------------------- helpers

        public static Material MakeMaterial(string name, Color color, float metallic, float smoothness)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");

            var mat = new Material(shader) { name = name, color = color };
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", smoothness);
            return mat;
        }

        /// <summary>Re-applies the garage paint without rebuilding the car.</summary>
        public static void ApplyPaint(GameObject carRoot, string paintHex)
        {
            if (carRoot == null) return;
            var color = ColorUtility.TryParseHtmlString(paintHex, out var c) ? c : PaintFallback;
            foreach (var renderer in carRoot.GetComponentsInChildren<MeshRenderer>())
            {
                if (renderer.sharedMaterial != null && renderer.sharedMaterial.name == "SL_Paint")
                {
                    var mat = renderer.material; // instance
                    if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
                    mat.color = color;
                }
            }
        }
    }

    /// <summary>Small component kept separate so missions can measure speed without polling physics.</summary>
    public sealed class SpeedTrigger : MonoBehaviour
    {
        public float PeakSpeedKmh { get; private set; }

        private VehicleController _vehicle;

        private void Awake() => _vehicle = GetComponent<VehicleController>();

        private void Update()
        {
            if (_vehicle != null && _vehicle.SpeedKmh > PeakSpeedKmh)
                PeakSpeedKmh = _vehicle.SpeedKmh;
        }
    }
}
