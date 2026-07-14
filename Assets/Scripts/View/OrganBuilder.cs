using UnityEngine;

public class OrganBuilder : MonoBehaviour
{
    private Material _scleraMat;
    private Material _pupilMat;
    private Material _mouthMat;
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

            if (organ.Type == OrganType.Mouth)
            {
                // Mount mouth deeper into the head bone (0.4f instead of 0.9f) 
                // so the base of the procedural jaws blends perfectly inside the flesh
                Vector3 mouthPos = attachBone.position + attachBone.forward * (boneLength * 0.4f);
                organObj.transform.position = mouthPos;
                
                // Keep upright while looking forward, respect attachment roll if needed
                Vector3 upDir = (Quaternion.AngleAxis(organ.SurfaceAngleAround, attachBone.forward) * attachBone.up).normalized;
                organObj.transform.rotation = Quaternion.LookRotation(attachBone.forward, upDir);
                
                BuildParametricMouth(organObj, organ, creatureId);
            }
            else
            {
                // Eyes, Ears - Mount along the bone
                float lengthOffset = organ.Type == OrganType.Eye ? 0.75f : 0.5f; // Push eyes closer to the front
                Vector3 boneCenter = attachBone.position + attachBone.forward * (boneLength * lengthOffset);
                
                Vector3 surfaceNormal = (Quaternion.AngleAxis(organ.SurfaceAngleAround, attachBone.forward) * attachBone.up).normalized;
                
                // Embed firmly into the skin (prevents floating in front/sideways by shrinking the estimated radius)
                float embedRadius = maxFleshRadius * 0.65f;
                Vector3 mountPos = boneCenter + surfaceNormal * (embedRadius - organ.SurfaceDepth);
                
                organObj.transform.position = mountPos;

                if (organ.Type == OrganType.Eye)
                {
                    organObj.transform.rotation = Quaternion.LookRotation(surfaceNormal, attachBone.forward);
                    BuildParametricEye(organObj, organ, creatureId);
                }
                else if (organ.Type == OrganType.Ear)
                {
                    organObj.transform.rotation = Quaternion.LookRotation(surfaceNormal, attachBone.forward);
                    BuildParametricEar(organObj, organ, creatureId);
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

        _mouthMat = new Material(toonShader);
        if (_mouthMat.HasProperty("_Col1")) _mouthMat.SetColor("_Col1", new Color(0.15f, 0.05f, 0.05f));
        if (_mouthMat.HasProperty("_USE_TEXTURE")) _mouthMat.SetFloat("_USE_TEXTURE", 0f);
        _mouthMat.DisableKeyword("_USE_TEXTURE");
        _mouthMat.DisableKeyword("USE_TEXTURE");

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

    // =========================================================================
    // OUTLINE ID SETUP
    // =========================================================================

    private void SetupIDAndLayer(GameObject obj, uint creatureId)
    {
        int layer = LayerMask.NameToLayer("ID");
        if (layer > -1) obj.layer = layer;

        IDMapObject idObj = obj.AddComponent<IDMapObject>();
        idObj.groupId = creatureId;

        MeshFilter mf = obj.GetComponent<MeshFilter>();
        if (mf != null && mf.sharedMesh != null)
        {
            // Accessing .mesh instantiates a copy, preventing us from modifying Unity's default primitives
            Mesh mesh = mf.mesh; 
            Color32 idColor32 = new Color32((byte)(creatureId & 0xFF), (byte)((creatureId >> 8) & 0xFF), (byte)((creatureId >> 16) & 0xFF), (byte)((creatureId >> 24) & 0xFF));
            Color32[] colors32 = new Color32[mesh.vertexCount];
            for (int i = 0; i < colors32.Length; i++) colors32[i] = idColor32;
            mesh.colors32 = colors32;
        }
    }

    // =========================================================================
    // PROCEDURAL GENERATION
    // =========================================================================

    private void BuildParametricEye(GameObject root, OrganDNA organ, uint creatureId)
    {
        float scaleMultiplier = 0.15f;
        GameObject eyeball = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        Destroy(eyeball.GetComponent<Collider>());
        eyeball.transform.SetParent(root.transform);
        eyeball.transform.localPosition = Vector3.zero;
        eyeball.transform.localRotation = Quaternion.identity;
        eyeball.transform.localScale = new Vector3(organ.MorphWidth * scaleMultiplier, organ.MorphWidth * scaleMultiplier, organ.MorphLength * scaleMultiplier);
        eyeball.GetComponent<Renderer>().material = _scleraMat;
        SetupIDAndLayer(eyeball, creatureId);

        GameObject pupil = GameObject.CreatePrimitive(PrimitiveType.Quad);
        Destroy(pupil.GetComponent<Collider>());
        pupil.transform.SetParent(root.transform);
        pupil.transform.localPosition = new Vector3(0, 0, (organ.MorphLength * scaleMultiplier * 0.5f) + 0.005f);
        pupil.transform.localRotation = Quaternion.identity;
        
        float pupilX = organ.MorphWidth * scaleMultiplier * 0.5f;
        float pupilY = organ.MorphWidth * scaleMultiplier * 0.5f;
        if (organ.MorphSharpness > 1f) pupilX *= 0.2f; 
        else if (organ.MorphSharpness < 0.5f) pupilY *= 0.3f; 
        
        pupil.transform.localScale = new Vector3(pupilX, pupilY, 1f);
        pupil.GetComponent<Renderer>().material = _pupilMat;
        SetupIDAndLayer(pupil, creatureId);
    }

    private void BuildParametricMouth(GameObject root, OrganDNA organ, uint creatureId)
    {
        float width = organ.MorphWidth * 0.3f;
        float length = organ.MorphLength * 0.4f;
        float depth = organ.MorphLength * 0.2f;

        // Dark inner cavity to hide throat
        GameObject cavity = GameObject.CreatePrimitive(PrimitiveType.Quad);
        Destroy(cavity.GetComponent<Collider>());
        cavity.transform.SetParent(root.transform);
        cavity.transform.localPosition = new Vector3(0, 0, length * 0.1f);
        cavity.transform.localRotation = Quaternion.identity;
        cavity.transform.localScale = new Vector3(width * 1.5f, depth * 1.5f, 1f);
        cavity.GetComponent<Renderer>().material = _mouthMat;
        SetupIDAndLayer(cavity, creatureId);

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
            
            // Reduced scaling multiplier and lowered the max cap to avoid overcrowded teeth
            int toothCount = Mathf.Clamp(Mathf.RoundToInt(organ.MorphLength * 3f), 2, 8);
            float toothScale = 0.05f * organ.MorphSharpness;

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

        // Ensure correct winding if this is the lower jaw (where thickness dips down Y-)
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
        
        // Simple planar UV mapping to match creature skin wrapping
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

    private void BuildParametricEar(GameObject root, OrganDNA organ, uint creatureId)
    {
        float scaleMultiplier = 0.15f;
        GameObject ear = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        Destroy(ear.GetComponent<Collider>());
        ear.transform.SetParent(root.transform);
        ear.transform.localPosition = new Vector3(0, 0, 0);
        ear.transform.localRotation = Quaternion.Euler(90, 0, 0); 
        ear.transform.localScale = new Vector3(organ.MorphWidth * scaleMultiplier, 0.01f, organ.MorphLength * scaleMultiplier);
        ear.GetComponent<Renderer>().material = _skinMat;
        
        SetupIDAndLayer(ear, creatureId);
    }
}
