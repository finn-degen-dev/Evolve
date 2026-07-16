using UnityEngine;
using System.Collections.Generic;

public class PlantVisualizer : MonoBehaviour
{
    public Material branchMaterial;
    public Material leafMaterial;
    
    // Decoupled to use Flora profiles exclusively instead of Animal skins
    public Dictionary<string, FloraProfile> availableFlora = new Dictionary<string, FloraProfile>();

    public void BuildPlant(PlantDNA dna, float growthScale, uint plantId)
    {
        // Cleanup old meshes before rebuilding the plant
        foreach(Transform child in transform) {
            if (Application.isPlaying) Destroy(child.gameObject);
            else DestroyImmediate(child.gameObject);
        }

        if (branchMaterial == null) {
            Shader shader = Shader.Find("Shader Graphs/SH_UniversalToon");
            if (shader == null) shader = Shader.Find("Standard");
            branchMaterial = new Material(shader);
            
            Color c1 = new Color(0.35f, 0.25f, 0.15f);
            Color c2 = new Color(c1.r * 0.75f, c1.g * 0.75f, c1.b * 0.8f + 0.05f); // Subtly darker, tiny blue shift
            
            if (branchMaterial.HasProperty("_Col1")) branchMaterial.SetColor("_Col1", c1);
            else branchMaterial.color = c1;
            
            if (branchMaterial.HasProperty("_Col2")) branchMaterial.SetColor("_Col2", c2);
        }
        
        if (leafMaterial == null) {
            Shader shader = Shader.Find("Shader Graphs/SH_UniversalToon");
            if (shader == null) shader = Shader.Find("Standard");
            leafMaterial = new Material(shader);
            
            // Support Alpha Cutout for procedural quad leaves to map shapes correctly
            if (leafMaterial.HasProperty("_AlphaClipThreshold")) leafMaterial.SetFloat("_AlphaClipThreshold", 0.5f);
            leafMaterial.SetFloat("_AlphaTest", 1f);
            leafMaterial.EnableKeyword("_ALPHATEST_ON");
            
            Color lc1 = dna.LeafColor;
            Color lc2 = new Color(lc1.r * 0.75f, lc1.g * 0.75f, lc1.b * 0.8f + 0.05f); // Subtly darker, tiny blue shift
            
            if (leafMaterial.HasProperty("_Col1")) leafMaterial.SetColor("_Col1", lc1);
            else leafMaterial.color = lc1;
            
            if (leafMaterial.HasProperty("_Col2")) leafMaterial.SetColor("_Col2", lc2);
        }

        // Apply Skins dynamically
        ApplyFlora(branchMaterial, dna.BarkPattern, false);
        ApplyFlora(leafMaterial, dna.LeafPattern, true);

        Mesh branchMesh = new Mesh { name = "ProceduralBranches" };
        List<Vector3> verts = new List<Vector3>();
        List<Vector2> vUvs = new List<Vector2>();
        List<int> tris = new List<int>();

        Mesh leafMesh = new Mesh { name = "ProceduralLeaves" };
        List<Vector3> lVerts = new List<Vector3>();
        List<Vector2> lUvs = new List<Vector2>();
        List<int> lTris = new List<int>();
        List<Color> lColors = new List<Color>();

        GenerateBranch(Vector3.zero, Vector3.up, 0, 0f, dna, growthScale, verts, vUvs, tris, lVerts, lUvs, lTris, lColors);

        branchMesh.SetVertices(verts);
        branchMesh.SetUVs(0, vUvs);
        branchMesh.SetTriangles(tris, 0);
        branchMesh.RecalculateNormals();
        branchMesh.RecalculateBounds();

        leafMesh.SetVertices(lVerts);
        leafMesh.SetUVs(0, lUvs);
        leafMesh.SetTriangles(lTris, 0);
        leafMesh.SetColors(lColors);
        leafMesh.RecalculateNormals();
        leafMesh.RecalculateBounds();

        GameObject branchObj = new GameObject("Branches");
        branchObj.transform.SetParent(transform, false);
        branchObj.AddComponent<MeshFilter>().sharedMesh = branchMesh;
        MeshRenderer branchMR = branchObj.AddComponent<MeshRenderer>();
        branchMR.sharedMaterial = branchMaterial;
        SetupIDAndLayer(branchObj, plantId, branchMesh);

        // Make sure the ID pass knows this branch shouldn't be clipped
        MaterialPropertyBlock branchMpb = new MaterialPropertyBlock();
        if (branchMaterial.HasProperty("_Tex") && branchMaterial.GetTexture("_Tex") != null) {
            branchMpb.SetTexture("_Tex", branchMaterial.GetTexture("_Tex"));
        }
        branchMpb.SetFloat("_AlphaClipThreshold", -1f); 
        branchMR.SetPropertyBlock(branchMpb);

        GameObject leafObj = new GameObject("Leaves");
        leafObj.transform.SetParent(transform, false);
        leafObj.AddComponent<MeshFilter>().sharedMesh = leafMesh;
        MeshRenderer leafMR = leafObj.AddComponent<MeshRenderer>();
        leafMR.sharedMaterial = leafMaterial;
        SetupIDAndLayer(leafObj, plantId, leafMesh);

        // Apply MaterialPropertyBlock so the Override Material (ID Pass) picks up the texture to perform Alpha Clipping properly!
        MaterialPropertyBlock leafMpb = new MaterialPropertyBlock();
        if (leafMaterial.HasProperty("_Tex") && leafMaterial.GetTexture("_Tex") != null) {
            leafMpb.SetTexture("_Tex", leafMaterial.GetTexture("_Tex"));
        }
        leafMpb.SetFloat("_AlphaClipThreshold", 0.5f);
        leafMR.SetPropertyBlock(leafMpb);
    }
    
