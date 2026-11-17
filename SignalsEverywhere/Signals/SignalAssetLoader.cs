using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using AssetsTools.NET;
using AssetsTools.NET.Extra;
using Serilog;
using Track;
using Track.Signals;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SignalsEverywhere.Signals;

public static class SignalAssetLoader
{
    private static readonly Serilog.ILogger _logger = Log.ForContext(typeof(SignalAssetLoader));

    // Known GameObject PathIDs in level4 (Assets/Scenes/BushnellWhittier-MapManager.unity)
    public const long SingleSignalPathId = 3662; // BK-E Main
    public const long DoubleSignalPathId = 3660; // BK-W Enter
    public const long TripleSignalPathId = 2654; // Signal BR-W Enter

    public static bool TryLoadSignalPrefabs(
        out GameObject? singlePrefab,
        out GameObject? doublePrefab,
        out GameObject? triplePrefab)
    {
        singlePrefab = null;
        doublePrefab = null;
        triplePrefab = null;

        string dataPath = Application.dataPath;
        if (string.IsNullOrEmpty(dataPath) || !Directory.Exists(dataPath))
        {
            dataPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Railroader_Data");
        }

        string level4Path = Path.Combine(dataPath, "level4");
        string shared4Path = Path.Combine(dataPath, "sharedassets4.assets");

        if (!File.Exists(level4Path) || !File.Exists(shared4Path))
        {
            _logger.Error("Signal asset files not found in {DataPath}. level4 exists: {L4}, sharedassets4 exists: {S4}",
                dataPath, File.Exists(level4Path), File.Exists(shared4Path));
            return false;
        }

        try
        {
            _logger.Information("Loading signal prefabs directly from binary asset files ({Level4}, {Shared4})...",
                level4Path, shared4Path);

            var manager = new AssetsManager();

            // Load class package from embedded resource
            using (var tpkStream = typeof(SignalAssetLoader).Assembly.GetManifestResourceStream("SignalsEverywhere.Resources.classdata.tpk"))
            {
                if (tpkStream != null)
                {
                    using var ms = new MemoryStream();
                    tpkStream.CopyTo(ms);
                    ms.Position = 0;
                    manager.LoadClassPackage(ms);
                }
                else
                {
                    _logger.Warning("Embedded classdata.tpk not found in manifest resources");
                }
            }

            var level4Inst = manager.LoadAssetsFile(level4Path, true);
            var shared4Inst = manager.LoadAssetsFile(shared4Path, true);

            if (manager.ClassPackage != null)
            {
                manager.LoadClassDatabaseFromPackage(level4Inst.file.Metadata.UnityVersion);
            }

            var meshCache = new Dictionary<long, Mesh>();
            var textureCache = new Dictionary<long, Texture2D>();
            var materialCache = new Dictionary<long, Material>();

            singlePrefab = BuildGameObjectHierarchy(level4Inst, shared4Inst, manager, SingleSignalPathId, dataPath, meshCache, textureCache, materialCache);
            if (singlePrefab != null)
            {
                singlePrefab.name = $"{SignalPrefabStore.DefaultType}_{SignalHeadConfiguration.Single}";
                EnsureRequiredComponents(singlePrefab);
                singlePrefab.SetActive(false);
                Object.DontDestroyOnLoad(singlePrefab);
            }

            doublePrefab = BuildGameObjectHierarchy(level4Inst, shared4Inst, manager, DoubleSignalPathId, dataPath, meshCache, textureCache, materialCache);
            if (doublePrefab != null)
            {
                doublePrefab.name = $"{SignalPrefabStore.DefaultType}_{SignalHeadConfiguration.Double}";
                EnsureRequiredComponents(doublePrefab);
                doublePrefab.SetActive(false);
                Object.DontDestroyOnLoad(doublePrefab);
            }

            triplePrefab = BuildGameObjectHierarchy(level4Inst, shared4Inst, manager, TripleSignalPathId, dataPath, meshCache, textureCache, materialCache);
            if (triplePrefab != null)
            {
                triplePrefab.name = $"{SignalPrefabStore.DefaultType}_{SignalHeadConfiguration.Triple}";
                EnsureRequiredComponents(triplePrefab);
                triplePrefab.SetActive(false);
                Object.DontDestroyOnLoad(triplePrefab);
            }

            bool success = singlePrefab != null && doublePrefab != null && triplePrefab != null;
            _logger.Information("Signal prefabs asset extraction completed. Success: {Success}", success);
            return success;
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Failed to load signal prefabs directly from asset files.");
            return false;
        }
    }

