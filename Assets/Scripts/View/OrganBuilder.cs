using UnityEngine;
using System.Collections.Generic;

public class OrganBuilder : MonoBehaviour
{
private Material _scleraMat;
private Material _pupilMat;
private Material _toothMat;
private Material _skinMat;

public void BuildOrgans(AnimalDNA dna, Transform rootBoneTransform)
{
    // 1. Clean up old organs
    foreach (Transform child in rootBoneTransform.GetComponentsInChildren<Transform>(true))
    {
        if (child.name.EndsWith("_Organ"))
        {
            if (Application.isPlaying) Destroy(child.gameObject);
            else DestroyImmediate(child.gameObject);
        }
    }

    if (dna.Organs == null || dna.Organs.Count == 0) return;

    // Ensure we share the same Creature ID as the flesh to keep the outline map grouped properly
    uint creatureId = 1;
    IDMapObject existingId = rootBoneTransform.GetComponentInChildren<IDMapObject>();
    if (existingId != null) creatureId = existingId.groupId;
    else creatureId = (uint)Random.Range(1, int.MaxValue);

    // Fetch the active flesh material to perfectly share the skin texture and color on the organs
    Material fleshSkinMat = null;
    SkinnedMeshRenderer[] smrs = rootBoneTransform.GetComponentsInChildren<SkinnedMeshRenderer>();
    foreach (var smr in smrs)
    {
        if (smr.name.Contains("Flesh"))
        {
            fleshSkinMat = smr.sharedMaterial;
            break;
        }
    }

    InitializeMaterials(dna, fleshSkinMat);

    // 2. Mount Parametric Organs
    foreach (var organ in dna.Organs)
    {
        Transform attachBone = FindTargetBone(organ, rootBoneTransform);
        if (attachBone == null) continue;

        BoneTag tag = attachBone.GetComponent<BoneTag>();
        float maxFleshRadius = tag != null && tag.SkinRadius > 0 ? tag.SkinRadius : 0.4f;
        float boneLength = tag != null && tag.bone != null ? tag.bone.Length : 0.5f;

        GameObject organObj = new GameObject($"{organ.Type}_Organ");
        organObj.transform.SetParent(attachBone);

        // Determine normalized length along the bone
        float attachmentT = organ.NormalizedAttachment > 0 ? organ.NormalizedAttachment : (organ.Type == OrganType.Mouth ? 0.8f : 0.5f);

        if (organ.Type == OrganType.Mouth)
        {
            float mouthLength = boneLength * organ.MorphLength * 0.6f;
            
            // Mount mouth procedurally along the bone length, push it back to embed it further into the head
            Vector3 mouthPos = attachBone.position + attachBone.forward * (boneLength * attachmentT) - attachBone.forward * (mouthLength * 0.5f);
            organObj.transform.position = mouthPos;
            
            // Keep upright while looking forward, respect attachment roll if needed
            Vector3 upDir = (Quaternion.AngleAxis(organ.SurfaceAngleAround, attachBone.forward) * attachBone.up).normalized;
            organObj.transform.rotation = Quaternion.LookRotation(attachBone.forward, upDir);
            
            BuildParametricMouth(organObj, organ, creatureId, maxFleshRadius, boneLength);
        }
        else
        {
            // Eyes, Ears - Mount along the bone
            Vector3 boneCenter = attachBone.position + attachBone.forward * (boneLength * attachmentT);
            Vector3 surfaceNormal = (Quaternion.AngleAxis(organ.SurfaceAngleAround, attachBone.forward) * attachBone.up).normalized;
            
            // Embed firmly into the skin based on the procedural width of the flesh
            float embedRadius = maxFleshRadius * 0.8f; 
            Vector3 mountPos = boneCenter + surfaceNormal * (embedRadius - organ.SurfaceDepth);
            
            organObj.transform.position = mountPos;

            if (organ.Type == OrganType.Eye)
            {
                // Predators (high MorphSharpness) have front-facing binocular eyes.
                // Prey (low MorphSharpness) have side-facing monocular eyes.
                float forwardBlend = Mathf.Clamp01((organ.MorphSharpness - 0.5f) * 0.5f); 
                Vector3 baseLook = Vector3.Slerp(surfaceNormal, attachBone.forward, forwardBlend).normalized;

                Vector3 eyeUp = attachBone.up;
                if (Mathf.Abs(Vector3.Dot(baseLook, eyeUp)) > 0.95f)
                {
                    eyeUp = attachBone.forward;
                }
                
                organObj.transform.rotation = Quaternion.LookRotation(baseLook, eyeUp);
                BuildParametricEye(organObj, organ, creatureId, maxFleshRadius, attachBone, surfaceNormal);
            }
            else if (organ.Type == OrganType.Ear)
            {
                organObj.transform.rotation = Quaternion.LookRotation(surfaceNormal, attachBone.forward);
                BuildParametricEar(organObj, organ, creatureId, maxFleshRadius);
            }
        }
    }
}

private void InitializeMaterials(AnimalDNA dna, Material sharedSkinMat)
{
    Shader toonShader = Shader.Find("Shader Graphs/SH_UniversalToon");
    if (toonShader == null) toonShader = Shader.Find("Standard");

    _scleraMat = new Material(toonShader);
    if (_scleraMat.HasProperty("_Col1")) _scleraMat.SetColor("_Col1", new Color(0.9f, 0.9f, 0.8f));
    if (_scleraMat.HasProperty("_USE_TEXTURE")) _scleraMat.SetFloat("_USE_TEXTURE", 0f);
    _scleraMat.DisableKeyword("_USE_TEXTURE");
    _scleraMat.DisableKeyword("USE_TEXTURE");

    _pupilMat = new Material(toonShader);
    if (_pupilMat.HasProperty("_Col1")) _pupilMat.SetColor("_Col1", Color.black);
    if (_pupilMat.HasProperty("_USE_TEXTURE")) _pupilMat.SetFloat("_USE_TEXTURE", 0f);
    _pupilMat.DisableKeyword("_USE_TEXTURE");
    _pupilMat.DisableKeyword("USE_TEXTURE");

    _toothMat = new Material(toonShader);
    if (_toothMat.HasProperty("_Col1")) _toothMat.SetColor("_Col1", new Color(0.95f, 0.95f, 0.9f));
    if (_toothMat.HasProperty("_USE_TEXTURE")) _toothMat.SetFloat("_USE_TEXTURE", 0f);
    _toothMat.DisableKeyword("_USE_TEXTURE");
    _toothMat.DisableKeyword("USE_TEXTURE");
    
    // Sync texture identically with body flesh
    if (sharedSkinMat != null)
    {
        _skinMat = sharedSkinMat;
    }
    else
    {
        _skinMat = new Material(toonShader);
        if (_skinMat.HasProperty("_Col1")) _skinMat.SetColor("_Col1", dna.Skin.PrimaryColor);
        if (_skinMat.HasProperty("_USE_TEXTURE")) _skinMat.SetFloat("_USE_TEXTURE", 0f);
        _skinMat.DisableKeyword("_USE_TEXTURE");
        _skinMat.DisableKeyword("USE_TEXTURE");
    }
}

private Transform FindTargetBone(OrganDNA organ, Transform root)
{
    Transform[] allBones = root.GetComponentsInChildren<Transform>();
    if (!string.IsNullOrEmpty(organ.AttachedBoneName))
        foreach (Transform t in allBones) if (t.name == organ.AttachedBoneName) return t;
        
    string spineTarget = $"Spine_{organ.AttachedSegmentIndex}";
    foreach (Transform t in allBones) if (t.name == spineTarget || t.name == spineTarget + " (Root)") return t;
    return root;
}

private void SetupIDAndLayer(GameObject obj, uint creatureId)
{
    int layer = LayerMask.NameToLayer("ID");
    if (layer > -1) obj.layer = layer;

    IDMapObject idObj = obj.AddComponent<IDMapObject>();
    idObj.groupId = creatureId;

    MeshFilter mf = obj.GetComponent<MeshFilter>();
    if (mf != null && mf.sharedMesh != null)
    {
        Mesh mesh = mf.sharedMesh; 
        Color32 idColor32 = new Color32((byte)(creatureId & 0xFF), (byte)((creatureId >> 8) & 0xFF), (byte)((creatureId >> 16) & 0xFF), (byte)((creatureId >> 24) & 0xFF));
        Color32[] colors32 = new Color32[mesh.vertexCount];
        for (int i = 0; i < colors32.Length; i++) colors32[i] = idColor32;
        mesh.colors32 = colors32;
    }
}

// =========================================================================
// PROCEDURAL GENERATION
// =========================================================================

private void BuildParametricEye(GameObject root, OrganDNA organ, uint creatureId, float boneRadius, Transform attachBone, Vector3 surfaceNormal)
{
    float baseScale = boneRadius * 0.3f;

    bool isRightEye = Vector3.Dot(attachBone.right, surfaceNormal) > 0;

    Mesh eyeMesh = CreateProceduralEyeMesh(organ.MorphSharpness, isRightEye);

    MeshFilter mf = root.AddComponent<MeshFilter>();
    mf.sharedMesh = eyeMesh;

    MeshRenderer mr = root.AddComponent<MeshRenderer>();
    // Submeshes align directly to this material array: 0 = Skin, 1 = Sclera, 2 = Pupil
    mr.sharedMaterials = new Material[] { _skinMat, _scleraMat, _pupilMat };

    // Set scale based on DNA, maintaining its previously assigned world position properly
    root.transform.localScale = new Vector3(organ.MorphWidth * baseScale, organ.MorphWidth * baseScale, organ.MorphLength * baseScale);

    SetupIDAndLayer(root, creatureId);
}

private Mesh CreateProceduralEyeMesh(float sharpness, bool isRightEye)
{
    Mesh mesh = new Mesh { name = "ProceduralEye" };
    int res = 32; 
    List<Vector3> verts = new List<Vector3>();
    List<Vector2> uvs = new List<Vector2>();

    // Generate spherical vertices where Z+ is the front pole
    for (int v = 0; v <= res; v++)
    {
        float phi = Mathf.PI * (float)v / res; 
        for (int u = 0; u <= res; u++)
        {
            float theta = 2f * Mathf.PI * (float)u / res; 
            
            float z = Mathf.Cos(phi);
            float x = Mathf.Sin(phi) * Mathf.Cos(theta);
            float y = Mathf.Sin(phi) * Mathf.Sin(theta);
            
            verts.Add(new Vector3(x, y, z));
            uvs.Add(new Vector2((float)u / res, 1f - ((float)v / res)));
        }
    }

    List<int> skinTris = new List<int>();
    List<int> scleraTris = new List<int>();
    List<int> pupilTris = new List<int>();

    // Morph the eyelid gap based on sharpness (predators have wider/narrower shapes depending on preference)
    float heightLimit = Mathf.Lerp(0.45f, 0.25f, (sharpness - 0.2f) / 2.8f);
    heightLimit = Mathf.Clamp(heightLimit, 0.25f, 0.45f);

    float slant = 0f;
    if (sharpness > 1.2f) slant = 15f;
    else if (sharpness < 0.8f) slant = -15f;
    
    // Mirror the eyelid slant for the left eye
    if (!isRightEye) slant = -slant;

    // Build faces and assign them dynamically to submeshes based on their spherical position
    for (int v = 0; v < res; v++)
    {
        for (int u = 0; u < res; u++)
        {
            int i0 = v * (res + 1) + u; // Top Left
            int i1 = i0 + 1;            // Top Right
            int i2 = i0 + (res + 1);    // Bottom Left
            int i3 = i2 + 1;            // Bottom Right
            
            Vector3 center = (verts[i0] + verts[i1] + verts[i2] + verts[i3]) * 0.25f;
            center.Normalize();

            float px = center.x;
            float py = center.y;
            bool isPupil = false;
            
            // 1. Check Pupil Shape (Elliptical checks mapped to the sphere's front plane)
            if (sharpness > 1.2f) { // Vertical Slit (Predator)
                if ((px*px)/(0.08f*0.08f) + (py*py)/(0.35f*0.35f) < 1f) isPupil = true;
            } else if (sharpness < 0.8f) { // Horizontal Slit (Prey)
                if ((px*px)/(0.35f*0.35f) + (py*py)/(0.1f*0.1f) < 1f) isPupil = true;
            } else { // Round (General)
                if (px*px + py*py < 0.2f*0.2f) isPupil = true;
            }
            
            // 2. Check Sclera Shape (Almond shaped cut-out, slanted)
            Vector3 slantedDir = Quaternion.Euler(0, 0, slant) * center;
            
            // Taper the eyelid height towards the corners to create an almond shape
            float almondTaper = 1f - (slantedDir.x * slantedDir.x) / (0.75f * 0.75f);
            float currentHeight = heightLimit * Mathf.Max(0f, almondTaper);
            
            // Z > 0.1 prevents the back of the sphere from ever rendering as sclera/pupil
            bool isSclera = (center.z > 0.1f && Mathf.Abs(slantedDir.y) < currentHeight);

            // 3. Assign Triangles to the correct Submesh
            // Note: If it IS pupil, but the eyelid is covering it (!isSclera), it safely falls through to Skin!
            if (isPupil && isSclera) {
                AddQuad(pupilTris, i0, i1, i2, i3);
            } else if (isSclera) {
                AddQuad(scleraTris, i0, i1, i2, i3);
            } else { 
                AddQuad(skinTris, i0, i1, i2, i3);
            }
        }
    }

    mesh.vertices = verts.ToArray();
    mesh.uv = uvs.ToArray();
    
    mesh.subMeshCount = 3;
    mesh.SetTriangles(skinTris, 0);
    mesh.SetTriangles(scleraTris, 1);
    mesh.SetTriangles(pupilTris, 2);
    
    mesh.RecalculateNormals();
    mesh.RecalculateBounds();

    return mesh;
}

private void AddQuad(List<int> tris, int v0, int v1, int v2, int v3)
{
    tris.Add(v0); tris.Add(v1); tris.Add(v2);
    tris.Add(v2); tris.Add(v1); tris.Add(v3);
}

private void BuildParametricMouth(GameObject root, OrganDNA organ, uint creatureId, float boneRadius, float boneLength)
{
    // Width scales with the head's procedural radius, modified by MorphWidth
    float width = boneRadius * organ.MorphWidth * 0.9f; 
    
    // Length scales with the head's bone length, modified by MorphLength
    float length = boneLength * organ.MorphLength * 0.6f;
    
    // Depth scales with width to retain shape proportionally 
    float depth = width * 0.6f;

    // Procedural meshes for Snout/Jaw (Wedges rather than generic spheres)
    Mesh upperJawMesh = CreateProceduralJaw(width, length, depth, false);
    Mesh lowerJawMesh = CreateProceduralJaw(width * 0.9f, length * 0.95f, depth * 0.8f, true);

    // Top jaw
    GameObject topJaw = new GameObject("TopJaw");
    topJaw.transform.SetParent(root.transform);
    topJaw.transform.localPosition = Vector3.zero;
    topJaw.transform.localRotation = Quaternion.Euler(-10f, 0, 0); // Open mouth pitch
    MeshFilter topMf = topJaw.AddComponent<MeshFilter>();
    topMf.sharedMesh = upperJawMesh;
    MeshRenderer topMr = topJaw.AddComponent<MeshRenderer>();
    topMr.material = _skinMat;
    SetupIDAndLayer(topJaw, creatureId);

    // Bottom jaw
    GameObject botJaw = new GameObject("BotJaw");
    botJaw.transform.SetParent(root.transform);
    botJaw.transform.localPosition = Vector3.zero;
    botJaw.transform.localRotation = Quaternion.Euler(15f, 0, 0); // Open mouth pitch
    MeshFilter botMf = botJaw.AddComponent<MeshFilter>();
    botMf.sharedMesh = lowerJawMesh;
    MeshRenderer botMr = botJaw.AddComponent<MeshRenderer>();
    botMr.material = _skinMat;
    SetupIDAndLayer(botJaw, creatureId);

    if (organ.MorphSharpness > 0)
    {
        Mesh toothMesh = CreateProceduralTooth();
        
        // Scaled intelligently based on the size of the jaw itself to prevent overflowing. Reduced base size heavily to be more natural.
        float toothScale = Mathf.Min(width, length) * 0.08f * organ.MorphSharpness;
        
        // Base the tooth density dynamically off the jaw length / scaled tooth footprint
        int toothCount = Mathf.Clamp(Mathf.RoundToInt(length / (toothScale * 3.5f)), 2, 10);

        for (int i = 0; i < toothCount; i++)
        {
            float t = (float)i / (toothCount - 1); 
            float zPos = Mathf.Lerp(length * 0.15f, length - 0.05f, t);
            
            // Taper teeth placement based on snout shape
            float currentWUpper = Mathf.Lerp(width, width * 0.4f, t);
            float currentWLower = Mathf.Lerp(width * 0.9f, width * 0.36f, t);
            
            // Lower teeth
            SpawnTooth(botJaw.transform, toothMesh, new Vector3(-currentWLower * 0.85f, 0, zPos), toothScale, true, false, creatureId);
            SpawnTooth(botJaw.transform, toothMesh, new Vector3(currentWLower * 0.85f, 0, zPos), toothScale, false, false, creatureId);
            
            // Upper teeth
            SpawnTooth(topJaw.transform, toothMesh, new Vector3(-currentWUpper * 0.85f, 0, zPos), toothScale, true, true, creatureId);
            SpawnTooth(topJaw.transform, toothMesh, new Vector3(currentWUpper * 0.85f, 0, zPos), toothScale, false, true, creatureId);
        }
        
        // Fangs
        if (organ.MorphSharpness > 1.5f)
        {
            SpawnTooth(topJaw.transform, toothMesh, new Vector3(-width * 0.5f, 0, length * 0.75f), toothScale * 1.8f, true, true, creatureId);
            SpawnTooth(topJaw.transform, toothMesh, new Vector3(width * 0.5f, 0, length * 0.75f), toothScale * 1.8f, false, true, creatureId);
            
            SpawnTooth(botJaw.transform, toothMesh, new Vector3(-width * 0.45f, 0, length * 0.8f), toothScale * 1.4f, true, false, creatureId);
            SpawnTooth(botJaw.transform, toothMesh, new Vector3(width * 0.45f, 0, length * 0.8f), toothScale * 1.4f, false, false, creatureId);
        }
    }
}

private Mesh CreateProceduralJaw(float w, float l, float d, bool isLower)
{
    if (isLower) d = -d;

    Vector3 bl = new Vector3(-w, 0, 0);
    Vector3 br = new Vector3(w, 0, 0);
    Vector3 tl = new Vector3(-w * 0.4f, 0, l); // Tapared snout tip width
    Vector3 tr = new Vector3(w * 0.4f, 0, l);
    Vector3 p = new Vector3(0, d, l * 0.2f);   // Ridge start peak
    Vector3 t = new Vector3(0, d * 0.2f, l);   // Snout tip elevation

    Vector3[] vertices = new Vector3[]
    {
        bl, br, tl, // Bottom Side 1
        br, tr, tl, // Bottom Side 2
        bl, p, br,  // Back Wall
        bl, tl, p,  // Left Outer 1
        tl, t, p,   // Left Outer 2
        br, p, tr,  // Right Outer 1
        tr, p, t    // Right Outer 2
    };

    int[] triangles = new int[vertices.Length];
    for (int i = 0; i < vertices.Length; i++) triangles[i] = i;

    if (isLower)
    {
        for (int i = 0; i < triangles.Length; i += 3)
        {
            int temp = triangles[i];
            triangles[i] = triangles[i + 2];
            triangles[i + 2] = temp;
        }
    }

    Mesh mesh = new Mesh { name = isLower ? "LowerJaw" : "UpperJaw" };
    mesh.vertices = vertices;
    mesh.triangles = triangles;
    mesh.RecalculateNormals();
    mesh.RecalculateBounds();
    
    Vector2[] uvs = new Vector2[vertices.Length];
    for (int i = 0; i < vertices.Length; i++)
    {
        uvs[i] = new Vector2(vertices[i].x / w * 0.5f + 0.5f, vertices[i].z / l);
    }
    mesh.uv = uvs;
    mesh.RecalculateTangents();

    return mesh;
}

private void SpawnTooth(Transform parent, Mesh mesh, Vector3 localPos, float scale, bool isLeft, bool isUpper, uint creatureId)
{
    GameObject tooth = new GameObject("ProceduralTooth");
    tooth.transform.SetParent(parent);
    tooth.transform.localPosition = localPos;
    
    float xRot = isUpper ? 180f : 0f;
    float zRot = isLeft ? -15f : 15f;
    if (isUpper) zRot = -zRot;

    tooth.transform.localRotation = Quaternion.Euler(xRot, 0, zRot);
    tooth.transform.localScale = new Vector3(scale * 0.6f, scale, scale * 0.6f);
    
    MeshFilter mf = tooth.AddComponent<MeshFilter>();
    mf.sharedMesh = mesh;
    MeshRenderer mr = tooth.AddComponent<MeshRenderer>();
    mr.material = _toothMat;

    SetupIDAndLayer(tooth, creatureId);
}

private Mesh CreateProceduralTooth()
{
    Mesh mesh = new Mesh { name = "ProceduralTooth" };
    Vector3[] vertices = new Vector3[5];
    vertices[0] = new Vector3(0, 1, 0); // Tip
    vertices[1] = new Vector3(-0.5f, 0, -0.5f);
    vertices[2] = new Vector3(0.5f, 0, -0.5f);
    vertices[3] = new Vector3(0.5f, 0, 0.5f);
    vertices[4] = new Vector3(-0.5f, 0, 0.5f);

    int[] triangles = new int[] { 0, 2, 1, 0, 3, 2, 0, 4, 3, 0, 1, 4, 1, 2, 3, 1, 3, 4 };
    mesh.vertices = vertices;
    mesh.triangles = triangles;
    
    mesh.RecalculateNormals();
    mesh.RecalculateBounds();
    mesh.RecalculateTangents();
    
    return mesh;
}

private void BuildParametricEar(GameObject root, OrganDNA organ, uint creatureId, float boneRadius)
{
    float baseScale = boneRadius * 0.4f;
    GameObject ear = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
    Destroy(ear.GetComponent<Collider>());
    ear.transform.SetParent(root.transform);
    ear.transform.localPosition = new Vector3(0, 0, 0);
    ear.transform.localRotation = Quaternion.Euler(90, 0, 0); 
    ear.transform.localScale = new Vector3(organ.MorphWidth * baseScale, 0.01f, organ.MorphLength * baseScale);
    ear.GetComponent<Renderer>().material = _skinMat;
    
    SetupIDAndLayer(ear, creatureId);
}

}