    private void ApplyFlora(Material mat, string pattern, bool isLeaf)
    {
        if (!string.IsNullOrEmpty(pattern) && availableFlora.TryGetValue(pattern, out FloraProfile flora))
        {
            if (mat.HasProperty("_Tex") && flora.BaseTexture != null) mat.SetTexture("_Tex", flora.BaseTexture); 
            
            // Force exactly 1x1 mapping on leaves so drawn custom alpha shapes fit onto the standard quad flawlessly
            Vector2 finalScale = isLeaf ? new Vector2(1, 1) : flora.TextureScale;
            if (mat.HasProperty("_TexScale")) mat.SetVector("_TexScale", new Vector4(finalScale.x, finalScale.y, 0, 0)); 
            
            if (mat.HasProperty("_USE_TEXTURE")) mat.SetFloat("_USE_TEXTURE", 1f);
            mat.EnableKeyword("_USE_TEXTURE");
            mat.EnableKeyword("_USE_TEXTURE_ON");
            mat.EnableKeyword("USE_TEXTURE");
            mat.EnableKeyword("USE_TEXTURE_ON");
        }
        else
        {
            if (mat.HasProperty("_USE_TEXTURE")) mat.SetFloat("_USE_TEXTURE", 0f);
            mat.DisableKeyword("_USE_TEXTURE");
            mat.DisableKeyword("_USE_TEXTURE_ON");
            mat.DisableKeyword("USE_TEXTURE");
            mat.DisableKeyword("USE_TEXTURE_ON");
        }
    }
    
    private void SetupIDAndLayer(GameObject obj, uint creatureId, Mesh mesh)
    {
        int layer = LayerMask.NameToLayer("ID");
        if (layer > -1) obj.layer = layer;
        
        IDMapObject idObj = obj.AddComponent<IDMapObject>();
        idObj.groupId = creatureId;

        Color32 idColor32 = new Color32((byte)((creatureId) & 0xFF), (byte)((creatureId >> 8) & 0xFF), (byte)((creatureId >> 16) & 0xFF), (byte)((creatureId >> 24) & 0xFF));
        Color32[] colors32 = new Color32[mesh.vertexCount];
        for (int i = 0; i < colors32.Length; i++) colors32[i] = idColor32;
        mesh.colors32 = colors32;
    }