    private static GameObject? BuildGameObjectHierarchy(
        AssetsFileInstance level4Inst,
        AssetsFileInstance shared4Inst,
        AssetsManager manager,
        long goPathId,
        string dataPath,
        Dictionary<long, Mesh> meshCache,
        Dictionary<long, Texture2D> textureCache,
        Dictionary<long, Material> materialCache)
    {
        var goInf = level4Inst.file.AssetInfos.FirstOrDefault(a => a.PathId == goPathId);
        if (goInf == null) return null;

        var goBf = manager.GetBaseField(level4Inst, goInf);
        string goName = goBf["m_Name"].AsString;

        GameObject go = new GameObject(goName);

        var compArr = goBf["m_Component"]["Array"].Children;
        long transId = 0;
        long mfId = 0;
        long mrId = 0;

        foreach (var c in compArr)
        {
            long cId = c["component"]["m_PathID"].AsLong;
            var cInf = level4Inst.file.AssetInfos.FirstOrDefault(a => a.PathId == cId);
            if (cInf == null) continue;

            if (cInf.TypeId == 4) transId = cId; // Transform
            else if (cInf.TypeId == 33) mfId = cId; // MeshFilter
            else if (cInf.TypeId == 23) mrId = cId; // MeshRenderer
        }

        // Apply Transform
        if (transId != 0)
        {
            var tInf = level4Inst.file.AssetInfos.FirstOrDefault(a => a.PathId == transId);
            if (tInf != null)
            {
                var tBf = manager.GetBaseField(level4Inst, tInf);
                var lp = tBf["m_LocalPosition"];
                var lr = tBf["m_LocalRotation"];
                var ls = tBf["m_LocalScale"];

                go.transform.localPosition = new Vector3(lp["x"].AsFloat, lp["y"].AsFloat, lp["z"].AsFloat);
                go.transform.localRotation = new Quaternion(lr["x"].AsFloat, lr["y"].AsFloat, lr["z"].AsFloat, lr["w"].AsFloat);
                go.transform.localScale = new Vector3(ls["x"].AsFloat, ls["y"].AsFloat, ls["z"].AsFloat);
            }
        }

        // Apply MeshFilter
        if (mfId != 0)
        {
            var mfInf = level4Inst.file.AssetInfos.FirstOrDefault(a => a.PathId == mfId);
            if (mfInf != null)
            {
                var mfBf = manager.GetBaseField(level4Inst, mfInf);
                var mPtr = mfBf["m_Mesh"];
                long meshPathId = mPtr["m_PathID"].AsLong;
                int meshFileId = mPtr["m_FileID"].AsInt;

                // FileID 3 points to sharedassets4.assets
                if (meshPathId != 0)
                {
                    Mesh? mesh = LoadMesh(shared4Inst, manager, meshPathId, dataPath, meshCache);
                    if (mesh != null)
                    {
                        var mf = go.AddComponent<MeshFilter>();
                        mf.sharedMesh = mesh;
                    }
                }
            }
        }

        // Apply MeshRenderer
        if (mrId != 0)
        {
            var mrInf = level4Inst.file.AssetInfos.FirstOrDefault(a => a.PathId == mrId);
            if (mrInf != null)
            {
                var mrBf = manager.GetBaseField(level4Inst, mrInf);
                var matArr = mrBf["m_Materials"]["Array"].Children;
                List<Material> materials = new();

                foreach (var m in matArr)
                {
                    long matPathId = m["m_PathID"].AsLong;
                    if (matPathId != 0)
                    {
                        Material? mat = LoadMaterial(shared4Inst, manager, matPathId, dataPath, textureCache, materialCache);
                        if (mat != null)
                        {
                            materials.Add(mat);
                        }
                    }
                }

                if (materials.Count > 0)
                {
                    var mr = go.AddComponent<MeshRenderer>();
                    mr.sharedMaterials = materials.ToArray();
                    mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                    mr.receiveShadows = true;
                    mr.enabled = true;
                }
            }
        }

        // Instantiate Children
        if (transId != 0)
        {
            var tInf = level4Inst.file.AssetInfos.FirstOrDefault(a => a.PathId == transId);
            if (tInf != null)
            {
                var tBf = manager.GetBaseField(level4Inst, tInf);
                var children = tBf["m_Children"]["Array"].Children;

                foreach (var ch in children)
                {
                    long chTId = ch["m_PathID"].AsLong;
                    var chTInf = level4Inst.file.AssetInfos.FirstOrDefault(a => a.PathId == chTId);
                    if (chTInf == null) continue;

                    var chTBf = manager.GetBaseField(level4Inst, chTInf);
                    long chGoId = chTBf["m_GameObject"]["m_PathID"].AsLong;

                    var childGo = BuildGameObjectHierarchy(level4Inst, shared4Inst, manager, chGoId, dataPath, meshCache, textureCache, materialCache);
                    if (childGo != null)
                    {
                        childGo.transform.SetParent(go.transform, false);
                    }
                }
            }
        }

        return go;
    }

