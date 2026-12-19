using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace NoWayBack
{
    /// <summary>
    /// Builds and animates a lightweight, leak-free 3D vintage instant-film (Polaroid) card
    /// with gentle organic paper curl, aged cardstock border, recessed 4:3 photo print,
    /// chemical "developing" fade-in overlay, and a dedicated close-range soft fill light.
    /// Uses standard URP/Lit and URP/Unlit keywords only (zero exotic shader variants).
    /// </summary>
    public sealed class PolaroidPhotoRig
    {
        public GameObject Root { get; private set; }
        public Light FillLight { get; private set; }

        private readonly Material _photoMat;
        private readonly Material _devOverlayMat;
        private readonly List<Object> _ownedAssets = new List<Object>();

        // 4:3 photo print window (0.114 x 0.0855 m) inside classic wide-chin Polaroid card (0.134 x 0.126 m)
        private const float CardWidth = 0.134f;
        private const float CardHeight = 0.126f;
        private const float CardThickness = 0.0020f;
        private const float PhotoWidth = 0.114f;
        private const float PhotoHeight = 0.0855f;
        // Shifted upward slightly inside card so bottom chin is thicker (~0.030 m) than top/sides (~0.010 m)
        private const float PhotoCenterY = 0.010f;
        private const float CurlAmount = 0.0024f;

        private const int GridX = 8;
        private const int GridY = 8;

        public PolaroidPhotoRig(Transform parentCamera, Texture2D capturedSnap)
        {
            Root = new GameObject("PhotoInspect_PolaroidRig");
            Root.transform.SetParent(parentCamera, false);
            Root.transform.localScale = Vector3.one;

            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Shader urpUnlit = Shader.Find("Universal Render Pipeline/Unlit") ?? urpLit;

            // 1. Aged matte Polaroid cardstock texture & material
            Texture2D borderTex = BuildAgedCardstockTexture(256, 256);
            _ownedAssets.Add(borderTex);

            var borderMat = new Material(urpLit)
            {
                name = "Runtime_PolaroidCardstock",
                shaderKeywords = System.Array.Empty<string>()
            };
            borderMat.SetTexture("_BaseMap", borderTex);
            borderMat.SetColor("_BaseColor", new Color(0.66f, 0.63f, 0.57f, 1f));
            borderMat.SetFloat("_Metallic", 0f);
            borderMat.SetFloat("_Smoothness", 0.10f);
            _ownedAssets.Add(borderMat);

            // Dark charcoal-gray instant-film backing material
            var backMat = new Material(urpLit)
            {
                name = "Runtime_PolaroidBack",
                shaderKeywords = System.Array.Empty<string>()
            };
            backMat.SetColor("_BaseColor", new Color(0.11f, 0.11f, 0.12f, 1f));
            backMat.SetFloat("_Metallic", 0f);
            backMat.SetFloat("_Smoothness", 0.08f);
            _ownedAssets.Add(backMat);

            // 2. Curved Polaroid cardstock front, back, and thin perimeter edge
            Mesh frontCardMesh = BuildCurvedFrontQuadMesh("Polaroid_FrontCard", CardWidth, CardHeight, 0f, 0f, 0f);
            _ownedAssets.Add(frontCardMesh);
            CreateMeshChild("Card_Front", frontCardMesh, borderMat, Root.transform);

            Mesh backCardMesh = BuildCurvedBackQuadMesh("Polaroid_BackCard", CardWidth, CardHeight, CardThickness);
            _ownedAssets.Add(backCardMesh);
            CreateMeshChild("Card_Back", backCardMesh, backMat, Root.transform);

            Mesh edgeMesh = BuildCurvedPerimeterMesh("Polaroid_Edge", CardWidth, CardHeight, CardThickness);
            _ownedAssets.Add(edgeMesh);
            CreateMeshChild("Card_Edge", edgeMesh, borderMat, Root.transform);

            // 3. Recessed 4:3 photograph print (URP/Unlit so captured shot renders crisply without glare washout)
            _photoMat = new Material(urpUnlit)
            {
                name = "Runtime_PolaroidPrint",
                shaderKeywords = System.Array.Empty<string>()
            };
            if (capturedSnap != null)
            {
                capturedSnap.wrapMode = TextureWrapMode.Clamp;
                capturedSnap.filterMode = FilterMode.Bilinear;
                _photoMat.SetTexture("_BaseMap", capturedSnap);
            }
            _photoMat.SetColor("_BaseColor", new Color(0.12f, 0.15f, 0.15f, 1f));
            _ownedAssets.Add(_photoMat);

            Mesh photoMesh = BuildCurvedFrontQuadMesh("Polaroid_Print", PhotoWidth, PhotoHeight, 0f, PhotoCenterY, -0.00045f);
            _ownedAssets.Add(photoMesh);
            CreateMeshChild("Photo_Print", photoMesh, _photoMat, Root.transform);

            // 4. Chemical developing film veil (fades softly center-outward from dark murky film to clear)
            Texture2D devTex = BuildDevelopingMaskTexture(128, 128);
            _ownedAssets.Add(devTex);

            _devOverlayMat = new Material(urpUnlit)
            {
                name = "Runtime_PolaroidDevelopVeil",
                shaderKeywords = System.Array.Empty<string>()
            };
            _devOverlayMat.SetTexture("_BaseMap", devTex);
            _devOverlayMat.SetColor("_BaseColor", new Color(0.032f, 0.044f, 0.048f, 0.94f));
            _devOverlayMat.SetFloat("_Surface", 1f);
            _devOverlayMat.SetFloat("_Blend", 0f);
            _devOverlayMat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            _devOverlayMat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            _devOverlayMat.SetFloat("_ZWrite", 0f);
            _devOverlayMat.SetFloat("_AlphaClip", 0f);
            _devOverlayMat.SetFloat("_Cull", (float)CullMode.Back);
            _devOverlayMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            _devOverlayMat.SetOverrideTag("RenderType", "Transparent");
            _devOverlayMat.renderQueue = 3010;
            _ownedAssets.Add(_devOverlayMat);

            Mesh devMesh = BuildCurvedFrontQuadMesh("Polaroid_DevVeil", PhotoWidth, PhotoHeight, 0f, PhotoCenterY, -0.00080f);
            _ownedAssets.Add(devMesh);
            CreateMeshChild("Photo_DevelopVeil", devMesh, _devOverlayMat, Root.transform);

            // 5. Tiny soft fill point light on camera so the Polaroid cardstock reads warmly even in pitch-dark woods
            var lightGo = new GameObject("PhotoInspect_FillLight");
            lightGo.transform.SetParent(parentCamera, false);
            lightGo.transform.localPosition = new Vector3(0.065f, 0.070f, 0.045f);
            FillLight = lightGo.AddComponent<Light>();
            FillLight.type = LightType.Point;
            FillLight.color = new Color(1.0f, 0.92f, 0.80f);
            FillLight.range = 0.52f;
            FillLight.intensity = 0f;
            FillLight.shadows = LightShadows.None;
        }

        /// <summary>
        /// Updates the Polaroid developing progression (0 = fresh dark film, 1 = fully developed snapshot)
        /// and scales the print exposure cleanly for dark night vs dusk scenes.
        /// </summary>
        public void SetDevelopProgress(float progress01, float targetBrightness = 0.62f)
        {
            float p = Mathf.Clamp01(progress01);
            float ease = p * p * (3f - 2f * p);

            if (_photoMat != null)
            {
                // Shift from faint murky cool-green undeveloped tint -> warm-neutral crisp print
                Color undeveloped = new Color(0.14f, 0.18f, 0.17f, 1f) * targetBrightness;
                Color midSepia = new Color(0.86f, 0.84f, 0.76f, 1f) * targetBrightness;
                Color developed = new Color(1.00f, 0.98f, 0.94f, 1f) * targetBrightness;

                Color col = ease < 0.55f
                    ? Color.Lerp(undeveloped, midSepia, ease / 0.55f)
                    : Color.Lerp(midSepia, developed, (ease - 0.55f) / 0.45f);
                _photoMat.SetColor("_BaseColor", col);
            }

            if (_devOverlayMat != null)
            {
                float alpha = Mathf.Lerp(0.92f, 0f, Mathf.Pow(ease, 0.85f));
                _devOverlayMat.SetColor("_BaseColor", new Color(0.032f, 0.044f, 0.048f, alpha));
            }
        }

        public void SetFillIntensity(float intensity)
        {
            if (FillLight != null)
                FillLight.intensity = Mathf.Max(0f, intensity);
        }

        public void Dispose()
        {
            if (Root != null) Object.Destroy(Root);
            if (FillLight != null) Object.Destroy(FillLight.gameObject);
            Root = null;
            FillLight = null;

            for (int i = 0; i < _ownedAssets.Count; i++)
            {
                if (_ownedAssets[i] != null)
                    Object.Destroy(_ownedAssets[i]);
            }
            _ownedAssets.Clear();
        }

        private static float SampleCardCurlZ(float x, float y)
        {
            // Subtle warm instant-film bow: corners curl slightly toward viewer (-Z)
            float nx = x / (CardWidth * 0.5f);
            float ny = y / (CardHeight * 0.5f);
            return -CurlAmount * (0.65f * nx * nx + 0.35f * ny * ny);
        }

        private static void CreateMeshChild(string name, Mesh mesh, Material mat, Transform parent)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
        }

        private static Mesh BuildCurvedFrontQuadMesh(string name, float width, float height, float cx, float cy, float zOffset)
        {
            var mesh = new Mesh { name = name };
            int cols = GridX + 1;
            int rows = GridY + 1;
            var verts = new Vector3[cols * rows];
            var uvs = new Vector2[cols * rows];
            var tris = new int[GridX * GridY * 6];

            for (int iy = 0; iy <= GridY; iy++)
            {
                float v = (float)iy / GridY;
                float y = cy + (v - 0.5f) * height;
                for (int ix = 0; ix <= GridX; ix++)
                {
                    float u = (float)ix / GridX;
                    float x = cx + (u - 0.5f) * width;
                    int idx = iy * cols + ix;
                    verts[idx] = new Vector3(x, y, SampleCardCurlZ(x, y) + zOffset);
                    uvs[idx] = new Vector2(u, v);
                }
            }

            int ti = 0;
            for (int iy = 0; iy < GridY; iy++)
            {
                for (int ix = 0; ix < GridX; ix++)
                {
                    int i00 = iy * cols + ix;
                    int i10 = i00 + 1;
                    int i01 = i00 + cols;
                    int i11 = i01 + 1;
                    // Clockwise when viewed from -Z (left-handed Unity) -> front normal points strictly toward -Z (viewer)!
                    tris[ti++] = i00;
                    tris[ti++] = i01;
                    tris[ti++] = i11;
                    tris[ti++] = i00;
                    tris[ti++] = i11;
                    tris[ti++] = i10;
                }
            }

            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh BuildCurvedBackQuadMesh(string name, float width, float height, float thickness)
        {
            var mesh = new Mesh { name = name };
            int cols = GridX + 1;
            int rows = GridY + 1;
            var verts = new Vector3[cols * rows];
            var uvs = new Vector2[cols * rows];
            var tris = new int[GridX * GridY * 6];

            for (int iy = 0; iy <= GridY; iy++)
            {
                float v = (float)iy / GridY;
                float y = (v - 0.5f) * height;
                for (int ix = 0; ix <= GridX; ix++)
                {
                    float u = (float)ix / GridX;
                    float x = (u - 0.5f) * width;
                    int idx = iy * cols + ix;
                    verts[idx] = new Vector3(x, y, SampleCardCurlZ(x, y) + thickness);
                    uvs[idx] = new Vector2(1f - u, v);
                }
            }

            int ti = 0;
            for (int iy = 0; iy < GridY; iy++)
            {
                for (int ix = 0; ix < GridX; ix++)
                {
                    int i00 = iy * cols + ix;
                    int i10 = i00 + 1;
                    int i01 = i00 + cols;
                    int i11 = i01 + 1;
                    // Reversed winding -> normal points toward +Z (away from viewer)
                    tris[ti++] = i00;
                    tris[ti++] = i11;
                    tris[ti++] = i01;
                    tris[ti++] = i00;
                    tris[ti++] = i10;
                    tris[ti++] = i11;
                }
            }

            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh BuildCurvedPerimeterMesh(string name, float width, float height, float thickness)
        {
            var ring = new List<Vector2>();
            float hw = width * 0.5f;
            float hh = height * 0.5f;
            for (int i = 0; i < GridX; i++) ring.Add(new Vector2(Mathf.Lerp(-hw, hw, (float)i / GridX), -hh));
            for (int i = 0; i < GridY; i++) ring.Add(new Vector2(hw, Mathf.Lerp(-hh, hh, (float)i / GridY)));
            for (int i = 0; i < GridX; i++) ring.Add(new Vector2(Mathf.Lerp(hw, -hw, (float)i / GridX), hh));
            for (int i = 0; i < GridY; i++) ring.Add(new Vector2(-hw, Mathf.Lerp(hh, -hh, (float)i / GridY)));

            int n = ring.Count;
            var verts = new Vector3[n * 4];
            var uvs = new Vector2[n * 4];
            var tris = new int[n * 6];

            for (int i = 0; i < n; i++)
            {
                Vector2 a = ring[i];
                Vector2 b = ring[(i + 1) % n];
                float za = SampleCardCurlZ(a.x, a.y);
                float zb = SampleCardCurlZ(b.x, b.y);

                int vi = i * 4;
                verts[vi + 0] = new Vector3(a.x, a.y, za);
                verts[vi + 1] = new Vector3(b.x, b.y, zb);
                verts[vi + 2] = new Vector3(b.x, b.y, zb + thickness);
                verts[vi + 3] = new Vector3(a.x, a.y, za + thickness);

                uvs[vi + 0] = new Vector2(0.02f, 0.02f);
                uvs[vi + 1] = new Vector2(0.04f, 0.02f);
                uvs[vi + 2] = new Vector2(0.04f, 0.04f);
                uvs[vi + 3] = new Vector2(0.02f, 0.04f);

                int ti = i * 6;
                // Outward-facing strip around CCW perimeter viewed from -Z
                tris[ti + 0] = vi + 0;
                tris[ti + 1] = vi + 1;
                tris[ti + 2] = vi + 2;
                tris[ti + 3] = vi + 0;
                tris[ti + 4] = vi + 2;
                tris[ti + 5] = vi + 3;
            }

            var mesh = new Mesh { name = name };
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Texture2D BuildAgedCardstockTexture(int w, int h)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                name = "Runtime_PolaroidCardstockTex",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };

            // Normalized inner photo window bounds
            float pxMin = 0.5f - (PhotoWidth * 0.5f) / CardWidth;
            float pxMax = 0.5f + (PhotoWidth * 0.5f) / CardWidth;
            float pyMin = 0.5f + (PhotoCenterY - PhotoHeight * 0.5f) / CardHeight;
            float pyMax = 0.5f + (PhotoCenterY + PhotoHeight * 0.5f) / CardHeight;

            var rng = new System.Random(4096);
            var pixels = new Color[w * h];

            for (int y = 0; y < h; y++)
            {
                float v = (float)y / (h - 1);
                for (int x = 0; x < w; x++)
                {
                    float u = (float)x / (w - 1);

                    // Warm aged matte Polaroid paper base
                    float r = 0.86f;
                    float g = 0.83f;
                    float b = 0.77f;

                    // Subtle matte paper fiber grain
                    float grain = (float)(rng.NextDouble() - 0.5) * 0.045f;
                    r += grain;
                    g += grain * 0.96f;
                    b += grain * 0.90f;

                    // Gentle edge wear & slight damp forest yellowing near perimeter
                    float edgeDist = Mathf.Min(Mathf.Min(u, 1f - u), Mathf.Min(v, 1f - v));
                    float edgeWear = Mathf.Clamp01(1f - edgeDist / 0.085f);
                    r -= edgeWear * 0.13f;
                    g -= edgeWear * 0.15f;
                    b -= edgeWear * 0.18f;

                    // Subtle soft finger-smudge vignette in lower corners
                    float dLeft = Mathf.Sqrt(u * u + v * v);
                    float dRight = Mathf.Sqrt((1f - u) * (1f - u) + v * v);
                    float cornerDist = Mathf.Min(dLeft, dRight);
                    float smudge = Mathf.Clamp01(1f - cornerDist / 0.22f) * 0.07f;
                    r -= smudge;
                    g -= smudge * 1.05f;
                    b -= smudge * 1.15f;

                    // Thin subtle developer-pod crease line across lower chin
                    float crease = Mathf.Exp(-Mathf.Pow((v - 0.095f) / 0.008f, 2f)) * 0.035f;
                    r -= crease;
                    g -= crease;
                    b -= crease;

                    // Crisp dark recessed shadow bevel right around the 4:3 photo window
                    float dx = Mathf.Max(pxMin - u, u - pxMax);
                    float dy = Mathf.Max(pyMin - v, v - pyMax);
                    float outsideDist = Mathf.Max(dx, dy);
                    if (outsideDist < 0.022f)
                    {
                        float t = Mathf.Clamp01(outsideDist / 0.022f);
                        // Slightly stronger shadow along top/left lip for recessed depth
                        float lipBias = (v > pyMax || u < pxMin) ? 1.25f : 0.85f;
                        float recess = (1f - t) * (1f - t) * 0.42f * lipBias;
                        r -= recess;
                        g -= recess;
                        b -= recess;
                    }

                    // Keep interior behind photo quad dark charcoal so no bright seam peeks out
                    if (u > pxMin && u < pxMax && v > pyMin && v < pyMax)
                    {
                        r *= 0.12f;
                        g *= 0.12f;
                        b *= 0.13f;
                    }

                    pixels[y * w + x] = new Color(Mathf.Clamp01(r), Mathf.Clamp01(g), Mathf.Clamp01(b), 1f);
                }
            }

            tex.SetPixels(pixels);
            tex.Apply();
            return tex;
        }

        private static Texture2D BuildDevelopingMaskTexture(int w, int h)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                name = "Runtime_PolaroidDevMask",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var pixels = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                float ny = ((float)y / (h - 1)) * 2f - 1f;
                for (int x = 0; x < w; x++)
                {
                    float nx = ((float)x / (w - 1)) * 2f - 1f;
                    float rad = Mathf.Clamp01(Mathf.Sqrt(nx * nx + ny * ny) * 0.78f);
                    // Slightly thinner in the center so the captured subject blooms out first!
                    float a = Mathf.Lerp(0.76f, 1.0f, rad * rad);
                    pixels[y * w + x] = new Color(1f, 1f, 1f, a);
                }
            }
            tex.SetPixels(pixels);
            tex.Apply();
            return tex;
        }
    }
}
