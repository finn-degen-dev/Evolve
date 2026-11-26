using UnityEngine;
using System.Collections.Generic;

public class PlantVisualizer : MonoBehaviour
{
    public Material branchMaterial;
    public Material leafMaterial;
    
    public Dictionary<string, FloraProfile> availableFlora = new Dictionary<string, FloraProfile>();

    public void BuildPlant(PlantDNA dna, float growthScale, uint plantId)
    {
        foreach(Transform child in transform) {
            if (Application.isPlaying) Destroy(child.gameObject);
            else DestroyImmediate(child.gameObject);
        }

        if (branchMaterial == null) {
            Shader shader = Shader.Find("Shader Graphs/SH_UniversalToon");
            if (shader == null) shader = Shader.Find("Standard");
            branchMaterial = new Material(shader);
            
            Color c1 = new Color(0.65f, 0.5f, 0.35f); 
            Color c2 = new Color(c1.r * 0.75f, c1.g * 0.75f, c1.b * 0.8f + 0.05f); 
            
            if (branchMaterial.HasProperty("_Col1")) branchMaterial.SetColor("_Col1", c1);
            else branchMaterial.color = c1;
            
            if (branchMaterial.HasProperty("_Col2")) branchMaterial.SetColor("_Col2", c2);
        }
        
        if (leafMaterial == null) {
            Shader shader = Shader.Find("Shader Graphs/SH_UniversalToon");
            if (shader == null) shader = Shader.Find("Standard");
            leafMaterial = new Material(shader);
            
            if (leafMaterial.HasProperty("_AlphaClipThreshold")) leafMaterial.SetFloat("_AlphaClipThreshold", 0.5f);
            leafMaterial.SetFloat("_AlphaTest", 1f);
            leafMaterial.EnableKeyword("_ALPHATEST_ON");
            
            Color lc1_ = dna.LeafColor;
            Color lc2_ = new Color(lc1_.r * 0.75f, lc1_.g * 0.75f, lc1_.b * 0.8f + 0.05f); 
            
            if (leafMaterial.HasProperty("_Col1")) leafMaterial.SetColor("_Col1", lc1_);
            else leafMaterial.color = lc1_;
            
            if (leafMaterial.HasProperty("_Col2")) leafMaterial.SetColor("_Col2", lc2_);
        }

        ApplyFlora(branchMaterial, dna.BarkPattern, false);
        ApplyFlora(leafMaterial, dna.LeafPattern, true);

        Mesh branchMesh = new Mesh { name = "ProceduralBranches" };
        List<Vector3> verts = new List<Vector3>();
        List<Vector3> vNormals = new List<Vector3>();
        List<Vector2> vUvs = new List<Vector2>();
        List<int> tris = new List<int>();

        Mesh leafMesh = new Mesh { name = "ProceduralLeaves" };
        List<Vector3> lVerts = new List<Vector3>();
        List<Vector3> lNormals = new List<Vector3>();
        List<Vector2> lUvs = new List<Vector2>();
        List<int> lTris = new List<int>();

        GenerateBranch(Vector3.zero, Vector3.up, 0, 0f, dna, growthScale, verts, vNormals, vUvs, tris, lVerts, lNormals, lUvs, lTris);

        branchMesh.SetVertices(verts);
        branchMesh.SetNormals(vNormals);
        branchMesh.SetUVs(0, vUvs);
        branchMesh.SetTriangles(tris, 0);
        branchMesh.RecalculateBounds();
        branchMesh.RecalculateTangents();

        leafMesh.SetVertices(lVerts);
        leafMesh.SetNormals(lNormals);
        leafMesh.SetUVs(0, lUvs);
        leafMesh.SetTriangles(lTris, 0);
        leafMesh.RecalculateBounds();
        leafMesh.RecalculateTangents();

        Color32 plantIdColor = new Color32((byte)(plantId & 0xFF), (byte)((plantId >> 8) & 0xFF), (byte)((plantId >> 16) & 0xFF), 128);
        List<Color32> bColors = new List<Color32>();
        for (int i = 0; i < verts.Count; i++) bColors.Add(plantIdColor);
        branchMesh.SetColors(bColors);
        
        List<Color32> lColors = new List<Color32>();
        for (int i = 0; i < lVerts.Count; i++) lColors.Add(plantIdColor);
        leafMesh.SetColors(lColors);

        GameObject branchObj = new GameObject("Branches");
        branchObj.transform.SetParent(transform, false);
        branchObj.AddComponent<MeshFilter>().sharedMesh = branchMesh;
        MeshRenderer branchMR = branchObj.AddComponent<MeshRenderer>();
        branchMR.sharedMaterial = branchMaterial;
        
        // Add Collider so the hover scanner can hit the tree!
        MeshCollider branchMc = branchObj.AddComponent<MeshCollider>();
        branchMc.sharedMesh = branchMesh;

        MaterialPropertyBlock branchMpb = new MaterialPropertyBlock();
        if (branchMaterial.HasProperty("_Tex") && branchMaterial.GetTexture("_Tex") != null) {
            branchMpb.SetTexture("_Tex", branchMaterial.GetTexture("_Tex"));
        }
        branchMpb.SetFloat("_AlphaClipThreshold", -1f); 
        
        Random.State oldState = Random.state;
        Random.InitState((int)plantId);

        // Check if this is a "Coral" (LeafSize == 0 is our heuristic) and assign a vibrant random color to the bark!
        Color baseBark = dna.LeafSize <= 0.01f ? Random.ColorHSV(0f, 1f, 0.7f, 1f, 0.8f, 1f) : new Color(0.65f, 0.5f, 0.35f);
        
        Color barkColor = new Color(
            Mathf.Clamp01(baseBark.r + Random.Range(-0.05f, 0.15f)), 
            Mathf.Clamp01(baseBark.g + Random.Range(-0.05f, 0.15f)), 
            Mathf.Clamp01(baseBark.b + Random.Range(-0.05f, 0.15f))
        );
        branchMpb.SetColor("_Col1", barkColor);
        branchMpb.SetColor("_Col2", new Color(barkColor.r * 0.75f, barkColor.g * 0.75f, barkColor.b * 0.8f + 0.05f));
        branchMR.SetPropertyBlock(branchMpb);

        GameObject leafObj = new GameObject("Leaves");
        leafObj.transform.SetParent(transform, false);
        leafObj.AddComponent<MeshFilter>().sharedMesh = leafMesh;
        MeshRenderer leafMR = leafObj.AddComponent<MeshRenderer>();
        leafMR.sharedMaterial = leafMaterial;

        MaterialPropertyBlock leafMpb = new MaterialPropertyBlock();
        if (leafMaterial.HasProperty("_Tex") && leafMaterial.GetTexture("_Tex") != null) {
            leafMpb.SetTexture("_Tex", leafMaterial.GetTexture("_Tex"));
        }
        leafMpb.SetFloat("_AlphaClipThreshold", 0.5f);

        float h, s, v;
        Color.RGBToHSV(dna.LeafColor, out h, out s, out v);
        h = Mathf.Repeat(h + Random.Range(-0.15f, 0.15f), 1f);
        s = Mathf.Clamp01(s + Random.Range(-0.2f, 0.2f));
        v = Mathf.Clamp01(v + Random.Range(-0.1f, 0.2f));
        Color lc1 = Color.HSVToRGB(h, s, v);
        Color lc2 = new Color(lc1.r * 0.75f, lc1.g * 0.75f, lc1.b * 0.8f + 0.05f);

        leafMpb.SetColor("_Col1", lc1);
        leafMpb.SetColor("_Col2", lc2);
        leafMR.SetPropertyBlock(leafMpb);
        
        Random.state = oldState;

        int layer = LayerMask.NameToLayer("ID");
        if (layer > -1) { branchObj.layer = layer; leafObj.layer = layer; }
        
        IDMapObject branchIdObj = branchObj.AddComponent<IDMapObject>();
        if (branchIdObj != null)
        {
            branchIdObj.groupId = plantId;
            branchIdObj.setColorsOnStart = false;
        }
        
        IDMapObject leafIdObj = leafObj.AddComponent<IDMapObject>();
        if (leafIdObj != null)
        {
            leafIdObj.groupId = plantId;
            leafIdObj.setColorsOnStart = false;
        }
    }
    