    private static Mesh? LoadMesh(
        AssetsFileInstance shared4Inst,
        AssetsManager manager,
        long meshPathId,
        string dataPath,
        Dictionary<long, Mesh> meshCache)
    {
        if (meshCache.TryGetValue(meshPathId, out var cachedMesh))
        {
            return cachedMesh;
        }

        var mInf = shared4Inst.file.AssetInfos.FirstOrDefault(a => a.PathId == meshPathId);
        if (mInf == null) return null;

        var mBf = manager.GetBaseField(shared4Inst, mInf);
        string meshName = mBf["m_Name"].AsString;

        var vData = mBf["m_VertexData"];
        var streamData = mBf["m_StreamData"];
        int vCount = vData["m_VertexCount"].AsInt;
        long streamOffset = streamData["offset"].AsLong;
        long streamSize = streamData["size"].AsLong;
        string resPath = Path.Combine(dataPath, streamData["path"].AsString);

        if (!File.Exists(resPath) || vCount <= 0 || streamSize <= 0)
        {
            _logger.Warning("Invalid mesh stream data for mesh {MeshName} (PathID={Id}) at {ResPath}", meshName, meshPathId, resPath);
            return null;
        }

        byte[] vBytes = new byte[streamSize];
        using (var fs = new FileStream(resPath, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            fs.Seek(streamOffset, SeekOrigin.Begin);
            int read = 0;
            while (read < streamSize)
            {
                int r = fs.Read(vBytes, read, (int)(streamSize - read));
                if (r <= 0) break;
                read += r;
            }
        }

        int stride = (int)(streamSize / vCount);

        Vector3[] vertices = new Vector3[vCount];
        Vector3[] normals = new Vector3[vCount];
        Vector4[] tangents = new Vector4[vCount];
        Vector2[] uv0 = new Vector2[vCount];

        for (int i = 0; i < vCount; i++)
        {
            int baseOff = i * stride;

            // Position (Ch 0: float x, y, z)
            float px = BitConverter.ToSingle(vBytes, baseOff + 0);
            float py = BitConverter.ToSingle(vBytes, baseOff + 4);
            float pz = BitConverter.ToSingle(vBytes, baseOff + 8);
            vertices[i] = new Vector3(px, py, pz);

            // Normal (Ch 1: half x, y, z, w at offset 12)
            if (baseOff + 18 <= streamSize)
            {
                float nx = HalfToFloat(BitConverter.ToUInt16(vBytes, baseOff + 12));
                float ny = HalfToFloat(BitConverter.ToUInt16(vBytes, baseOff + 14));
                float nz = HalfToFloat(BitConverter.ToUInt16(vBytes, baseOff + 16));
                normals[i] = new Vector3(nx, ny, nz);
            }

            // Tangent (Ch 2: half x, y, z, w at offset 20)
            if (baseOff + 28 <= streamSize)
            {
                float tx = HalfToFloat(BitConverter.ToUInt16(vBytes, baseOff + 20));
                float ty = HalfToFloat(BitConverter.ToUInt16(vBytes, baseOff + 22));
                float tz = HalfToFloat(BitConverter.ToUInt16(vBytes, baseOff + 24));
                float tw = HalfToFloat(BitConverter.ToUInt16(vBytes, baseOff + 26));
                tangents[i] = new Vector4(tx, ty, tz, tw);
            }

            // UV0 (Ch 4: float u, v at offset 28)
            if (baseOff + 36 <= streamSize)
            {
                float u = BitConverter.ToSingle(vBytes, baseOff + 28);
                float v = BitConverter.ToSingle(vBytes, baseOff + 32);
                uv0[i] = new Vector2(u, v);
            }
        }

        // Indices
        var idxField = mBf["m_IndexBuffer"]["Array"];
        byte[] idxBytes = idxField.AsByteArray;
        int idxCount = idxBytes.Length / 2;
        int[] triangles = new int[idxCount];
        for (int i = 0; i < idxCount; i++)
        {
            triangles[i] = BitConverter.ToUInt16(idxBytes, i * 2);
        }

        Mesh mesh = new Mesh
        {
            name = meshName,
            vertices = vertices,
            normals = normals,
            tangents = tangents,
            uv = uv0,
            triangles = triangles
        };
        mesh.RecalculateBounds();

        meshCache[meshPathId] = mesh;
        return mesh;
    }

    private static void EnsureRequiredComponents(GameObject root)
    {
        if (root.GetComponent<TrackMarker>() == null)
        {
            root.AddComponent<TrackMarker>();
        }

        if (root.GetComponent<TrackRelativePosition>() == null)
        {
            root.AddComponent<TrackRelativePosition>();
        }

        // Add CTCSignalModelController to child if missing
        var modelCtrlChild = root.transform.Find("Model Controller");
        if (modelCtrlChild != null && modelCtrlChild.GetComponent<CTCSignalModelController>() == null)
        {
            modelCtrlChild.gameObject.AddComponent<CTCSignalModelController>();
        }
    }

    private static Shader GetUrpLitShader()
    {
        Shader? shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader != null) return shader;

        var allShaders = Resources.FindObjectsOfTypeAll<Shader>();
        if (allShaders != null && allShaders.Length > 0)
        {
            shader = allShaders.FirstOrDefault(s => s.name == "Universal Render Pipeline/Lit")
                     ?? allShaders.FirstOrDefault(s => s.name == "Universal Render Pipeline/Simple Lit")
                     ?? allShaders.FirstOrDefault(s => s.name.StartsWith("Universal Render Pipeline/"));
            if (shader != null) return shader;
        }

        var allMaterials = Resources.FindObjectsOfTypeAll<Material>();
        if (allMaterials != null && allMaterials.Length > 0)
        {
            var matWithShader = allMaterials.FirstOrDefault(m => m != null && m.shader != null && m.shader.name == "Universal Render Pipeline/Lit")
                                ?? allMaterials.FirstOrDefault(m => m != null && m.shader != null && m.shader.name.StartsWith("Universal Render Pipeline/"));
            if (matWithShader?.shader != null) return matWithShader.shader;
        }

        return Shader.Find("Universal Render Pipeline/Lit")
               ?? Shader.Find("Universal Render Pipeline/Simple Lit")
               ?? Shader.Find("Standard")
               ?? Shader.Find("Diffuse")
               ?? Shader.Find("Unlit/Texture");
    }

