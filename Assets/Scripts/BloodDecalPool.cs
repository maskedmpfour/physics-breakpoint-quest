using UnityEngine;
using UnityEngine.Rendering;

namespace BreakpointVR
{
    /// <summary>Small reusable pool of procedural blood-mark quads. No decal projectors needed.</summary>
    public static class BloodDecalPool
    {
        private const int PoolSize = 56;
        private static GameObject[] decals;
        private static int nextIndex;
        private static Mesh sharedMesh;
        private static Material sharedMaterial;
        private static bool initialized;

        public static void Initialize()
        {
            if (initialized) return;
            initialized = true;
            BuildMeshAndMaterial();
            decals = new GameObject[PoolSize];
            for (int i = 0; i < PoolSize; i++)
            {
                GameObject decal = new GameObject("Pooled Blood Mark");
                MeshFilter filter = decal.AddComponent<MeshFilter>();
                filter.sharedMesh = sharedMesh;
                MeshRenderer renderer = decal.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = sharedMaterial;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                decal.SetActive(false);
                decals[i] = decal;
            }
        }

        private static void BuildMeshAndMaterial()
        {
            sharedMesh = new Mesh { name = "Blood Decal Quad" };
            sharedMesh.vertices = new[]
            {
                new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, -0.5f, 0f),
                new Vector3(-0.5f, 0.5f, 0f), new Vector3(0.5f, 0.5f, 0f)
            };
            sharedMesh.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) };
            sharedMesh.triangles = new[] { 0, 1, 2, 2, 1, 3 };
            sharedMesh.RecalculateNormals();

            Texture2D texture = new Texture2D(64, 64, TextureFormat.RGBA32, false);
            texture.name = "Procedural Blood Mark";
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.filterMode = FilterMode.Bilinear;
            for (int y = 0; y < 64; y++)
            {
                for (int x = 0; x < 64; x++)
                {
                    float nx = (x - 31.5f) / 31.5f;
                    float ny = (y - 31.5f) / 31.5f;
                    float angle = Mathf.Atan2(ny, nx);
                    float irregular = 0.78f + 0.13f * Mathf.Sin(angle * 5.0f + 0.8f) + 0.08f * Mathf.Sin(angle * 9.0f + 1.7f);
                    float radius = Mathf.Sqrt(nx * nx + ny * ny);
                    float alpha = Mathf.Clamp01((irregular - radius) * 5.5f);
                    float splatterA = Mathf.Clamp01(1f - Vector2.Distance(new Vector2(nx, ny), new Vector2(0.93f, 0.25f)) * 13f);
                    float splatterB = Mathf.Clamp01(1f - Vector2.Distance(new Vector2(nx, ny), new Vector2(-0.75f, -0.68f)) * 16f);
                    alpha = Mathf.Max(alpha, splatterA * 0.7f, splatterB * 0.55f);
                    texture.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                }
            }
            texture.Apply(false, true);
            Shader shader = Shader.Find("Unlit/Transparent");
            if (shader == null) shader = Shader.Find("Sprites/Default");
            sharedMaterial = new Material(shader);
            sharedMaterial.mainTexture = texture;
            sharedMaterial.color = new Color(0.36f, 0.008f, 0.018f, 0.9f);
            if (sharedMaterial.HasProperty("_ZWrite")) sharedMaterial.SetInt("_ZWrite", 0);
        }

        public static void Spawn(Vector3 point, Vector3 normal, Transform parent)
        {
            if (!initialized) Initialize();
            if (decals == null || decals.Length == 0) return;
            GameObject decal = decals[nextIndex];
            nextIndex = (nextIndex + 1) % decals.Length;
            decal.transform.SetParent(null, true);
            decal.transform.position = point + normal * 0.008f;
            decal.transform.rotation = Quaternion.LookRotation(normal);
            float size = Random.Range(0.075f, 0.15f);
            decal.transform.localScale = new Vector3(size * Random.Range(0.85f, 1.25f), size, 1f);
            if (parent != null)
            {
                Vector3 worldScale = decal.transform.lossyScale;
                decal.transform.SetParent(parent, true);
                Vector3 parentScale = parent.lossyScale;
                decal.transform.localScale = new Vector3(
                    worldScale.x / Mathf.Max(0.001f, parentScale.x),
                    worldScale.y / Mathf.Max(0.001f, parentScale.y),
                    worldScale.z / Mathf.Max(0.001f, parentScale.z));
            }
            decal.SetActive(true);
        }
    }
}
