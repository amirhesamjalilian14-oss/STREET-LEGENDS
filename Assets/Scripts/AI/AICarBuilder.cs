using UnityEngine;
using StreetLegends.Vehicle;

namespace StreetLegends.AI
{
    /// <summary>
    /// Shared procedural builder for non-player cars (traffic + police).
    /// Deliberately lighter than <see cref="VehicleFactory"/>: no WheelColliders, no audio,
    /// no suspension - these cars are kinematic route followers.
    /// </summary>
    public static class AICarBuilder
    {
        public struct Spec
        {
            public Color paint;
            public Color accent;
            public bool emergencyLights;
            public float length;
            public float width;
        }

        public static Spec Traffic(int seed)
        {
            var random = new System.Random(seed);
            Color[] palette =
            {
                new Color(0.75f, 0.75f, 0.77f),
                new Color(0.18f, 0.2f, 0.24f),
                new Color(0.55f, 0.56f, 0.58f),
                new Color(0.36f, 0.12f, 0.12f),
                new Color(0.16f, 0.26f, 0.36f),
                new Color(0.82f, 0.8f, 0.74f),
            };

            return new Spec
            {
                paint = palette[random.Next(palette.Length)],
                accent = new Color(0.08f, 0.08f, 0.09f),
                emergencyLights = false,
                length = 4.2f + (float)random.NextDouble() * 1.1f,
                width = 1.8f + (float)random.NextDouble() * 0.2f
            };
        }

        public static Spec Police() => new Spec
        {
            paint = new Color(0.1f, 0.11f, 0.13f),
            accent = new Color(0.92f, 0.92f, 0.94f),
            emergencyLights = true,
            length = 4.7f,
            width = 1.95f
        };

        public static GameObject Build(string name, Spec spec, Transform parent)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);

            var paintMat = VehicleFactory.MakeMaterial(name + "_Paint", spec.paint, 0.6f, 0.8f);
            var glassMat = VehicleFactory.MakeMaterial(name + "_Glass", new Color(0.06f, 0.07f, 0.09f), 0.2f, 0.9f);
            var darkMat = VehicleFactory.MakeMaterial(name + "_Dark", spec.accent, 0.3f, 0.5f);
            var tireMat = VehicleFactory.MakeMaterial(name + "_Tire", new Color(0.07f, 0.07f, 0.075f), 0f, 0.25f);

            float half = spec.length * 0.5f;

            CreatePart(root.transform, "Body", new Vector3(0f, 0.55f, 0f),
                new Vector3(spec.width, 0.72f, spec.length), paintMat);
            CreatePart(root.transform, "Cabin", new Vector3(0f, 1.06f, -0.3f),
                new Vector3(spec.width * 0.86f, 0.55f, spec.length * 0.45f), glassMat);
            CreatePart(root.transform, "BumperF", new Vector3(0f, 0.42f, half - 0.05f),
                new Vector3(spec.width * 0.98f, 0.3f, 0.18f), darkMat);
            CreatePart(root.transform, "BumperR", new Vector3(0f, 0.42f, -half + 0.05f),
                new Vector3(spec.width * 0.98f, 0.3f, 0.18f), darkMat);

            // Head / tail lights
            var headMat = VehicleFactory.MakeMaterial(name + "_Head", new Color(1f, 0.95f, 0.85f), 0f, 0.9f);
            var tailMat = VehicleFactory.MakeMaterial(name + "_Tail", new Color(0.85f, 0.12f, 0.09f), 0f, 0.7f);
            CreatePart(root.transform, "HeadL", new Vector3(-spec.width * 0.32f, 0.6f, half),
                new Vector3(spec.width * 0.26f, 0.16f, 0.08f), headMat);
            CreatePart(root.transform, "HeadR", new Vector3(spec.width * 0.32f, 0.6f, half),
                new Vector3(spec.width * 0.26f, 0.16f, 0.08f), headMat);
            CreatePart(root.transform, "TailL", new Vector3(-spec.width * 0.32f, 0.62f, -half),
                new Vector3(spec.width * 0.26f, 0.14f, 0.08f), tailMat);
            CreatePart(root.transform, "TailR", new Vector3(spec.width * 0.32f, 0.62f, -half),
                new Vector3(spec.width * 0.26f, 0.14f, 0.08f), tailMat);

