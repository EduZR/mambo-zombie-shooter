using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Unity.AI.Navigation;
using TMPro;

public class AtmosphericMapBuilder : MonoBehaviour
{
    [Header("Atmosphere Settings (Night & Blue Fog)")]
    public Color nightSkyColor = new Color(0.045f, 0.085f, 0.16f);
    public Color blueFogColor = new Color(0.085f, 0.165f, 0.30f);
    public float fogDensity = 0.0155f;
    public Color moonlightColor = new Color(0.46f, 0.64f, 0.92f);
    public float moonlightIntensity = 0.72f;
    public Color lanternLightColor = new Color(1.0f, 0.66f, 0.28f);

    private struct ClearanceZone
    {
        public Vector2 posXZ;
        public float radius;
        public ClearanceZone(Vector2 posXZ, float radius)
        {
            this.posXZ = posXZ;
            this.radius = radius;
        }
    }

    private readonly List<ClearanceZone> clearanceZones = new List<ClearanceZone>();
    private readonly Dictionary<string, GameObject> modelCache = new Dictionary<string, GameObject>();
    private readonly Dictionary<string, Material> natureMatCache = new Dictionary<string, Material>();
    private readonly Dictionary<Color, Material> glowMatCache = new Dictionary<Color, Material>();
    private readonly Dictionary<Color, Material> floorPoolMatCache = new Dictionary<Color, Material>();
    private readonly List<Material> createdMaterials = new List<Material>();
    private static Texture2D s_softGlowDiscTex;
    private Material graveyardSharedMat;
    private Shader urpLitShader;
    private Transform envRoot;
    private float groundY = 0.14f;

    // Exact arena bounds from SampleScene (X: -25..25, Z: -35..15)
    private const float MinX = -24.6f;
    private const float MaxX = 24.8f;
    private const float MinZ = -34.8f;
    private const float MaxZ = 14.8f;

    // Subscribes to sceneLoaded so the environment is rebuilt on EVERY scene load,
    // including the Game Over reload done by PlayerHealth (SceneManager.LoadScene).
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void RegisterSceneHook()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        // Only build in gameplay scenes that contain WaveManager or PlayerHealth
        if (FindFirstObjectByType<WaveManager>() == null && FindFirstObjectByType<PlayerHealth>() == null)
        {
            return;
        }

        if (FindFirstObjectByType<AtmosphericMapBuilder>() != null)
        {
            return;
        }