    private static Material? LoadMaterial(
        AssetsFileInstance shared4Inst,
        AssetsManager manager,
        long matPathId,
        string dataPath,
        Dictionary<long, Texture2D> textureCache,
        Dictionary<long, Material> materialCache)
    {
        if (materialCache.TryGetValue(matPathId, out var cachedMat))
        {
            return cachedMat;
        }

        var matInf = shared4Inst.file.AssetInfos.FirstOrDefault(a => a.PathId == matPathId);
        if (matInf == null) return null;

        var matBf = manager.GetBaseField(shared4Inst, matInf);
        string matName = matBf["m_Name"].AsString;

        Shader shader = GetUrpLitShader();
        Material mat = new Material(shader)
        {
            name = matName
        };

        // 1. Saved Colors
        var colors = matBf["m_SavedProperties"]["m_Colors"]["Array"].Children;
        foreach (var cl in colors)
        {
            string propName = cl["first"].AsString;
            var cObj = cl["second"];
            Color color = new Color(cObj["r"].AsFloat, cObj["g"].AsFloat, cObj["b"].AsFloat, cObj["a"].AsFloat);
            mat.SetColor(propName, color);
            if (propName == "_BaseColor")
            {
                mat.SetColor("_Color", color);
                mat.color = color;
            }
        }

        // 2. Saved Floats
        var floats = matBf["m_SavedProperties"]["m_Floats"]["Array"].Children;
        foreach (var fl in floats)
        {
            string propName = fl["first"].AsString;
            float val = fl["second"].AsFloat;
            mat.SetFloat(propName, val);
        }

        // 3. Saved Textures
        var texEnvs = matBf["m_SavedProperties"]["m_TexEnvs"]["Array"].Children;
        foreach (var te in texEnvs)
        {
            string propName = te["first"].AsString;
            var tPtr = te["second"]["m_Texture"];
            long texPathId = tPtr["m_PathID"].AsLong;

            if (texPathId != 0)
            {
                bool isNormal = propName.IndexOf("Bump", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                propName.IndexOf("Normal", StringComparison.OrdinalIgnoreCase) >= 0;

                Texture2D? tex = LoadTexture(shared4Inst, manager, texPathId, dataPath, textureCache, isNormal);
                if (tex != null)
                {
                    mat.SetTexture(propName, tex);

                    if (propName == "_BaseMap" || propName == "_MainTex")
                    {
                        mat.SetTexture("_BaseMap", tex);
                        mat.SetTexture("_MainTex", tex);
                        mat.mainTexture = tex;
                    }
                    else if (propName == "_BumpMap")
                    {
                        mat.SetTexture("_BumpMap", tex);
                        mat.EnableKeyword("_NORMALMAP");
                    }
                    else if (propName == "_OcclusionMap")
                    {
                        mat.SetTexture("_OcclusionMap", tex);
                        mat.EnableKeyword("_OCCLUSIONMAP");
                    }
                    else if (propName == "_SpecGlossMap" || propName == "_MetallicGlossMap")
                    {
                        mat.SetTexture(propName, tex);
                        mat.EnableKeyword("_METALLICSPECGLOSSMAP");
                    }
                    else if (propName == "_EmissionMap")
                    {
                        mat.SetTexture("_EmissionMap", tex);
                        mat.EnableKeyword("_EMISSION");
                    }

                    var scale = te["second"]["m_Scale"];
                    var offset = te["second"]["m_Offset"];
                    mat.SetTextureScale(propName, new Vector2(scale["x"].AsFloat, scale["y"].AsFloat));
                    mat.SetTextureOffset(propName, new Vector2(offset["x"].AsFloat, offset["y"].AsFloat));
                }
            }
        }

        // 4. Shader Keywords from Asset
        if (!matBf["m_ShaderKeywords"].IsDummy)
        {
            string kwStr = matBf["m_ShaderKeywords"].AsString;
            if (!string.IsNullOrEmpty(kwStr))
            {
                foreach (var kw in kwStr.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    mat.EnableKeyword(kw);
                }
            }
        }

        // 5. Custom Render Queue & Transparent Handling
        if (!matBf["m_CustomRenderQueue"].IsDummy)
        {
            int queue = matBf["m_CustomRenderQueue"].AsInt;
            if (queue > 0)
            {
                mat.renderQueue = queue;
            }
        }

        if (mat.HasProperty("_Surface") && mat.GetFloat("_Surface") == 1f)
        {
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", 0f);
            mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            mat.SetInt("_ZWrite", 0);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        }

        materialCache[matPathId] = mat;
        return mat;
    }

    private static Texture2D? LoadTexture(
        AssetsFileInstance shared4Inst,
        AssetsManager manager,
        long texPathId,
        string dataPath,
        Dictionary<long, Texture2D> textureCache,
        bool isLinear = false)
    {
        if (textureCache.TryGetValue(texPathId, out var cachedTex))
        {
            return cachedTex;
        }

        var tInf = shared4Inst.file.AssetInfos.FirstOrDefault(a => a.PathId == texPathId);
        if (tInf == null) return null;

        var tBf = manager.GetBaseField(shared4Inst, tInf);
        string texName = tBf["m_Name"].AsString;
        int width = tBf["m_Width"].AsInt;
        int height = tBf["m_Height"].AsInt;
        int formatInt = tBf["m_TextureFormat"].AsInt;

        var streamData = tBf["m_StreamData"];
        long streamOffset = streamData["offset"].AsLong;
        long streamSize = streamData["size"].AsLong;
        string resPath = Path.Combine(dataPath, streamData["path"].AsString);

        if (!File.Exists(resPath) || width <= 0 || height <= 0 || streamSize <= 0)
        {
            return null;
        }

        byte[] rawBytes = new byte[streamSize];
        using (var fs = new FileStream(resPath, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            fs.Seek(streamOffset, SeekOrigin.Begin);
            int read = 0;
            while (read < streamSize)
            {
                int r = fs.Read(rawBytes, read, (int)(streamSize - read));
                if (r <= 0) break;
                read += r;
            }
        }

        TextureFormat format = (TextureFormat)formatInt;
        Texture2D tex = new Texture2D(width, height, format, true, isLinear)
        {
            name = texName,
            wrapMode = TextureWrapMode.Repeat,
            filterMode = FilterMode.Bilinear
        };
        tex.LoadRawTextureData(rawBytes);
        tex.Apply(false, true);

        textureCache[texPathId] = tex;
        return tex;
    }

    private static float HalfToFloat(ushort h)
    {
        int s = (h >> 15) & 0x0001;
        int e = (h >> 10) & 0x001f;
        int f = h & 0x03ff;

        if (e == 0)
        {
            if (f == 0) return s != 0 ? -0.0f : 0.0f;
            while ((f & 0x0400) == 0) { f <<= 1; e--; }
            e++; f &= ~0x0400;
        }
        else if (e == 31)
        {
            if (f == 0) return s != 0 ? float.NegativeInfinity : float.PositiveInfinity;
            return float.NaN;
        }

        e = e + (127 - 15);
        f = f << 13;
        int bits = (s << 31) | (e << 23) | f;
        return BitConverter.ToSingle(BitConverter.GetBytes(bits), 0);
    }
}