    private void ApplyFlora(Material mat, string pattern, bool isLeaf)
    {
        if (!string.IsNullOrEmpty(pattern) && availableFlora.TryGetValue(pattern, out FloraProfile flora))
        {
            if (mat.HasProperty("_Tex") && flora.BaseTexture != null) mat.SetTexture("_Tex", flora.BaseTexture); 
            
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

    private void GenerateBranch(Vector3 start, Vector3 dir, int depth, float startV, PlantDNA dna, float scale, List<Vector3> verts, List<Vector3> vNormals, List<Vector2> vUvs, List<int> tris, List<Vector3> lVerts, List<Vector3> lNormals, List<Vector2> lUvs, List<int> lTris)
    {
        if (depth > dna.MaxDepth) return;

        Vector3 gravity = Vector3.down * dna.Gravitropism;
        Vector3 light = Vector3.up * dna.Phototropism; 
        
        Vector3 modifiedDir = (dir + gravity + light).normalized;
        
        float length = dna.InternodeLength * scale * (1f - (float)depth / (dna.MaxDepth + 1));
        float radius = length * 0.15f;
        
        Vector3 actualStart = depth == 0 ? start : start - modifiedDir * radius * 0.8f;
        Vector3 end = start + modifiedDir * length;

        float endV = startV + (length * 0.05f);

        int radialSegments = 5;
        int vStart = verts.Count;
        
        Vector3 right = Vector3.Cross(modifiedDir, Vector3.forward);
        if (right.sqrMagnitude < 0.01f) right = Vector3.Cross(modifiedDir, Vector3.right);
        right.Normalize();
        Vector3 up = Vector3.Cross(right, modifiedDir).normalized;

        for (int i = 0; i <= radialSegments; i++)
        {
            float angle = (float)i / radialSegments * Mathf.PI * 2f;
            Vector3 normal = (right * Mathf.Cos(angle) + up * Mathf.Sin(angle)).normalized;
            Vector3 offset = normal * radius;
            
            float uMapping = (float)i / radialSegments;
            
            verts.Add(actualStart + offset);
            vUvs.Add(new Vector2(uMapping, startV));
            vNormals.Add(normal);
            
            verts.Add(end + normal * (radius * 0.5f));
            vUvs.Add(new Vector2(uMapping, endV));
            vNormals.Add(normal);
        }

        for (int i = 0; i < radialSegments; i++)
        {
            int baseIdx = vStart + i * 2;
            
            tris.Add(baseIdx); tris.Add(baseIdx + 2); tris.Add(baseIdx + 1);
            tris.Add(baseIdx + 1); tris.Add(baseIdx + 2); tris.Add(baseIdx + 3);
        }

        // Only generate leaf geometry if LeafSize is strictly > 0. (Corals/Dead Trees have 0)
        if (depth >= dna.MaxDepth - 1 && dna.LeafSize > 0.01f)
        {
            int lvStart = lVerts.Count;
            float leafSize = dna.LeafSize * scale;
            
            Vector3 leafRight = right * (leafSize * 0.5f);
            
            Vector3 tilt = new Vector3(Random.Range(-0.1f, 0.1f), Random.Range(-0.1f, 0.1f), Random.Range(-0.1f, 0.1f)) * leafSize;
            Vector3 fwdOff = (modifiedDir * leafSize) + tilt;
            
            lVerts.Add(end - leafRight); lUvs.Add(new Vector2(0, 0));
            lVerts.Add(end + fwdOff - leafRight); lUvs.Add(new Vector2(0, 1));
            lVerts.Add(end + fwdOff + leafRight); lUvs.Add(new Vector2(1, 1));
            lVerts.Add(end + leafRight); lUvs.Add(new Vector2(1, 0));

            lVerts.Add(end - leafRight); lUvs.Add(new Vector2(0, 0));
            lVerts.Add(end + fwdOff - leafRight); lUvs.Add(new Vector2(0, 1));
            lVerts.Add(end + fwdOff + leafRight); lUvs.Add(new Vector2(1, 1));
            lVerts.Add(end + leafRight); lUvs.Add(new Vector2(1, 0));

            Vector3 frontNormal = Vector3.Cross((end + fwdOff - leafRight) - (end - leafRight), (end + leafRight) - (end - leafRight)).normalized;
            if (Vector3.Dot(frontNormal, modifiedDir) < 0) frontNormal = -frontNormal;

            for(int i=0; i<4; i++) lNormals.Add(frontNormal);
            for(int i=0; i<4; i++) lNormals.Add(-frontNormal);

            lTris.Add(lvStart); lTris.Add(lvStart + 1); lTris.Add(lvStart + 2);
            lTris.Add(lvStart); lTris.Add(lvStart + 2); lTris.Add(lvStart + 3);
            
            lTris.Add(lvStart + 4); lTris.Add(lvStart + 6); lTris.Add(lvStart + 5);
            lTris.Add(lvStart + 4); lTris.Add(lvStart + 7); lTris.Add(lvStart + 6);
        }

        if (depth < dna.MaxDepth)
        {
            for (int i = 0; i < dna.BranchesPerNode; i++)
            {
                float pitch = dna.BranchAnglePitch * (i % 2 == 0 ? 1 : -1) * (1f + Random.Range(-0.2f, 0.2f));
                float yaw = dna.BranchAngleYaw * i * (1f + Random.Range(-0.1f, 0.1f));
                
                Quaternion rot = Quaternion.LookRotation(modifiedDir, up) * Quaternion.Euler(pitch, yaw, 0);
                Vector3 childDir = rot * Vector3.forward;
                
                GenerateBranch(end, childDir, depth + 1, endV, dna, scale, verts, vNormals, vUvs, tris, lVerts, lNormals, lUvs, lTris);
            }
        }
    }
}