    private void GenerateBranch(Vector3 start, Vector3 dir, int depth, float startV, PlantDNA dna, float scale, List<Vector3> verts, List<Vector2> vUvs, List<int> tris, List<Vector3> lVerts, List<Vector2> lUvs, List<int> lTris, List<Color> lColors)
    {
        if (depth > dna.MaxDepth) return;

        // Apply tropism (gravitational pull and light phototropism attraction)
        Vector3 gravity = Vector3.down * dna.Gravitropism;
        Vector3 light = Vector3.up * dna.Phototropism; // Simplifying light direction as upwards
        
        Vector3 modifiedDir = (dir + gravity + light).normalized;
        
        float length = dna.InternodeLength * scale * (1f - (float)depth / (dna.MaxDepth + 1));
        float radius = length * 0.15f;
        
        // Push actual branch start point back into the parent joint's radius to seamlessly hide gaps
        Vector3 actualStart = depth == 0 ? start : start - modifiedDir * radius * 0.8f;
        Vector3 end = start + modifiedDir * length;

        // Map world space length directly to V coordinates to maintain physical texture continuity.
        // Reduced from 0.1f to 0.05f to make default bark textures twice as large/readable.
        float endV = startV + (length * 0.05f);

        // Create volumetric cylinder for the branch
        int radialSegments = 5;
        int vStart = verts.Count;
        
        Vector3 right = Vector3.Cross(modifiedDir, Vector3.forward);
        if (right.sqrMagnitude < 0.01f) right = Vector3.Cross(modifiedDir, Vector3.right);
        right.Normalize();
        Vector3 up = Vector3.Cross(right, modifiedDir).normalized;

        for (int i = 0; i <= radialSegments; i++)
        {
            float angle = (float)i / radialSegments * Mathf.PI * 2f;
            Vector3 offset = (right * Mathf.Cos(angle) + up * Mathf.Sin(angle));
            
            float uMapping = (float)i / radialSegments;
            
            verts.Add(actualStart + offset * radius);
            vUvs.Add(new Vector2(uMapping, startV));
            
            verts.Add(end + offset * (radius * 0.5f));
            vUvs.Add(new Vector2(uMapping, endV));
        }

        for (int i = 0; i < radialSegments; i++)
        {
            int baseIdx = vStart + i * 2;
            tris.Add(baseIdx); tris.Add(baseIdx + 1); tris.Add(baseIdx + 2);
            tris.Add(baseIdx + 2); tris.Add(baseIdx + 1); tris.Add(baseIdx + 3);
        }

        // Generate leaves at the extremities of the plant network
        if (depth >= dna.MaxDepth - 1)
        {
            int lvStart = lVerts.Count;
            float leafSize = dna.LeafSize * scale;
            
            Vector3 leafRight = right * (leafSize * 0.5f);
            
            // Add a small randomized tilt offset to each leaf so they catch directional lighting uniquely
            Vector3 tilt = new Vector3(Random.Range(-0.1f, 0.1f), Random.Range(-0.1f, 0.1f), Random.Range(-0.1f, 0.1f)) * leafSize;
            Vector3 fwdOff = (modifiedDir * leafSize) + tilt;
            
            // Standard Quad 2D setup facing outwards perfectly mapping to (0,0)->(1,1) UV space
            
            // Bottom-Left (0, 0)
            lVerts.Add(end - leafRight); lUvs.Add(new Vector2(0, 0));
            // Top-Left (0, 1)
            lVerts.Add(end + fwdOff - leafRight); lUvs.Add(new Vector2(0, 1));
            // Top-Right (1, 1)
            lVerts.Add(end + fwdOff + leafRight); lUvs.Add(new Vector2(1, 1));
            // Bottom-Right (1, 0)
            lVerts.Add(end + leafRight); lUvs.Add(new Vector2(1, 0));

            // Front Winding (Clockwise)
            lTris.Add(lvStart); lTris.Add(lvStart + 1); lTris.Add(lvStart + 2);
            lTris.Add(lvStart); lTris.Add(lvStart + 2); lTris.Add(lvStart + 3);
            
            // Back Winding (Counter-Clockwise)
            lTris.Add(lvStart); lTris.Add(lvStart + 2); lTris.Add(lvStart + 1);
            lTris.Add(lvStart); lTris.Add(lvStart + 3); lTris.Add(lvStart + 2);

            Color varColor = new Color(
                Mathf.Clamp01(dna.LeafColor.r + Random.Range(-0.05f, 0.05f)),
                Mathf.Clamp01(dna.LeafColor.g + Random.Range(-0.05f, 0.05f)),
                Mathf.Clamp01(dna.LeafColor.b + Random.Range(-0.05f, 0.05f))
            );
            
            for (int i = 0; i < 4; i++) lColors.Add(varColor);
        }

        // Spawn child branches recursively using mathematical fractal patterns
        if (depth < dna.MaxDepth)
        {
            for (int i = 0; i < dna.BranchesPerNode; i++)
            {
                float pitch = dna.BranchAnglePitch * (i % 2 == 0 ? 1 : -1) * (1f + Random.Range(-0.2f, 0.2f));
                float yaw = dna.BranchAngleYaw * i * (1f + Random.Range(-0.1f, 0.1f));
                
                Quaternion rot = Quaternion.LookRotation(modifiedDir, up) * Quaternion.Euler(pitch, yaw, 0);
                Vector3 childDir = rot * Vector3.forward;
                
                GenerateBranch(end, childDir, depth + 1, endV, dna, scale, verts, vUvs, tris, lVerts, lUvs, lTris, lColors);
            }
        }
    }
}
