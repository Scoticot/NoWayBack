using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace NoWayBack
{
    /// <summary>
    /// Builds and animates a lightweight, leak-free 3D vintage square Polaroid card
    /// matching the stained/creased instant-film reference with gentle organic paper curl,
    /// aspect-preserving inner print, optional anomalous crossfade reveal (e.g. ambulance POV),
    /// chemical "developing" veil, and a dedicated close-range soft fill light.
    /// Uses standard URP/Lit and URP/Unlit keywords only (zero exotic shader variants).
    /// </summary>
    public sealed class PolaroidPhotoRig
    {
        public GameObject Root { get; private set; }
        public Light FillLight { get; private set; }

        private readonly Material _photoMat;
        private readonly Material _anomalyMat;
        private readonly Material _devOverlayMat;
        private readonly List<Object> _ownedAssets = new List<Object>();

        // Exact proportions matching 1080x1296 vintage square Polaroid border (inner opening 936x934)
        private const float CardWidth = 0.1180f;
        private const float CardHeight = 0.1416f;
        private const float CardThickness = 0.0020f;
        private const float PhotoWidth = 0.1023f;
        private const float PhotoHeight = 0.1020f;
        private const float PhotoCenterY = 0.0114f;
        private const float CurlAmount = 0.0022f;

        private const int GridX = 8;
        private const int GridY = 8;

        public PolaroidPhotoRig(
            Transform parentCamera,
            Texture2D capturedSnap,
            Texture2D borderTextureOverride = null,
            Texture2D anomalyRevealPhoto = null)
        {
            Root = new GameObject("PhotoInspect_PolaroidRig");
            Root.transform.SetParent(parentCamera, false);
            Root.transform.localScale = Vector3.one;

            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Shader urpUnlit = Shader.Find("Universal Render Pipeline/Unlit") ?? urpLit;

            // 1. Aged vintage Polaroid cardstock texture & material
            Texture2D borderTex = borderTextureOverride;
            if (borderTex == null)
            {
                borderTex = BuildAgedCardstockTexture(256, 307);
                _ownedAssets.Add(borderTex);
            }

            var borderMat = new Material(urpLit)
            {
                name = "Runtime_PolaroidCardstock",
                shaderKeywords = System.Array.Empty<string>()
            };
            borderMat.SetTexture("_BaseMap", borderTex);
            borderMat.SetColor("_BaseColor", new Color(0.68f, 0.65f, 0.59f, 1f));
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
            Mesh frontCardMesh = BuildCurvedFrontQuadMesh("Polaroid_FrontCard", CardWidth, CardHeight, 0f, 0f, 0f, new Rect(0f, 0f, 1f, 1f));
            _ownedAssets.Add(frontCardMesh);
            CreateMeshChild("Card_Front", frontCardMesh, borderMat, Root.transform);

            Mesh backCardMesh = BuildCurvedBackQuadMesh("Polaroid_BackCard", CardWidth, CardHeight, CardThickness);
            _ownedAssets.Add(backCardMesh);
            CreateMeshChild("Card_Back", backCardMesh, backMat, Root.transform);

            Mesh edgeMesh = BuildCurvedPerimeterMesh("Polaroid_Edge", CardWidth, CardHeight, CardThickness);
            _ownedAssets.Add(edgeMesh);
            CreateMeshChild("Card_Edge", edgeMesh, borderMat, Root.transform);

            // 3. Recessed square photograph print (center-cropped UVs preserve aspect cleanly with zero stretch!)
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

            Rect baseUvRect = ComputeCenteredCoverUvRect(capturedSnap, PhotoWidth / PhotoHeight);
            Mesh photoMesh = BuildCurvedFrontQuadMesh("Polaroid_Print", PhotoWidth, PhotoHeight, 0f, PhotoCenterY, -0.00045f, baseUvRect);
            _ownedAssets.Add(photoMesh);
            CreateMeshChild("Photo_Print", photoMesh, _photoMat, Root.transform);

            // 4. Optional anomalous crossfade reveal print (e.g. blurry totem morphing into ambulance POV!)
            if (anomalyRevealPhoto != null)
            {
                _anomalyMat = CreateTransparentUnlitMat(urpUnlit, "Runtime_PolaroidAnomalyReveal", anomalyRevealPhoto, new Color(0.56f, 0.55f, 0.53f, 0f), 3005);
                _ownedAssets.Add(_anomalyMat);

                Rect revealUvRect = ComputeCenteredCoverUvRect(anomalyRevealPhoto, PhotoWidth / PhotoHeight);
                Mesh revealMesh = BuildCurvedFrontQuadMesh("Polaroid_AnomalyReveal", PhotoWidth, PhotoHeight, 0f, PhotoCenterY, -0.00062f, revealUvRect);
                _ownedAssets.Add(revealMesh);
                CreateMeshChild("Photo_AnomalyReveal", revealMesh, _anomalyMat, Root.transform);
            }

            // 5. Chemical developing film veil (fades softly center-outward from dark murky film to clear)
            Texture2D devTex = BuildDevelopingMaskTexture(128, 128);
            _ownedAssets.Add(devTex);

            _devOverlayMat = CreateTransparentUnlitMat(urpUnlit, "Runtime_PolaroidDevelopVeil", devTex, new Color(0.032f, 0.044f, 0.048f, 0.94f), 3010);
            _ownedAssets.Add(_devOverlayMat);

            Mesh devMesh = BuildCurvedFrontQuadMesh("Polaroid_DevVeil", PhotoWidth, PhotoHeight, 0f, PhotoCenterY, -0.00084f, new Rect(0f, 0f, 1f, 1f));
            _ownedAssets.Add(devMesh);
            CreateMeshChild("Photo_DevelopVeil", devMesh, _devOverlayMat, Root.transform);

            // 6. Tiny soft fill point light on camera so the Polaroid cardstock reads warmly even in pitch-dark woods
            var lightGo = new GameObject("PhotoInspect_FillLight");
            lightGo.transform.SetParent(parentCamera, false);
            lightGo.transform.localPosition = new Vector3(0.068f, 0.072f, 0.045f);
            FillLight = lightGo.AddComponent<Light>();
            FillLight.type = LightType.Point;
            FillLight.color = new Color(1.0f, 0.92f, 0.80f);
            FillLight.range = 0.56f;
            FillLight.intensity = 0f;
            FillLight.shadows = LightShadows.None;
        }

        /// <summary>
        /// Updates the Polaroid developing progression (0 = fresh dark film, 1 = fully developed snapshot).
        /// </summary>
        public void SetDevelopProgress(float progress01, float targetBrightness = 0.62f)
        {
            float p = Mathf.Clamp01(progress01);
            float ease = p * p * (3f - 2f * p);

            if (_photoMat != null)
            {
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

        /// <summary>
        /// Swaps the underlying base print texture cleanly (e.g. swapping blurry placeholder for the
        /// crisp real snapshot while an opaque anomaly overlay covers it, right before fading back!).
        /// </summary>
        public void SetBasePhotoTexture(Texture2D newPhoto)
        {
            if (_photoMat == null || newPhoto == null) return;
            newPhoto.wrapMode = TextureWrapMode.Clamp;
            newPhoto.filterMode = FilterMode.Bilinear;
            _photoMat.SetTexture("_BaseMap", newPhoto);
        }

        /// <summary>
        /// Crossfades the anomalous reveal print (e.g. ambulance POV) cleanly over the base snapshot (0 -> 1).
        /// </summary>
        public void SetAnomalyRevealProgress(float reveal01, float targetBrightness = 0.56f)
        {
            if (_anomalyMat == null) return;
            float r = Mathf.Clamp01(reveal01);
            float ease = r * r * (3f - 2f * r);
            // Brief cool-clinical shift as the ambulance interior crystallizes out of the murky forest shot
            Color tint = Color.Lerp(new Color(0.76f, 0.86f, 0.84f, 1f), new Color(0.98f, 0.97f, 0.95f, 1f), ease) * targetBrightness;
            tint.a = ease;
            _anomalyMat.SetColor("_BaseColor", tint);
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

        /// <summary>
        /// Produces a dreamy, strongly out-of-focus ("мыльная") optical blur + eerie dark vignette copy
        /// of a captured snapshot using fast 4-pass separable box-to-Gaussian filtering (~2ms for 320x240).
        /// </summary>
        public static Texture2D CreateBlurredPolaroidSnapshot(Texture2D source, float strength = 1.0f)
        {
            if (source == null) return null;
            int w = source.width;
            int h = source.height;
            Color[] src = source.GetPixels();
            Color[] bufA = new Color[src.Length];
            Color[] bufB = new Color[src.Length];
            System.Array.Copy(src, bufA, src.Length);

            int radius = Mathf.Clamp(Mathf.RoundToInt(Mathf.Max(w, h) * 0.028f * Mathf.Clamp(strength, 0.35f, 2.5f)), 3, 22);
            const int passes = 4;

            for (int pass = 0; pass < passes; pass++)
            {
                float invSpan = 1f / (2 * radius + 1);

                // Horizontal pass: bufA -> bufB
                for (int y = 0; y < h; y++)
                {
                    int rowOff = y * w;
                    float sr = 0f, sg = 0f, sb = 0f;
                    for (int k = -radius; k <= radius; k++)
                    {
                        Color c = bufA[rowOff + Mathf.Clamp(k, 0, w - 1)];
                        sr += c.r; sg += c.g; sb += c.b;
                    }
                    for (int x = 0; x < w; x++)
                    {
                        bufB[rowOff + x] = new Color(sr * invSpan, sg * invSpan, sb * invSpan, 1f);
                        int removeX = Mathf.Clamp(x - radius, 0, w - 1);
                        int addX = Mathf.Clamp(x + radius + 1, 0, w - 1);
                        Color cRem = bufA[rowOff + removeX];
                        Color cAdd = bufA[rowOff + addX];
                        sr += cAdd.r - cRem.r;
                        sg += cAdd.g - cRem.g;
                        sb += cAdd.b - cRem.b;
                    }
                }

                // Vertical pass: bufB -> bufA
                for (int x = 0; x < w; x++)
                {
                    float sr = 0f, sg = 0f, sb = 0f;
                    for (int k = -radius; k <= radius; k++)
                    {
                        Color c = bufB[Mathf.Clamp(k, 0, h - 1) * w + x];
                        sr += c.r; sg += c.g; sb += c.b;
                    }
                    for (int y = 0; y < h; y++)
                    {
                        bufA[y * w + x] = new Color(sr * invSpan, sg * invSpan, sb * invSpan, 1f);
                        int removeY = Mathf.Clamp(y - radius, 0, h - 1);
                        int addY = Mathf.Clamp(y + radius + 1, 0, h - 1);
                        Color cRem = bufB[removeY * w + x];
                        Color cAdd = bufB[addY * w + x];
                        sr += cAdd.r - cRem.r;
                        sg += cAdd.g - cRem.g;
                        sb += cAdd.b - cRem.b;
                    }
                }
            }

            // Apply subtle eerie murky vignette matching the blurred Polaroid reference
            for (int y = 0; y < h; y++)
            {
                float ny = ((float)y / Mathf.Max(1, h - 1)) * 2f - 1f;
                int rowOff = y * w;
                for (int x = 0; x < w; x++)
                {
                    float nx = ((float)x / Mathf.Max(1, w - 1)) * 2f - 1f;
                    float r2 = nx * nx + ny * ny;
                    float vig = Mathf.Clamp01(1f - r2 * 0.28f);
                    Color c = bufA[rowOff + x];
                    // Slight warm-murky contrast softening so the smudge feels authentically analog
                    float luma = c.r * 0.299f + c.g * 0.587f + c.b * 0.114f;
                    float cr = Mathf.Lerp(luma, c.r, 0.88f) * vig;
                    float cg = Mathf.Lerp(luma, c.g, 0.86f) * vig;
                    float cb = Mathf.Lerp(luma, c.b, 0.82f) * vig;
                    bufA[rowOff + x] = new Color(Mathf.Clamp01(cr), Mathf.Clamp01(cg), Mathf.Clamp01(cb), 1f);
                }
            }

            var blurred = new Texture2D(w, h, TextureFormat.RGB24, false)
            {
                name = "Runtime_BlurredPhotoSnap",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            blurred.SetPixels(bufA);
            blurred.Apply();
            return blurred;
        }

        private static Material CreateTransparentUnlitMat(Shader urpUnlit, string name, Texture2D tex, Color color, int queue)
        {
            var mat = new Material(urpUnlit)
            {
                name = name,
                shaderKeywords = System.Array.Empty<string>()
            };
            mat.SetTexture("_BaseMap", tex);
            mat.SetColor("_BaseColor", color);
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", 0f);
            mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            mat.SetFloat("_ZWrite", 0f);
            mat.SetFloat("_AlphaClip", 0f);
            mat.SetFloat("_Cull", (float)CullMode.Back);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.renderQueue = queue;
            return mat;
        }

        private static Rect ComputeCenteredCoverUvRect(Texture2D tex, float targetAspect)
        {
            if (tex == null || tex.width <= 0 || tex.height <= 0)
                return new Rect(0f, 0f, 1f, 1f);

            float srcAspect = (float)tex.width / tex.height;
            if (Mathf.Abs(srcAspect - targetAspect) < 0.02f)
                return new Rect(0f, 0f, 1f, 1f);

            if (srcAspect > targetAspect)
            {
                // Wider source (e.g. 4:3 camera capture -> 1:1 Polaroid): crop left/right evenly
                float uSpan = targetAspect / srcAspect;
                return new Rect((1f - uSpan) * 0.5f, 0f, uSpan, 1f);
            }
            else
            {
                // Taller source: crop top/bottom evenly
                float vSpan = srcAspect / targetAspect;
                return new Rect(0f, (1f - vSpan) * 0.5f, 1f, vSpan);
            }
        }

        private static float SampleCardCurlZ(float x, float y)
        {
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

        private static Mesh BuildCurvedFrontQuadMesh(string name, float width, float height, float cx, float cy, float zOffset, Rect uvRect)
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
                float uvV = uvRect.y + v * uvRect.height;
                for (int ix = 0; ix <= GridX; ix++)
                {
                    float u = (float)ix / GridX;
                    float x = cx + (u - 0.5f) * width;
                    float uvU = uvRect.x + u * uvRect.width;
                    int idx = iy * cols + ix;
                    verts[idx] = new Vector3(x, y, SampleCardCurlZ(x, y) + zOffset);
                    uvs[idx] = new Vector2(uvU, uvV);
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
                    float r = 0.86f, g = 0.83f, b = 0.77f;
                    float grain = (float)(rng.NextDouble() - 0.5) * 0.045f;
                    r += grain; g += grain * 0.96f; b += grain * 0.90f;

                    float edgeDist = Mathf.Min(Mathf.Min(u, 1f - u), Mathf.Min(v, 1f - v));
                    float edgeWear = Mathf.Clamp01(1f - edgeDist / 0.085f);
                    r -= edgeWear * 0.13f; g -= edgeWear * 0.15f; b -= edgeWear * 0.18f;

                    float dLeft = Mathf.Sqrt(u * u + v * v);
                    float dRight = Mathf.Sqrt((1f - u) * (1f - u) + v * v);
                    float cornerDist = Mathf.Min(dLeft, dRight);
                    float smudge = Mathf.Clamp01(1f - cornerDist / 0.22f) * 0.07f;
                    r -= smudge; g -= smudge * 1.05f; b -= smudge * 1.15f;

                    float dx = Mathf.Max(pxMin - u, u - pxMax);
                    float dy = Mathf.Max(pyMin - v, v - pyMax);
                    float outsideDist = Mathf.Max(dx, dy);
                    if (outsideDist < 0.020f)
                    {
                        float t = Mathf.Clamp01(outsideDist / 0.020f);
                        float lipBias = (v > pyMax || u < pxMin) ? 1.25f : 0.85f;
                        float recess = (1f - t) * (1f - t) * 0.42f * lipBias;
                        r -= recess; g -= recess; b -= recess;
                    }

                    if (u > pxMin && u < pxMax && v > pyMin && v < pyMax)
                    {
                        r *= 0.10f; g *= 0.10f; b *= 0.11f;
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