        GameObject builderObj = new GameObject("AtmosphericMapBuilder");
        SceneManager.MoveGameObjectToScene(builderObj, scene);
        builderObj.AddComponent<AtmosphericMapBuilder>();
    }

    void Awake()
    {
        BuildAtmosphericEnvironment();
    }

    void OnDestroy()
    {
        for (int i = 0; i < createdMaterials.Count; i++)
        {
            if (createdMaterials[i] != null)
            {
                Destroy(createdMaterials[i]);
            }
        }
        createdMaterials.Clear();
    }

    public void BuildAtmosphericEnvironment()
    {
        if (envRoot != null) return;

        envRoot = new GameObject("NightAtmosphericEnvironment").transform;
        envRoot.SetParent(transform, false);

        urpLitShader = Shader.Find("Universal Render Pipeline/Lit");
        if (urpLitShader == null)
        {
            urpLitShader = Shader.Find("Standard");
        }

        SetupMaterials();
        ConfigureNightAtmosphere();
        PrepareExistingArenaAndCollectClearance();

        BuildCobblestonePaths();
        BuildPerimeterFencesAndForest();
        BuildStationDressings();
        BuildInteriorLandmarksAndProps();
        RebuildArenaNavMesh();
    }

    private void SetupMaterials()
    {
        Texture2D graveTex = Resources.Load<Texture2D>("Environment/Graveyard/Textures/colormap");
        graveyardSharedMat = CreateURPMaterial(Color.white, 0.10f);
        if (graveTex != null)
        {
            graveyardSharedMat.mainTexture = graveTex;
            if (graveyardSharedMat.HasProperty("_BaseMap"))
            {
                graveyardSharedMat.SetTexture("_BaseMap", graveTex);
            }
        }

        // Authentic Kenney Nature Kit palette slightly cooled/balanced for moonlit night
        RegisterNatureColor("leafsDark", new Color(0.13f, 0.42f, 0.44f));
        RegisterNatureColor("leafsGreen", new Color(0.15f, 0.52f, 0.46f));
        RegisterNatureColor("leafsFall", new Color(0.78f, 0.43f, 0.20f));
        RegisterNatureColor("grass", new Color(0.14f, 0.46f, 0.42f));
        RegisterNatureColor("wood", new Color(0.68f, 0.39f, 0.27f));
        RegisterNatureColor("woodDark", new Color(0.48f, 0.28f, 0.20f));
        RegisterNatureColor("woodBark", new Color(0.55f, 0.33f, 0.23f));
        RegisterNatureColor("woodBarkDark", new Color(0.42f, 0.25f, 0.20f));
        RegisterNatureColor("woodBirch", new Color(0.82f, 0.79f, 0.74f));
        RegisterNatureColor("woodInner", new Color(0.76f, 0.66f, 0.56f));
        RegisterNatureColor("stone", new Color(0.46f, 0.56f, 0.64f));
        RegisterNatureColor("stoneDark", new Color(0.34f, 0.42f, 0.49f));
        RegisterNatureColor("rock", new Color(0.38f, 0.45f, 0.52f));
        RegisterNatureColor("dirt", new Color(0.48f, 0.32f, 0.24f));
        RegisterNatureColor("dirtDark", new Color(0.36f, 0.24f, 0.18f));
        RegisterNatureColor("colorTan", new Color(0.78f, 0.55f, 0.36f));
        RegisterNatureColor("colorRed", new Color(0.72f, 0.24f, 0.26f));
        RegisterNatureColor("colorRedDark", new Color(0.56f, 0.17f, 0.20f));
        RegisterNatureColor("colorYellow", new Color(0.95f, 0.66f, 0.25f));
        RegisterNatureColor("colorWhite", new Color(0.82f, 0.85f, 0.90f));
        RegisterNatureColor("colorPurple", new Color(0.48f, 0.42f, 0.78f));
    }

    private void RegisterNatureColor(string key, Color color)
    {
        natureMatCache[key.ToLowerInvariant()] = CreateURPMaterial(color, 0.08f);
    }

    private Material CreateURPMaterial(Color baseColor, float smoothness)
    {
        Material mat = new Material(urpLitShader);
        mat.color = baseColor;
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", baseColor);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
        if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", smoothness);
        createdMaterials.Add(mat);
        return mat;
    }

    private void ConfigureNightAtmosphere()
    {
        // Blue night fog
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = blueFogColor;
        RenderSettings.fogDensity = fogDensity;

        // Moonlit trilight ambient so zombies and terrain remain clearly readable
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.16f, 0.26f, 0.44f);
        RenderSettings.ambientEquatorColor = new Color(0.11f, 0.18f, 0.31f);
        RenderSettings.ambientGroundColor = new Color(0.06f, 0.09f, 0.15f);

        Camera mainCam = Camera.main;
        if (mainCam != null)
        {
            mainCam.clearFlags = CameraClearFlags.SolidColor;
            mainCam.backgroundColor = nightSkyColor;
        }

        // Convert directional sun light into cool angled moonlight
        Light[] lights = FindObjectsByType<Light>(FindObjectsSortMode.None);
        foreach (Light l in lights)
        {
            if (l.type == LightType.Directional)
            {
                l.color = moonlightColor;
                l.intensity = moonlightIntensity;
                l.transform.rotation = Quaternion.Euler(48f, -32f, 0f);
                break;
            }
        }
    }

    private void PrepareExistingArenaAndCollectClearance()
    {
        // 1. Detect exact groundY from main floor Cube & replace its single giant 50x50 mesh
        //    with a 5x5 grid of 10x10m visual tiles so URP's 4-lights-per-object limit never
        //    causes lanterns or campfire lights to pop/cut off across the arena!
        NavMeshSurface surface = FindFirstObjectByType<NavMeshSurface>();
        if (surface != null)
        {
            Collider floorCol = surface.GetComponent<Collider>();
            if (floorCol != null)
            {
                groundY = floorCol.bounds.max.y;
            }

            Renderer floorRend = surface.GetComponent<Renderer>();
            if (floorRend != null)
            {
                floorRend.enabled = false;
            }
        }

        Material arenaFloorMat = CreateURPMaterial(new Color(0.11f, 0.17f, 0.22f), 0.06f);
        for (int gx = 0; gx < 5; gx++)
        {
            for (int gz = 0; gz < 5; gz++)
            {
                float tileX = -20f + gx * 10f;
                float tileZ = -30f + gz * 10f;
                GameObject tile = GameObject.CreatePrimitive(PrimitiveType.Quad);
                tile.name = $"ArenaFloorTile_{gx}_{gz}";
                tile.transform.SetParent(envRoot, false);
                tile.transform.position = new Vector3(tileX, groundY, tileZ);
                tile.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
                tile.transform.localScale = new Vector3(10.02f, 10.02f, 1f);
                RemoveColliderNow(tile);
                tile.GetComponent<Renderer>().sharedMaterial = arenaFloorMat;
            }
        }

        // Extended dark outer forest floor skirt so camera never sees empty void outside the fence
        GameObject outerFloor = GameObject.CreatePrimitive(PrimitiveType.Quad);
        outerFloor.name = "OuterForestGround";
        outerFloor.transform.SetParent(envRoot, false);
        outerFloor.transform.position = new Vector3(0f, groundY - 0.03f, -10f);
        outerFloor.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
        outerFloor.transform.localScale = new Vector3(150f, 150f, 1f);
        RemoveColliderNow(outerFloor);
        outerFloor.GetComponent<Renderer>().sharedMaterial = CreateURPMaterial(new Color(0.07f, 0.11f, 0.16f), 0.04f);

        // Subtle grassy/mossy low-poly patches inside the arena for visual ground breakup
        Material mossPatchMat = CreateURPMaterial(new Color(0.10f, 0.21f, 0.23f), 0.05f);
        Vector3[] patchCenters =
        {
            new Vector3(-13f, groundY + 0.005f, 4f),
            new Vector3(14f, groundY + 0.005f, 5f),
            new Vector3(-15f, groundY + 0.005f, -20f),
            new Vector3(13f, groundY + 0.005f, -23f),
            new Vector3(0f, groundY + 0.005f, -26f)
        };
        for (int i = 0; i < patchCenters.Length; i++)
        {
            GameObject patch = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            patch.name = $"MossGroundPatch_{i}";
            patch.transform.SetParent(envRoot, false);
            patch.transform.position = patchCenters[i];
            patch.transform.localScale = new Vector3(9f + (i % 3) * 2.5f, 0.01f, 7.5f + (i % 2) * 3f);
            RemoveColliderNow(patch);
            patch.GetComponent<Renderer>().sharedMaterial = mossPatchMat;
        }

        // 2. Register clearance around Player & Companion
        PlayerHealth player = FindFirstObjectByType<PlayerHealth>();
        if (player != null)
        {
            AddClearance(player.transform.position, 4.2f);
        }
        else
        {
            AddClearance(new Vector3(0f, groundY, -2f), 4.2f);
        }

        CompanionAI companion = FindFirstObjectByType<CompanionAI>();
        if (companion != null)
        {
            AddClearance(companion.transform.position, 3.2f);
        }

        // 3. Register clearance around Vending Machines, MysteryBox, WallBuys, AttachmentStations
        foreach (VendingMachine vm in FindObjectsByType<VendingMachine>(FindObjectsSortMode.None))
        {
            AddClearance(vm.transform.position, 3.4f);
        }

        foreach (MysteryBox mb in FindObjectsByType<MysteryBox>(FindObjectsSortMode.None))
        {
            AddClearance(mb.transform.position, 4.0f);
        }

        foreach (WeaponWallBuy wb in FindObjectsByType<WeaponWallBuy>(FindObjectsSortMode.None))
        {
            AddClearance(wb.transform.position, 3.6f);
        }

        foreach (WeaponAttachmentStation st in FindObjectsByType<WeaponAttachmentStation>(FindObjectsSortMode.None))
        {
            AddClearance(st.transform.position, 3.6f);
        }

        // 4. Hide giant white boundary walls' MeshRenderers (keep their BoxColliders!)
        //    and replace plain non-interactive white obstacle cubes ("Cube (1)".."Cube (9)")
        GameObject[] allObjects = FindObjectsByType<GameObject>(FindObjectsSortMode.None);
        foreach (GameObject go in allObjects)
        {
            if (go.transform.parent != null) continue;

            if (go.name.StartsWith("Pared"))
            {
                Renderer r = go.GetComponent<Renderer>();
                if (r != null) r.enabled = false;
                continue;
            }

            if (go.name.StartsWith("Cube ("))
            {
                bool hasStation = go.GetComponentInChildren<WeaponWallBuy>(true) != null
                               || go.GetComponentInChildren<WeaponAttachmentStation>(true) != null
                               || go.GetComponentInChildren<MysteryBox>(true) != null
                               || go.GetComponentInChildren<VendingMachine>(true) != null
                               || go.GetComponent<NavMeshSurface>() != null;

                if (!hasStation)
                {
                    // Disable plain white placeholder cube so real 3D landmarks take over cleanly
                    go.SetActive(false);
                }
            }
        }
    }

    private void BuildCobblestonePaths()
    {
        // Central stone path from north upgrade bench (Z=2) through player spawn (Z=-2),
        // vending plaza (Z=-6.4), mystery box (Z=-12), down toward south courtyard (Z=-24)
        for (float z = -23f; z <= 3f; z += 2.2f)
        {
            SpawnGraveyardProp("road", new Vector3(0.3f, groundY, z), (z * 37f) % 360f, 0.14f, false, 2.4f);
        }

        // East branch path toward WeaponWallBuy at (7.33, 0.49)
        for (float x = 2.4f; x <= 6.2f; x += 2.0f)
        {
            SpawnGraveyardProp("road", new Vector3(x, groundY, 0.4f), 90f, 0.14f, false, 2.1f);
        }

        // West & East cross-paths for visual navigation cues
        for (float x = -12f; x <= 12f; x += 2.3f)
        {
            if (Mathf.Abs(x) < 1.8f) continue;
            SpawnNatureProp("path_stone", new Vector3(x, groundY, -10.0f), (x * 23f) % 360f, 0.08f, false, 2.0f);
        }
    }

    private void BuildStationDressings()
    {
        // 1. Vending Machine Plaza: replace colored placeholder cubes with 3D Retro Perk-a-Cola Machines
        SpawnStreetLamp(new Vector3(-3.8f, groundY, -6.4f), 90f, 3.4f, 10f, 1.9f);
        SpawnStreetLamp(new Vector3(5.2f, groundY, -6.4f), -90f, 3.4f, 10f, 1.9f);

        foreach (VendingMachine vm in FindObjectsByType<VendingMachine>(FindObjectsSortMode.None))
        {
            BuildRetroVendingMachine3D(vm);
        }

        // 2. MysteryBox Shrine: replace flat cube with reinforced glowing wooden mystery chest + braziers
        foreach (MysteryBox mb in FindObjectsByType<MysteryBox>(FindObjectsSortMode.None))
        {
            Vector3 p = mb.transform.position;
            SpawnFireBrazier(new Vector3(p.x - 1.85f, groundY, p.z), 0.55f, false);
            SpawnFireBrazier(new Vector3(p.x + 1.85f, groundY, p.z), 0.55f, false);
            BuildMysteryBoxChest3D(mb);
        }

        // 3. WeaponWallBuy stations: replace white placeholder cube mesh with stone wall + lantern
        foreach (WeaponWallBuy wb in FindObjectsByType<WeaponWallBuy>(FindObjectsSortMode.None))
        {
            Transform rootCube = wb.transform.parent != null ? wb.transform.parent : wb.transform;
            Renderer cubeRend = rootCube.GetComponent<Renderer>();
            if (cubeRend != null && rootCube.name.StartsWith("Cube"))
            {
                cubeRend.enabled = false;
                Vector3 basePos = new Vector3(rootCube.position.x, groundY, rootCube.position.z);
                SpawnGraveyardProp("stone-wall", basePos, 0f, 2.5f, false, 3.0f);
                SpawnStreetLamp(basePos + new Vector3(2.0f, 0f, -0.6f), 180f, 3.2f, 9f, 1.8f);
            }
        }

        // 4. WeaponAttachmentStation: replace small white cube visual with wooden workbench altar + lantern
        foreach (WeaponAttachmentStation st in FindObjectsByType<WeaponAttachmentStation>(FindObjectsSortMode.None))
        {
            Renderer cubeRend = st.GetComponent<Renderer>();
            if (cubeRend != null && st.name.StartsWith("Cube"))
            {
                cubeRend.enabled = false;
                Vector3 basePos = new Vector3(st.transform.position.x, groundY, st.transform.position.z);
                SpawnGraveyardProp("altar-wood", basePos, 0f, 1.15f, false, 1.9f);
                SpawnFireBrazier(basePos + new Vector3(1.4f, 0f, 0f), 0.5f);
            }
        }
    }

    private void BuildRetroVendingMachine3D(VendingMachine vm)
    {
        if (vm == null) return;

        // Hide placeholder cube renderer while keeping VendingMachine colliders & triggers intact
        Renderer placeholderRend = vm.GetComponent<Renderer>();
        if (placeholderRend != null) placeholderRend.enabled = false;

        // Determine perk theme color & short retro marquee title
        Color perkColor = new Color(0.20f, 0.92f, 0.42f);
        string marqueeTitle = "GENEX";
        if (vm.isBluePerk)
        {
            perkColor = new Color(0.18f, 0.72f, 1.0f);
            marqueeTitle = "VOLTADE";
        }
        else if (vm.isYellowPerk)
        {
            perkColor = new Color(1.0f, 0.80f, 0.20f);
            marqueeTitle = "FENIX";
        }
        else if (vm.isRedPerk)
        {
            perkColor = new Color(1.0f, 0.24f, 0.22f);
            marqueeTitle = "INFERNO";
        }
        else if (vm.isPurplePerk)
        {
            perkColor = new Color(0.74f, 0.30f, 1.0f);
            marqueeTitle = "VENOM";
        }

        GameObject root = new GameObject($"RetroMachine_{marqueeTitle}");
        root.transform.SetParent(envRoot, false);
        root.transform.position = new Vector3(vm.transform.position.x, groundY, vm.transform.position.z);
        // Face -Z (toward the isometric camera and approaching player)
        root.transform.rotation = Quaternion.identity;

        Material darkMetalMat = CreateURPMaterial(new Color(0.10f, 0.12f, 0.16f), 0.45f);
        Material chromeMat = CreateURPMaterial(new Color(0.72f, 0.77f, 0.84f), 0.75f);
        Material bodyMat = CreateURPMaterial(Color.Lerp(perkColor, new Color(0.06f, 0.08f, 0.12f), 0.58f), 0.38f);
        Material accentMat = CreateURPMaterial(Color.Lerp(perkColor, Color.white, 0.12f), 0.45f);
        Material glassBackMat = CreateUnlitGlowMaterial(Color.Lerp(perkColor, Color.black, 0.55f));
        Material neonGlowMat = CreateUnlitGlowMaterial(Color.Lerp(perkColor, Color.white, 0.28f));

        // 1. Heavy metallic base plinth
        CreatePart(PrimitiveType.Cube, root.transform, "Pedestal", new Vector3(0f, 0.08f, 0f), new Vector3(1.04f, 0.16f, 0.70f), darkMetalMat);

        // 2. Main retro enamel cabinet body
        CreatePart(PrimitiveType.Cube, root.transform, "CabinetBody", new Vector3(0f, 1.18f, 0.02f), new Vector3(0.96f, 2.06f, 0.60f), bodyMat);

        // 3. Rounded 1950s retro top crown + colored trim cap
        GameObject crown = CreatePart(PrimitiveType.Cylinder, root.transform, "RetroCrown", new Vector3(0f, 2.21f, 0.02f), new Vector3(0.58f, 0.47f, 0.58f), accentMat);
        crown.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);

        // 4. Chrome vertical side trim rails (front-left and front-right)
        CreatePart(PrimitiveType.Cube, root.transform, "TrimLeft", new Vector3(-0.46f, 1.18f, -0.27f), new Vector3(0.05f, 2.02f, 0.06f), chromeMat);
        CreatePart(PrimitiveType.Cube, root.transform, "TrimRight", new Vector3(0.46f, 1.18f, -0.27f), new Vector3(0.05f, 2.02f, 0.06f), chromeMat);

        // 5. Glowing top marquee sign facing -Z
        CreatePart(PrimitiveType.Cube, root.transform, "MarqueeFrame", new Vector3(0f, 1.98f, -0.29f), new Vector3(0.82f, 0.30f, 0.05f), darkMetalMat);
        CreatePart(PrimitiveType.Cube, root.transform, "MarqueeGlow", new Vector3(0f, 1.98f, -0.315f), new Vector3(0.76f, 0.23f, 0.02f), neonGlowMat);
        CreateWorldLabel3D(root.transform, marqueeTitle, new Vector3(0f, 1.98f, -0.335f), 1.35f, new Color(0.05f, 0.07f, 0.11f), new Vector2(0.72f, 0.20f));

        // 6. Illuminated glass display window (left-center of front face) + glowing Perk bottles inside
        CreatePart(PrimitiveType.Cube, root.transform, "WindowFrame", new Vector3(-0.12f, 1.24f, -0.285f), new Vector3(0.54f, 0.92f, 0.04f), darkMetalMat);
        CreatePart(PrimitiveType.Cube, root.transform, "WindowGlowBack", new Vector3(-0.12f, 1.24f, -0.298f), new Vector3(0.47f, 0.84f, 0.02f), glassBackMat);

        // Two shelves with 3 glowing soda bottles each
        float[] shelfY = { 0.96f, 1.38f };
        for (int s = 0; s < shelfY.Length; s++)
        {
            CreatePart(PrimitiveType.Cube, root.transform, $"Shelf_{s}", new Vector3(-0.12f, shelfY[s], -0.31f), new Vector3(0.45f, 0.025f, 0.05f), chromeMat);
            for (int b = 0; b < 3; b++)
            {
                float bx = -0.26f + b * 0.14f;
                CreatePart(PrimitiveType.Cylinder, root.transform, $"Bottle_{s}_{b}", new Vector3(bx, shelfY[s] + 0.11f, -0.315f), new Vector3(0.065f, 0.095f, 0.065f), neonGlowMat);
                CreatePart(PrimitiveType.Cylinder, root.transform, $"BottleNeck_{s}_{b}", new Vector3(bx, shelfY[s] + 0.22f, -0.315f), new Vector3(0.028f, 0.035f, 0.028f), chromeMat);
            }
        }

        // 7. Right-side coin panel + glowing selection buttons
        CreatePart(PrimitiveType.Cube, root.transform, "CoinPanel", new Vector3(0.28f, 1.24f, -0.29f), new Vector3(0.18f, 0.90f, 0.04f), darkMetalMat);
        CreatePart(PrimitiveType.Cube, root.transform, "CoinSlot", new Vector3(0.28f, 1.52f, -0.315f), new Vector3(0.08f, 0.11f, 0.02f), chromeMat);
        for (int btn = 0; btn < 3; btn++)
        {
            CreatePart(PrimitiveType.Cube, root.transform, $"SelectBtn_{btn}", new Vector3(0.28f, 1.30f - btn * 0.13f, -0.315f), new Vector3(0.10f, 0.065f, 0.025f), neonGlowMat);
        }

        // 8. Bottom bottle dispensing chute
        CreatePart(PrimitiveType.Cube, root.transform, "DispenserChute", new Vector3(-0.04f, 0.44f, -0.29f), new Vector3(0.68f, 0.28f, 0.05f), darkMetalMat);
        CreatePart(PrimitiveType.Cube, root.transform, "DispenserFlap", new Vector3(-0.04f, 0.44f, -0.315f), new Vector3(0.60f, 0.20f, 0.02f), chromeMat);

        // 9. Crisp colored neon floor pool in front of each machine (zero URP light-limit cost!)
        CreateGroundGlowDisc(root.transform.position + new Vector3(0f, 0.012f, -0.78f), 2.15f, perkColor, 0.42f);
    }

    private void BuildMysteryBoxChest3D(MysteryBox mb)
    {
        if (mb == null) return;

        Renderer placeholderRend = mb.GetComponent<Renderer>();
        if (placeholderRend != null) placeholderRend.enabled = false;

        // Ensure floating weapon preview sits clearly above the chest lid
        if (mb.weaponSpawnPoint != null && mb.weaponSpawnPoint.position.y < groundY + 1.15f)
        {
            mb.weaponSpawnPoint.position = new Vector3(mb.transform.position.x, groundY + 1.22f, mb.transform.position.z);
        }

        GameObject root = new GameObject("MysteryBoxChest3D");
        root.transform.SetParent(envRoot, false);
        root.transform.position = new Vector3(mb.transform.position.x, groundY, mb.transform.position.z);
        root.transform.rotation = Quaternion.identity;

        Material woodCrateMat = CreateURPMaterial(new Color(0.32f, 0.20f, 0.12f), 0.14f);
        Material woodTrimMat = CreateURPMaterial(new Color(0.22f, 0.13f, 0.08f), 0.12f);
        Material ironBandMat = CreateURPMaterial(new Color(0.14f, 0.16f, 0.20f), 0.55f);
        Color magicGold = new Color(1.0f, 0.82f, 0.28f);
        Material magicGlowMat = CreateUnlitGlowMaterial(magicGold);

        // 1. Chest base body + side wood planks
        CreatePart(PrimitiveType.Cube, root.transform, "CrateBody", new Vector3(0f, 0.30f, 0f), new Vector3(1.56f, 0.56f, 0.84f), woodCrateMat);
        CreatePart(PrimitiveType.Cube, root.transform, "CrateRim", new Vector3(0f, 0.58f, 0f), new Vector3(1.62f, 0.07f, 0.90f), woodTrimMat);

        // 2. Three heavy iron reinforcement bands
        float[] bandX = { -0.64f, 0f, 0.64f };
        for (int i = 0; i < bandX.Length; i++)
        {
            CreatePart(PrimitiveType.Cube, root.transform, $"IronBand_{i}", new Vector3(bandX[i], 0.31f, 0f), new Vector3(0.09f, 0.60f, 0.88f), ironBandMat);
        }

        // 3. Slightly open/tilted top lid revealing glowing golden rift inside
        GameObject lid = CreatePart(PrimitiveType.Cube, root.transform, "OpenLid", new Vector3(0f, 0.74f, 0.24f), new Vector3(1.58f, 0.10f, 0.84f), woodTrimMat);
        lid.transform.localRotation = Quaternion.Euler(-26f, 0f, 0f);

        // 4. Glowing golden magic rift inside the chest + front "?" emblems
        CreatePart(PrimitiveType.Cube, root.transform, "MagicRiftGlow", new Vector3(0f, 0.60f, -0.02f), new Vector3(1.38f, 0.05f, 0.62f), magicGlowMat);
        CreatePart(PrimitiveType.Cube, root.transform, "FrontLockPlate", new Vector3(0f, 0.38f, -0.435f), new Vector3(0.22f, 0.22f, 0.04f), ironBandMat);
        CreateWorldLabel3D(root.transform, "?   ?", new Vector3(0f, 0.34f, -0.455f), 2.5f, magicGold, new Vector2(1.30f, 0.40f));
        CreateGroundGlowDisc(root.transform.position + new Vector3(0f, 0.012f, -0.25f), 3.2f, magicGold, 0.34f);

        CreateWarmPointLight(root.transform.position + new Vector3(0f, 0.95f, -0.1f), magicGold, 6.5f, 1.8f, true);
    }

    private Material CreateUnlitGlowMaterial(Color glowColor)
    {
        if (glowMatCache.TryGetValue(glowColor, out Material cached))
        {
            return cached;
        }

        Shader unlit = Shader.Find("Universal Render Pipeline/Unlit");
        Material mat;
        if (unlit != null)
        {
            mat = new Material(unlit);
            createdMaterials.Add(mat);
        }
        else
        {
            mat = CreateURPMaterial(glowColor, 0.9f);
        }
        mat.color = glowColor;
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", glowColor);
        glowMatCache[glowColor] = mat;
        return mat;
    }

    private GameObject CreatePart(PrimitiveType type, Transform parent, string partName, Vector3 localPos, Vector3 localScale, Material mat)
    {
        GameObject part = GameObject.CreatePrimitive(type);
        part.name = partName;
        part.transform.SetParent(parent, false);
        part.transform.localPosition = localPos;
        part.transform.localScale = localScale;
        RemoveColliderNow(part);

        Renderer r = part.GetComponent<Renderer>();
        if (r != null)
        {
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
        }
        return part;
    }

    private void CreateWorldLabel3D(Transform parent, string text, Vector3 localPos, float maxFontSize, Color color, Vector2 boxSize)
    {
        GameObject txtObj = new GameObject($"Label_{text}");
        txtObj.transform.SetParent(parent, false);
        txtObj.transform.localPosition = localPos;
        // Face -Z toward camera so text reads left-to-right from the isometric view
        txtObj.transform.localRotation = Quaternion.identity;

        TextMeshPro tmp = txtObj.AddComponent<TextMeshPro>();
        tmp.text = text;
        tmp.enableAutoSizing = true;
        tmp.fontSizeMin = 0.65f;
        tmp.fontSizeMax = maxFontSize;
        tmp.fontStyle = FontStyles.Bold;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.color = color;
        tmp.rectTransform.sizeDelta = boxSize;
    }

    private void CreateGroundGlowDisc(Vector3 worldPos, float diameter, Color color, float alpha)
    {
        GameObject disc = GameObject.CreatePrimitive(PrimitiveType.Quad);
        disc.name = "NeonFloorGlow";
        disc.transform.SetParent(envRoot, false);
        disc.transform.position = worldPos;
        disc.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
        disc.transform.localScale = new Vector3(diameter, diameter, 1f);
        RemoveColliderNow(disc);

        Color key = new Color(color.r, color.g, color.b, alpha);
        if (!floorPoolMatCache.TryGetValue(key, out Material mat))
        {
            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit");
            mat = new Material(unlit != null ? unlit : urpLitShader);
            createdMaterials.Add(mat);

            Texture2D tex = GetOrCreateSoftGlowDiscTexture();
            mat.mainTexture = tex;
            Color tinted = new Color(color.r, color.g, color.b, alpha);
            mat.color = tinted;
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", tinted);

            // Configure transparent alpha blending in URP Unlit
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 0f);
            if (mat.HasProperty("_SrcBlend")) mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            if (mat.HasProperty("_DstBlend")) mat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            if (mat.HasProperty("_ZWrite")) mat.SetInt("_ZWrite", 0);
            mat.renderQueue = (int)RenderQueue.Transparent;
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");

            floorPoolMatCache[key] = mat;
        }

        Renderer r = disc.GetComponent<Renderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = ShadowCastingMode.Off;
    }

    private static Texture2D GetOrCreateSoftGlowDiscTexture()
    {
        if (s_softGlowDiscTex != null) return s_softGlowDiscTex;

        const int size = 64;
        s_softGlowDiscTex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        s_softGlowDiscTex.wrapMode = TextureWrapMode.Clamp;
        s_softGlowDiscTex.filterMode = FilterMode.Bilinear;

        float center = (size - 1) * 0.5f;
        float maxR = size * 0.5f;
        Color[] pixels = new Color[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = x - center;
                float dy = y - center;
                float d = Mathf.Clamp01(Mathf.Sqrt(dx * dx + dy * dy) / maxR);
                float falloff = (1f - d) * (1f - d);
                pixels[y * size + x] = new Color(1f, 1f, 1f, falloff);
            }
        }
        s_softGlowDiscTex.SetPixels(pixels);
        s_softGlowDiscTex.Apply();
        return s_softGlowDiscTex;
    }

    private void BuildPerimeterFencesAndForest()
    {
        // Iron fence + stone columns along North, East, West, and low broken fence/rocks along South
        // (Keeping South perimeter low so the isometric camera never gets occluded!)
        int idx = 0;
        for (float x = -23.5f; x <= 23.5f; x += 2.5f)
        {
            string northModel = (idx % 4 == 0) ? "iron-fence-border-column" : ((idx % 5 == 0) ? "iron-fence-damaged" : "iron-fence");
            SpawnGraveyardProp(northModel, new Vector3(x, groundY, MaxZ), 0f, 2.2f, false);

            string southModel = (idx % 4 == 0) ? "iron-fence-border-column" : "iron-fence-damaged";
            SpawnGraveyardProp(southModel, new Vector3(x, groundY, MinZ), 180f, 1.5f, false);
            idx++;
        }

        idx = 0;
        for (float z = -33.5f; z <= 13.5f; z += 2.5f)
        {
            string westModel = (idx % 4 == 0) ? "iron-fence-border-column" : ((idx % 6 == 0) ? "iron-fence-damaged" : "iron-fence");
            SpawnGraveyardProp(westModel, new Vector3(MinX, groundY, z), 90f, 2.2f, false);

            string eastModel = (idx % 4 == 0) ? "iron-fence-border-column" : ((idx % 5 == 0) ? "iron-fence-damaged" : "iron-fence");
            SpawnGraveyardProp(eastModel, new Vector3(MaxX, groundY, z), -90f, 2.2f, false);
            idx++;
        }

        // Dense atmospheric pine forest & cliff backdrop OUTSIDE North, West, and East fences
        System.Random rng = new System.Random(4207);
        string[] natureTrees = { "tree_pineTallA_detailed", "tree_pineTallB_detailed", "tree_pineDefaultA", "tree_pineRoundA" };

        // North forest backdrop (Z: 16.5 to 30)
        for (float x = -34f; x <= 34f; x += 3.6f)
        {
            for (int row = 0; row < 3; row++)
            {
                float jitterX = ((float)rng.NextDouble() - 0.5f) * 2.2f;
                float z = 16.8f + row * 4.4f + ((float)rng.NextDouble() - 0.5f) * 1.8f;
                float h = 5.4f + (float)rng.NextDouble() * 3.0f;
                string treeName = natureTrees[rng.Next(natureTrees.Length)];
                SpawnNatureProp(treeName, new Vector3(x + jitterX, groundY, z), (float)rng.NextDouble() * 360f, h, false);
            }
        }

        // West & East forest backdrops (X: -36..-26.5 and +26.5..+36)
        for (float z = -34f; z <= 20f; z += 3.8f)
        {
            for (int row = 0; row < 2; row++)
            {
                float westX = -26.8f - row * 4.5f + ((float)rng.NextDouble() - 0.5f) * 1.6f;
                float eastX = 27.0f + row * 4.5f + ((float)rng.NextDouble() - 0.5f) * 1.6f;
                float hW = 5.0f + (float)rng.NextDouble() * 2.8f;
                float hE = 5.0f + (float)rng.NextDouble() * 2.8f;

                SpawnNatureProp(natureTrees[rng.Next(natureTrees.Length)], new Vector3(westX, groundY, z), (float)rng.NextDouble() * 360f, hW, false);
                SpawnNatureProp(natureTrees[rng.Next(natureTrees.Length)], new Vector3(eastX, groundY, z), (float)rng.NextDouble() * 360f, hE, false);
            }
        }

        // Cliff & rock formations framing the corners outside the fence
        Vector3[] outerCliffs =
        {
            new Vector3(-27.5f, groundY, 17.5f),
            new Vector3(27.5f, groundY, 17.5f),
            new Vector3(-28.0f, groundY, -10f),
            new Vector3(28.0f, groundY, -10f),
            new Vector3(0f, groundY, 19.5f)
        };
        for (int i = 0; i < outerCliffs.Length; i++)
        {
            SpawnNatureProp("cliff_large_rock", outerCliffs[i], i * 72f, 4.8f, false);
        }
    }

    private void BuildInteriorLandmarksAndProps()
    {
        // 1. Northwest Landmark: Gothic Mausoleum / Crypt Ruin (well clear of center & camera sightlines)
        SpawnLandmarkClusterCrypt(new Vector3(-15.5f, groundY, 7.5f), 25f);

        // 2. Northeast Landmark: Abandoned Survivor Camp with flickering campfire & open tent
        SpawnSurvivorCamp(new Vector3(15.5f, groundY, 7.0f));

        // 3. West-Central Graveyard Grove (low gravestones, stone wall cover, streetlamp)
        TrySpawnObstacleGraveyard("stone-wall-damaged", new Vector3(-12.5f, groundY, -7.5f), 15f, 2.0f, 2.6f);
        TrySpawnObstacleGraveyard("gravestone-cross", new Vector3(-15.0f, groundY, -5.5f), -10f, 1.5f);
        TrySpawnObstacleGraveyard("gravestone-decorative", new Vector3(-16.8f, groundY, -8.2f), 8f, 1.5f);
        TrySpawnObstacleGraveyard("coffin-old", new Vector3(-14.2f, groundY, -10.2f), 42f, 0.75f, 1.8f);
        SpawnStreetLamp(new Vector3(-10.5f, groundY, -9.8f), 45f, 3.3f, 11f, 1.75f);

        // 4. East-Central Ruined Pillars & Hay Bales Cover
        TrySpawnObstacleGraveyard("crypt", new Vector3(15.2f, groundY, -8.0f), -25f, 2.7f);
        TrySpawnObstacleGraveyard("hay-bale-bundled", new Vector3(12.2f, groundY, -5.5f), 30f, 1.35f);
        TrySpawnObstacleGraveyard("bench-damaged", new Vector3(9.5f, groundY, -10.5f), -70f, 0.95f, 1.7f);
        SpawnStreetLamp(new Vector3(10.8f, groundY, -9.8f), -45f, 3.3f, 11f, 1.75f);

        // 5. Southwest & Southeast Low-Profile Ruins (kept <= 2.6m tall so South camera view stays wide open!)
        TrySpawnObstacleGraveyard("crypt-small", new Vector3(-14.5f, groundY, -22.5f), 35f, 2.4f);
        TrySpawnObstacleGraveyard("rocks-tall", new Vector3(-18.2f, groundY, -25.0f), 110f, 1.9f);
        TrySpawnObstacleGraveyard("gravestone-wide", new Vector3(-11.5f, groundY, -20.5f), 5f, 1.4f);
        SpawnStreetLamp(new Vector3(-8.5f, groundY, -21.5f), 20f, 3.2f, 11f, 1.7f);

        TrySpawnObstacleGraveyard("stone-wall", new Vector3(13.5f, groundY, -22.0f), -30f, 2.0f, 2.8f);
        TrySpawnObstacleNature("log_stackLarge", new Vector3(16.8f, groundY, -19.5f), 55f, 1.4f);
        TrySpawnObstacleNature("rock_tallA", new Vector3(18.0f, groundY, -25.5f), 140f, 2.1f);
        SpawnStreetLamp(new Vector3(8.5f, groundY, -21.5f), -20f, 3.2f, 11f, 1.7f);

        // 6. South Plaza Lanterns & Low Cover (around Z = -28)
        SpawnStreetLamp(new Vector3(-0.5f, groundY, -25.5f), 0f, 3.3f, 11.5f, 1.8f);
        TrySpawnObstacleGraveyard("pillar-obelisk", new Vector3(-4.2f, groundY, -27.5f), 0f, 2.5f);
        TrySpawnObstacleGraveyard("gravestone-broken", new Vector3(4.5f, groundY, -27.5f), -15f, 1.3f);

        // 7. Accent Gnarled Pines strictly near the West/East/North interior edges (never blocking center)
        Vector3[] edgePines =
        {
            new Vector3(-21.2f, groundY, 10.8f),
            new Vector3(-21.5f, groundY, -1.5f),
            new Vector3(-21.5f, groundY, -15.5f),
            new Vector3(21.5f, groundY, 11.0f),
            new Vector3(21.5f, groundY, -2.0f),
            new Vector3(21.5f, groundY, -15.0f),
            new Vector3(-6.5f, groundY, 11.8f),
            new Vector3(7.5f, groundY, 11.8f)
        };
        for (int i = 0; i < edgePines.Length; i++)
        {
            string model = (i % 2 == 0) ? "pine-crooked" : "pine";
            TrySpawnObstacleGraveyard(model, edgePines[i], i * 53f, 4.8f + (i % 3) * 0.6f);
        }
    }

    private void SpawnLandmarkClusterCrypt(Vector3 center, float yaw)
    {
        if (!IsClear(center, 3.2f)) return;

        GameObject cryptBase = SpawnGraveyardProp("crypt-large", center, yaw, 2.9f, true);
        if (cryptBase != null)
        {
            AddClearance(center, 4.2f);
        }

        SpawnGraveyardProp("iron-fence-damaged", center + new Vector3(3.4f, 0f, -1.2f), yaw + 90f, 1.8f, true);
        SpawnGraveyardProp("gravestone-cross", center + new Vector3(-3.2f, 0f, -2.0f), yaw - 15f, 1.5f, true);
        SpawnFireBrazier(center + new Vector3(2.4f, 0f, -2.8f), 0.55f);
    }

    private void SpawnSurvivorCamp(Vector3 center)
    {
        if (!IsClear(center, 3.2f)) return;

        SpawnNatureProp("tent_detailedOpen", center + new Vector3(1.6f, 0f, 1.8f), -145f, 2.2f, true);
        SpawnNatureProp("log_stackLarge", center + new Vector3(-2.4f, 0f, 1.2f), 35f, 1.25f, true);
        SpawnGraveyardProp("bench", center + new Vector3(-1.8f, 0f, -1.6f), 40f, 0.9f, true, 1.7f);

        // Glowing central campfire
        SpawnNatureProp("campfire_stones", center, 0f, 0.28f, true, 1.6f);
        SpawnNatureProp("campfire_logs", center + new Vector3(0f, 0.06f, 0f), 25f, 0.42f, false, 1.3f);
        CreateWarmPointLight(center + new Vector3(0f, 0.85f, 0f), new Color(1f, 0.52f, 0.16f), 11.5f, 2.1f, true);
        CreateEmissiveFlameOrb(center + new Vector3(0f, 0.35f, 0f), 0.28f, new Color(1f, 0.58f, 0.12f));

        AddClearance(center, 4.0f);
    }

    private void SpawnStreetLamp(Vector3 pos, float yaw, float height, float lightRange, float lightIntensity)
    {
        GameObject lamp = SpawnGraveyardProp("lightpost-single", pos, yaw, height, true);
        Vector3 lightPos = pos + new Vector3(0f, height * 0.86f, 0f);
        if (lamp != null)
        {
            Bounds b = CalculateWorldBounds(lamp);
            lightPos = new Vector3(b.center.x, b.max.y - 0.35f, b.center.z);
        }

        CreateWarmPointLight(lightPos, lanternLightColor, lightRange, lightIntensity, false);
        CreateEmissiveFlameOrb(lightPos, 0.16f, new Color(1f, 0.82f, 0.42f));
        AddClearance(pos, 1.4f);
    }

    private void SpawnFireBrazier(Vector3 pos, float height, bool spawnPointLight = true)
    {
        SpawnGraveyardProp("fire-basket", pos, 0f, height, true, 1.15f);
        Vector3 flamePos = pos + new Vector3(0f, height + 0.18f, 0f);
        if (spawnPointLight)
        {
            CreateWarmPointLight(flamePos + new Vector3(0f, 0.35f, 0f), new Color(1f, 0.56f, 0.18f), 8.5f, 1.65f, true);
        }
        CreateGroundGlowDisc(new Vector3(pos.x, groundY + 0.012f, pos.z), 2.4f, new Color(1f, 0.55f, 0.16f), 0.30f);
        CreateEmissiveFlameOrb(flamePos, 0.20f, new Color(1f, 0.62f, 0.15f));
    }

    private void CreateWarmPointLight(Vector3 pos, Color color, float range, float intensity, bool flicker)
    {
        GameObject lightObj = new GameObject("WarmAtmosphericLight");
        lightObj.transform.SetParent(envRoot, false);
        lightObj.transform.position = pos;

        Light pt = lightObj.AddComponent<Light>();
        pt.type = LightType.Point;
        pt.color = color;
        pt.range = range;
        pt.intensity = intensity;
        pt.shadows = LightShadows.None; // Fast on both PC and Mobile GPUs

        if (flicker)
        {
            CampfireFlicker f = lightObj.AddComponent<CampfireFlicker>();
            f.baseIntensity = intensity;
        }
    }

    private void CreateEmissiveFlameOrb(Vector3 pos, float scale, Color glowColor)
    {
        GameObject orb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        orb.name = "GlowCore";
        orb.transform.SetParent(envRoot, false);
        orb.transform.position = pos;
        orb.transform.localScale = Vector3.one * scale;
        RemoveColliderNow(orb);

        Renderer orbRend = orb.GetComponent<Renderer>();
        orbRend.sharedMaterial = CreateUnlitGlowMaterial(glowColor);
        orbRend.shadowCastingMode = ShadowCastingMode.Off;
    }

    // Destroy() is deferred to end of frame, which would leave the collider alive during
    // the NavMesh bake in this same frame. DestroyImmediate removes it right away.
    private static void RemoveColliderNow(GameObject go)
    {
        Collider c = go.GetComponent<Collider>();
        if (c != null) DestroyImmediate(c);
    }

    private void TrySpawnObstacleGraveyard(string modelName, Vector3 pos, float yaw, float targetHeight, float minWidth = 0f)
    {
        if (!IsClear(pos, 2.2f)) return;
        GameObject go = SpawnGraveyardProp(modelName, pos, yaw, targetHeight, true, minWidth);
        if (go != null) AddClearance(pos, 2.2f);
    }

    private void TrySpawnObstacleNature(string modelName, Vector3 pos, float yaw, float targetHeight, float minWidth = 0f)
    {
        if (!IsClear(pos, 2.2f)) return;
        GameObject go = SpawnNatureProp(modelName, pos, yaw, targetHeight, true, minWidth);
        if (go != null) AddClearance(pos, 2.2f);
    }

    private GameObject SpawnGraveyardProp(string modelName, Vector3 pos, float yaw, float targetHeight, bool addCollider, float targetWidthOverride = 0f)
    {
        GameObject prefab = LoadModel($"Environment/Graveyard/{modelName}");
        if (prefab == null) return null;

        GameObject inst = InstantiateWrapped(prefab, $"Grave_{modelName}");

        // Apply crisp URP colormap material so it never appears pink
        foreach (Renderer r in inst.GetComponentsInChildren<Renderer>(true))
        {
            Material[] mats = new Material[r.sharedMaterials.Length];
            for (int i = 0; i < mats.Length; i++) mats[i] = graveyardSharedMat;
            r.sharedMaterials = mats;
        }

        PositionAndScaleModel(inst, pos, yaw, targetHeight, targetWidthOverride, addCollider);
        return inst;
    }

    private GameObject SpawnNatureProp(string modelName, Vector3 pos, float yaw, float targetHeight, bool addCollider, float targetWidthOverride = 0f)
    {
        GameObject prefab = LoadModel($"Environment/Nature/{modelName}");
        if (prefab == null) return null;

        GameObject inst = InstantiateWrapped(prefab, $"Nature_{modelName}");

        foreach (Renderer r in inst.GetComponentsInChildren<Renderer>(true))
        {
            Material[] srcMats = r.sharedMaterials;
            Material[] newMats = new Material[srcMats.Length];
            for (int i = 0; i < srcMats.Length; i++)
            {
                newMats[i] = ResolveNatureURPMaterial(srcMats[i]);
            }
            r.sharedMaterials = newMats;
        }

        PositionAndScaleModel(inst, pos, yaw, targetHeight, targetWidthOverride, addCollider);
        return inst;
    }

    private Material ResolveNatureURPMaterial(Material original)
    {
        if (original != null && !string.IsNullOrEmpty(original.name))
        {
            string clean = original.name.Replace(" (Instance)", "").Trim().ToLowerInvariant();
            if (natureMatCache.TryGetValue(clean, out Material cached))
            {
                return cached;
            }

            foreach (var kvp in natureMatCache)
            {
                if (clean.Contains(kvp.Key))
                {
                    return kvp.Value;
                }
            }

            if (original.HasProperty("_Color"))
            {
                Color c = original.color;
                if (c.r < 0.98f || c.g < 0.98f || c.b < 0.98f)
                {
                    Material custom = CreateURPMaterial(c * 0.75f, 0.08f);
                    natureMatCache[clean] = custom;
                    return custom;
                }
            }
        }

        return natureMatCache["stonedark"];
    }

    // Wraps the FBX instance in an empty parent. FBX roots can carry their own import
    // rotation/scale (e.g. Blender's -90 X / 100x); we only ever move/scale the wrapper
    // so the model's original orientation is always preserved.
    private GameObject InstantiateWrapped(GameObject prefab, string wrapperName)
    {
        GameObject wrapper = new GameObject(wrapperName);
        wrapper.transform.SetParent(envRoot, false);
        Instantiate(prefab, wrapper.transform, false);
        return wrapper;
    }

    private void PositionAndScaleModel(GameObject inst, Vector3 targetGroundPos, float yaw, float targetHeight, float targetWidthOverride, bool addCollider)
    {
        inst.transform.position = Vector3.zero;
        inst.transform.rotation = Quaternion.identity;
        inst.transform.localScale = Vector3.one;

        Bounds rawBounds = CalculateWorldBounds(inst);
        float scaleFactor = 1f;
        float heightMultiplier = 1f;
        if (targetWidthOverride > 0f && Mathf.Max(rawBounds.size.x, rawBounds.size.z) > 0.001f)
        {
            scaleFactor = targetWidthOverride / Mathf.Max(rawBounds.size.x, rawBounds.size.z);

            // When sizing by width, targetHeight acts as a height cap (keeps path tiles flat)
            float scaledHeight = rawBounds.size.y * scaleFactor;
            if (targetHeight > 0f && scaledHeight > targetHeight)
            {
                heightMultiplier = targetHeight / scaledHeight;
            }
        }
        else if (rawBounds.size.y > 0.001f)
        {
            scaleFactor = targetHeight / rawBounds.size.y;
        }

        scaleFactor = Mathf.Max(0.001f, scaleFactor);
        Vector3 finalScale = new Vector3(scaleFactor, scaleFactor * heightMultiplier, scaleFactor);
        inst.transform.localScale = finalScale;

        // Capture unrotated bounds (wrapper at origin, no rotation) so the BoxCollider
        // is expressed in the wrapper's local space and aligns at any yaw angle
        Bounds unrotatedScaledBounds = CalculateWorldBounds(inst);
        Vector3 invScale = new Vector3(1f / finalScale.x, 1f / finalScale.y, 1f / finalScale.z);
        Vector3 localCenter = Vector3.Scale(unrotatedScaledBounds.center, invScale);
        Vector3 localSize = Vector3.Scale(unrotatedScaledBounds.size, invScale);

        inst.transform.rotation = Quaternion.Euler(0f, yaw, 0f);

        Bounds rotatedBounds = CalculateWorldBounds(inst);
        float yOffset = targetGroundPos.y - rotatedBounds.min.y;
        inst.transform.position = new Vector3(
            targetGroundPos.x - rotatedBounds.center.x,
            yOffset,
            targetGroundPos.z - rotatedBounds.center.z
        );

        if (addCollider && inst.GetComponentInChildren<Collider>() == null)
        {
            BoxCollider box = inst.AddComponent<BoxCollider>();
            box.center = localCenter;
            // Slightly tighter XZ collider (84%) so player & zombies never snag on tree branch tips
            box.size = new Vector3(localSize.x * 0.84f, localSize.y, localSize.z * 0.84f);
        }
    }

    private Bounds CalculateWorldBounds(GameObject go)
    {
        Renderer[] renderers = go.GetComponentsInChildren<Renderer>(true);
        if (renderers.Length == 0)
        {
            return new Bounds(go.transform.position, Vector3.one);
        }

        Bounds combined = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++)
        {
            combined.Encapsulate(renderers[i].bounds);
        }
        return combined;
    }

    private GameObject LoadModel(string resourcePath)
    {
        if (modelCache.TryGetValue(resourcePath, out GameObject cached))
        {
            return cached;
        }

        GameObject loaded = Resources.Load<GameObject>(resourcePath);
        modelCache[resourcePath] = loaded;
        return loaded;
    }

    private void AddClearance(Vector3 worldPos, float radius)
    {
        clearanceZones.Add(new ClearanceZone(new Vector2(worldPos.x, worldPos.z), radius));
    }

    private bool IsClear(Vector3 worldPos, float extraRadius = 0f)
    {
        Vector2 p = new Vector2(worldPos.x, worldPos.z);
        for (int i = 0; i < clearanceZones.Count; i++)
        {
            float minDist = clearanceZones[i].radius + extraRadius * 0.35f;
            if ((p - clearanceZones[i].posXZ).sqrMagnitude < minDist * minDist)
            {
                return false;
            }
        }
        return true;
    }

    private void RebuildArenaNavMesh()
    {
        NavMeshSurface surface = FindFirstObjectByType<NavMeshSurface>();
        if (surface == null) return;

        // The scene's surface used Render Meshes. We hid the boundary walls' renderers,
        // so with Render Meshes the NavMesh would leak outside the arena (and onto the
        // decorative outer ground). Physics Colliders keeps the invisible walls as borders
        // and ignores purely visual props (paths, moss, outer ground, glow orbs).
        surface.collectObjects = CollectObjects.All;
        surface.useGeometry = UnityEngine.AI.NavMeshCollectGeometry.PhysicsColliders;

        // Temporarily disable trigger volumes (vending / box / wall-buy interaction zones)
        // and the player's colliders so they don't punch holes in the NavMesh.
        List<Collider> disabledForBake = new List<Collider>();
        foreach (Collider c in FindObjectsByType<Collider>(FindObjectsSortMode.None))
        {
            if (!c.enabled) continue;
            bool isDynamicActor = c.GetComponentInParent<PlayerHealth>() != null
                               || c.GetComponentInParent<CompanionAI>() != null
                               || c.GetComponentInParent<UnityEngine.AI.NavMeshAgent>() != null;
            if (c.isTrigger || isDynamicActor)
            {
                c.enabled = false;
                disabledForBake.Add(c);
            }
        }

        Physics.SyncTransforms();
        try
        {
            surface.BuildNavMesh();
            Debug.Log("[AtmosphericMapBuilder] Night blue-fog environment built and NavMesh baked!");
        }
        finally
        {
            foreach (Collider c in disabledForBake)
            {
                if (c != null) c.enabled = true;
            }
        }
    }
}