            // Wheels (visual only)
            var wheelZ = spec.length * 0.32f;
            var wheelX = spec.width * 0.5f;
            foreach (var corner in new[]
                     {
                         new Vector3(-wheelX, 0.34f, wheelZ), new Vector3(wheelX, 0.34f, wheelZ),
                         new Vector3(-wheelX, 0.34f, -wheelZ), new Vector3(wheelX, 0.34f, -wheelZ)
                     })
            {
                var wheel = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                wheel.name = "Wheel";
                wheel.transform.SetParent(root.transform, false);
                wheel.transform.localPosition = corner;
                wheel.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                wheel.transform.localScale = new Vector3(0.68f, 0.11f, 0.68f);
                Object.Destroy(wheel.GetComponent<Collider>());
                wheel.GetComponent<MeshRenderer>().sharedMaterial = tireMat;
            }

            // Physics: kinematic body that the player can bump into.
            var rb = root.AddComponent<Rigidbody>();
            rb.isKinematic = true;
            rb.interpolation = RigidbodyInterpolation.Interpolate;

            var box = root.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, 0.62f, 0f);
            box.size = new Vector3(spec.width, 1.15f, spec.length);

            if (spec.emergencyLights)
            {
                var bar = new GameObject("LightBar");
                bar.transform.SetParent(root.transform, false);
                bar.transform.localPosition = new Vector3(0f, 1.4f, -0.2f);

                var redMat = VehicleFactory.MakeMaterial(name + "_Red", new Color(1f, 0.1f, 0.1f), 0f, 0.9f);
                var blueMat = VehicleFactory.MakeMaterial(name + "_Blue", new Color(0.15f, 0.35f, 1f), 0f, 0.9f);
                EnableEmission(redMat, new Color(1f, 0.1f, 0.1f) * 3f);
                EnableEmission(blueMat, new Color(0.15f, 0.35f, 1f) * 3f);

                CreatePart(bar.transform, "Red", new Vector3(-0.45f, 0f, 0f), new Vector3(0.8f, 0.16f, 0.3f), redMat);
                CreatePart(bar.transform, "Blue", new Vector3(0.45f, 0f, 0f), new Vector3(0.8f, 0.16f, 0.3f), blueMat);

                var siren = bar.AddComponent<PoliceSiren>();
                siren.Initialize(redMat, blueMat);
            }

            return root;
        }

        private static void CreatePart(Transform parent, string name, Vector3 localPos, Vector3 scale, Material mat)
        {
            var part = GameObject.CreatePrimitive(PrimitiveType.Cube);
            part.name = name;
            part.transform.SetParent(parent, false);
            part.transform.localPosition = localPos;
            part.transform.localScale = scale;
            Object.Destroy(part.GetComponent<Collider>());
            part.GetComponent<MeshRenderer>().sharedMaterial = mat;
        }

        private static void EnableEmission(Material mat, Color color)
        {
            if (!mat.HasProperty("_EmissionColor")) return;
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", color);
        }
    }

    /// <summary>Alternates red / blue emissive intensity on the police light bar.</summary>
    public sealed class PoliceSiren : MonoBehaviour
    {
        private Material _red;
        private Material _blue;
        private float _time;

        public void Initialize(Material red, Material blue)
        {
            _red = red;
            _blue = blue;
        }

        private void Update()
        {
            if (_red == null || _blue == null) return;
            _time += Time.deltaTime * 6f;
            bool phase = Mathf.PingPong(_time, 1f) > 0.5f;

            if (_red.HasProperty("_EmissionColor"))
                _red.SetColor("_EmissionColor", new Color(1f, 0.1f, 0.1f) * (phase ? 4f : 0.3f));
            if (_blue.HasProperty("_EmissionColor"))
                _blue.SetColor("_EmissionColor", new Color(0.15f, 0.35f, 1f) * (phase ? 0.3f : 4f));
        }
    }
}
