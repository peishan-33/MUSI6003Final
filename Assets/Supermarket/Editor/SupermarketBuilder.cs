using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Supermarket.EditorTools
{
    /// <summary>
    /// Tools > Supermarket menu. "Build Scene" regenerates the whole scene from StoreMap,
    /// so nothing in the scene needs to be placed by hand.
    /// </summary>
    public static class SupermarketBuilder
    {
        const string Root = "Assets/Supermarket";
        const string ScenePath = Root + "/Supermarket.unity";
        const string MaterialFolder = Root + "/Materials";
        const string SteamSpatializer = "Steam Audio Spatializer";

        // ---------- menu ----------

        [MenuItem("Tools/Supermarket/1  Import Steam Audio")]
        public static void ImportSteamAudio()
        {
            string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            string path = Path.Combine(home, "Documents/steamaudio_unity/unity/SteamAudio.unitypackage");
            if (!File.Exists(path))
                path = EditorUtility.OpenFilePanel("Select SteamAudio.unitypackage", home, "unitypackage");
            if (string.IsNullOrEmpty(path)) return;
            AssetDatabase.ImportPackage(path, false);
        }

        [MenuItem("Tools/Supermarket/2  Build Scene")]
        public static void BuildScene()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            bool hrtf = EnsureSpatializer();
            PlaceholderAudio.EnsureAll();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var root = new GameObject("Supermarket").transform;

            BuildGeometry(root);
            var door = BuildDoor(root);
            var beacon = BuildBeacon(root);
            BuildReverb(root);
            var player = BuildPlayer();
            BuildCamera();
            var flow = BuildFlow(player, door, beacon);
            BuildRounds(flow, door);
            BuildMusic(flow, door);

            EditorSceneManager.SaveScene(scene, ScenePath);
            AddToBuildSettings();
            AssetDatabase.SaveAssets();

            Debug.Log("Supermarket: scene built at " + ScenePath);
            if (!hrtf)
                EditorUtility.DisplayDialog("Supermarket",
                    "The scene is built, but Steam Audio is not installed yet, so sounds are only " +
                    "panned left/right.\n\nRun Tools > Supermarket > 1 Import Steam Audio, wait for the " +
                    "import to finish, then run Build Scene again.", "OK");
        }

        // ---------- audio settings ----------

        static bool EnsureSpatializer()
        {
            if (!AudioSettings.GetSpatializerPluginNames().Contains(SteamSpatializer)) return false;

            var manager = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/AudioManager.asset").FirstOrDefault();
            if (manager != null)
            {
                var so = new SerializedObject(manager);
                var prop = so.FindProperty("m_SpatializerPlugin");
                if (prop != null && prop.stringValue != SteamSpatializer)
                {
                    prop.stringValue = SteamSpatializer;
                    so.ApplyModifiedProperties();
                }
            }
            AudioSettings.SetSpatializerPluginName(SteamSpatializer);
            return true;
        }

        // ---------- geometry ----------

        static void BuildGeometry(Transform root)
        {
            float w = StoreMap.Width, d = StoreMap.Depth, t = StoreMap.WallThickness, h = StoreMap.WallHeight;
            var wall = Mat("Wall", new Color(0.55f, 0.55f, 0.58f));
            var floor = Mat("Floor", new Color(0.16f, 0.16f, 0.18f));
            var shelf = Mat("Shelf", new Color(0.80f, 0.62f, 0.30f));
            var freezer = Mat("Freezer", new Color(0.35f, 0.70f, 0.95f));
            var counter = Mat("Counter", new Color(0.90f, 0.35f, 0.30f));
            var bagging = Mat("Bagging", new Color(0.60f, 0.80f, 0.45f));
            var porch = Mat("Porch", new Color(0.10f, 0.10f, 0.11f));

            var env = new GameObject("Environment").transform;
            env.SetParent(root);

            Box(env, "Floor", Rect.MinMaxRect(0, 0, w, d), -0.05f, 0.05f, floor, false);
            Box(env, "Porch", StoreMap.Porch, -0.05f, 0.05f, porch, false);

            Box(env, "Wall Left", Rect.MinMaxRect(-t, -t, 0, d + t), 0, h, wall, true);
            Box(env, "Wall Right", Rect.MinMaxRect(w, -t, w + t, d + t), 0, h, wall, true);
            Box(env, "Wall Top", Rect.MinMaxRect(0, d, w, d + t), 0, h, wall, true);
            Box(env, "Wall Bottom A", Rect.MinMaxRect(0, -t, StoreMap.DoorLeft, 0), 0, h, wall, true);
            Box(env, "Wall Bottom B", Rect.MinMaxRect(StoreMap.DoorRight, -t, w, 0), 0, h, wall, true);

            Box(env, "Top Shelf", StoreMap.TopShelf, 0, 2f, shelf, true);
            Box(env, "Left Shelf", StoreMap.LeftShelf, 0, 2f, shelf, true);
            Box(env, "Back Shelf", StoreMap.BackShelf, 0, 2f, shelf, true);
            Box(env, "Freezer", StoreMap.Freezer, 0, 2f, freezer, true);
            Box(env, "Counter", StoreMap.Counter, 0, 0.9f, counter, true);
            Box(env, "Bagging Area", StoreMap.Bagging, 0, 0.8f, bagging, true);

            // Invisible fence so the player cannot wander off outside.
            Rect p = StoreMap.Porch;
            Fence(env, "Porch Fence Left", Rect.MinMaxRect(p.xMin - t, p.yMin - t, p.xMin, -t), h);
            Fence(env, "Porch Fence Right", Rect.MinMaxRect(p.xMax, p.yMin - t, p.xMax + t, -t), h);
            Fence(env, "Porch Fence Back", Rect.MinMaxRect(p.xMin, p.yMin - t, p.xMax, p.yMin), h);
        }

        static AutoDoor BuildDoor(Transform root)
        {
            float t = StoreMap.WallThickness;
            var go = new GameObject("Door");
            go.transform.SetParent(root);
            go.transform.position = new Vector3(StoreMap.DoorCenterX, 0f, -t * 0.5f);

            var blocker = go.AddComponent<BoxCollider>();
            blocker.center = new Vector3(0f, StoreMap.WallHeight * 0.5f, 0f);
            blocker.size = new Vector3(StoreMap.DoorWidth, StoreMap.WallHeight, t);

            var panel = GameObject.CreatePrimitive(PrimitiveType.Cube);
            panel.name = "Door Panel";
            UnityEngine.Object.DestroyImmediate(panel.GetComponent<Collider>());
            panel.transform.SetParent(go.transform);
            panel.transform.localPosition = new Vector3(0f, 1.1f, 0f);
            panel.transform.localScale = new Vector3(StoreMap.DoorWidth, 2.2f, t * 0.5f);
            panel.GetComponent<Renderer>().sharedMaterial = Mat("Door", new Color(0.95f, 0.90f, 0.40f));

            var speaker = new GameObject("Door Sound");
            speaker.transform.SetParent(go.transform);
            speaker.transform.localPosition = new Vector3(0f, 1.8f, 0f);
            var source = speaker.AddComponent<AudioSource>();
            SpatialAudio.Configure(source);

            var door = go.AddComponent<AutoDoor>();
            door.source = source;
            door.openClip = PlaceholderAudio.Clip("door_open");
            door.closeClip = PlaceholderAudio.Clip("door_close");
            door.blocker = blocker;
            door.panel = panel;
            return door;
        }

        static AudioSource BuildBeacon(Transform root)
        {
            var go = new GameObject("Checkout Beacon");
            go.transform.SetParent(root);
            // The music comes from the counter itself; reaching it from any side counts.
            go.transform.position = StoreMap.Center(StoreMap.Counter, 1.0f);
            var source = go.AddComponent<AudioSource>();
            SpatialAudio.Configure(source);
            source.clip = PlaceholderAudio.Clip("beacon_loop");
            source.loop = true;
            return source;
        }

        static void BuildReverb(Transform root)
        {
            var go = new GameObject("Store Reverb");
            go.transform.SetParent(root);
            go.transform.position = new Vector3(StoreMap.Width * 0.5f, 1.5f, StoreMap.Depth * 0.5f);
            var zone = go.AddComponent<AudioReverbZone>();
            zone.minDistance = 40f;
            zone.maxDistance = 45f;
            SpatialAudio.ConfigureRoom(zone);
        }

        static PlayerController BuildPlayer()
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            go.name = "Player (Cashier)";
            UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
            go.GetComponent<Renderer>().sharedMaterial = Mat("Player", Color.white);
            // The capsule mesh is centred on its pivot; lift the mesh, keep the pivot on the floor.
            var mesh = go.GetComponent<MeshFilter>().sharedMesh;
            var visual = new GameObject("Body");
            visual.transform.SetParent(go.transform);
            visual.transform.localPosition = new Vector3(0f, 0.9f, 0f);
            visual.transform.localScale = new Vector3(0.6f, 0.9f, 0.6f);
            visual.AddComponent<MeshFilter>().sharedMesh = mesh;
            visual.AddComponent<MeshRenderer>().sharedMaterial = Mat("Player", Color.white);
            UnityEngine.Object.DestroyImmediate(go.GetComponent<MeshRenderer>());
            UnityEngine.Object.DestroyImmediate(go.GetComponent<MeshFilter>());

            go.transform.position = StoreMap.PlayerSpawn;

            var cc = go.AddComponent<CharacterController>();
            cc.center = new Vector3(0f, 0.9f, 0f);
            cc.height = 1.8f;
            cc.radius = 0.3f;
            cc.skinWidth = 0.03f;
            cc.stepOffset = 0.1f;

            var ears = new GameObject("Ears");
            ears.transform.SetParent(go.transform);
            ears.transform.localPosition = new Vector3(0f, StoreMap.EarHeight, 0f);
            ears.AddComponent<AudioListener>();

            var feet = go.AddComponent<AudioSource>();
            SpatialAudio.ConfigureHeadLocked(feet);

            var player = go.AddComponent<PlayerController>();
            player.feet = feet;
            player.stepClips = PlaceholderAudio.Clips("player_step", 3);
            player.bumpClip = PlaceholderAudio.Clip("wall_bump");
            return player;
        }

        static void BuildCamera()
        {
            var go = new GameObject("Map Camera");
            go.tag = "MainCamera";
            var cam = go.AddComponent<Camera>();
            cam.orthographic = true;
            float zMin = StoreMap.Porch.yMin, zMax = StoreMap.Depth;
            cam.orthographicSize = (zMax - zMin) * 0.5f + 1.5f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 60f;
            go.transform.position = new Vector3(StoreMap.Width * 0.5f, 30f, (zMin + zMax) * 0.5f);
            go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
        }

        static GameFlow BuildFlow(PlayerController player, AutoDoor door, AudioSource beacon)
        {
            var go = new GameObject("Game Flow");
            var ui = go.AddComponent<AudioSource>();
            SpatialAudio.ConfigureHeadLocked(ui);

            var flow = go.AddComponent<GameFlow>();
            flow.player = player;
            flow.door = door;
            flow.beacon = beacon;
            flow.ui = ui;
            flow.arriveClip = PlaceholderAudio.Clip("arrive");

            var guideGo = new GameObject("Tour Guide Sound");
            guideGo.transform.position = StoreMap.Center(StoreMap.LeftShelf, 1.2f);
            var guide = guideGo.AddComponent<AudioSource>();
            SpatialAudio.Configure(guide);
            flow.guide = guide;

            // Clockwise round of the store: left, front, right (freezer), back.
            flow.stations = new[]
            {
                Station("Left shelf", StoreMap.LeftShelf, "Follow the sound\nto find the left shelf", "guide_left",
                    new[] { "left_pick" }, new[] { "left_put" },
                    new Vector3(1.5f, 0, 7f), new Vector3(1.5f, 0, 12f)),
                Station("Front shelf", StoreMap.TopShelf, "Follow the sound\nto find the front shelf", "guide_front",
                    new[] { "front_pick" }, new[] { "front_put" },
                    new Vector3(7f, 0, 14.5f), new Vector3(16f, 0, 14.5f)),
                Station("Freezer", StoreMap.Freezer, "Follow the sound\nto find the right shelf", "guide_freezer",
                    new[] { "freezer_open", "freezer_pick", "freezer_close" },
                    new[] { "freezer_open", "freezer_put", "freezer_close" },
                    new Vector3(22.5f, 0, 5f), new Vector3(22.5f, 0, 11f)),
                Station("Back shelf", StoreMap.BackShelf, "Follow the sound\nto find the back shelf", "guide_back",
                    new[] { "back_pick" }, new[] { "back_put" },
                    new Vector3(9f, 0, 1.5f), new Vector3(18f, 0, 1.5f)),
            };
            flow.cashierSpot = StoreMap.CashierSpot;
            flow.counter = StoreMap.Counter;
            return flow;
        }

        static void BuildRounds(GameFlow flow, AutoDoor door)
        {
            var go = new GameObject("Round Manager");
            var rounds = go.AddComponent<RoundManager>();
            rounds.flow = flow;
            rounds.door = door;
            rounds.ui = flow.ui;
            rounds.counterSound = Speaker(go.transform, "Counter Sound", StoreMap.Center(StoreMap.Counter, 1.0f));
            rounds.baggingSound = Speaker(go.transform, "Bagging Sound", StoreMap.Center(StoreMap.Bagging, 0.9f));
            rounds.customerSteps = PlaceholderAudio.Clips("customer_step", 3);
            rounds.counterItemClips = PlaceholderAudio.Clips("item", 3);
            rounds.baggingClips = PlaceholderAudio.Clips("bagging", 3);
            rounds.scanClip = PlaceholderAudio.Clip("scan");
            rounds.payClip = PlaceholderAudio.Clip("pay");
            rounds.waitingClip = PlaceholderAudio.Clip("customer_waiting");
            rounds.hideClip = PlaceholderAudio.Clip("bag_hide");
            rounds.talkA = PlaceholderAudio.Clips("talk_a", 3);
            rounds.talkB = PlaceholderAudio.Clips("talk_b", 3);
            rounds.correctClip = PlaceholderAudio.Clip("correct");
            rounds.wrongClip = PlaceholderAudio.Clip("wrong");
            rounds.customerMaterial = Mat("Customer", new Color(1.0f, 0.45f, 0.85f));
        }

        // Four music stems in the four corners, up near the ceiling like shop loudspeakers.
        // Front = the wall the cashier faces. Each stem is centred on its corner but reaches the
        // whole store, so the four overlap everywhere: full level within 3.5 m of the corner,
        // then 3.5 / D. Small enough that walking towards a corner is clearly heard as that stem
        // getting louder, large enough that the opposite corner is still faintly there.
        static void BuildMusic(GameFlow flow, AutoDoor door)
        {
            var go = new GameObject("Music");
            var music = go.AddComponent<StoreMusic>();
            music.flow = flow;
            music.door = door;

            const float inset = 1.2f, height = 2.5f, reference = 3.5f;
            float w = StoreMap.Width, d = StoreMap.Depth;
            var names = new[] { "Front Left", "Front Right", "Back Left", "Back Right" };
            var clips = new[] { "music_fl", "music_fr", "music_bl", "music_br" };
            var spots = new[]
            {
                new Vector3(inset, height, d - inset), new Vector3(w - inset, height, d - inset),
                new Vector3(inset, height, inset), new Vector3(w - inset, height, inset),
            };

            music.stems = new AudioSource[4];
            for (int i = 0; i < 4; i++)
            {
                var s = Speaker(go.transform, "Music " + names[i], spots[i]);
                SpatialAudio.Configure(s, reference);
                s.clip = PlaceholderAudio.Clip(clips[i]);
                s.loop = true;
                s.volume = 0f;
                music.stems[i] = s;
            }
        }

        static AudioSource Speaker(Transform parent, string name, Vector3 position)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent);
            go.transform.position = position;
            var source = go.AddComponent<AudioSource>();
            SpatialAudio.Configure(source);
            return source;
        }

        // ---------- helpers ----------

        static TourStation Station(string name, Rect rect, string goText, string guide, string[] pick, string[] put, params Vector3[] spots)
        {
            return new TourStation
            {
                name = name,
                rect = rect,
                goText = goText,
                guideClip = PlaceholderAudio.Clip(guide),
                pickClips = pick.Select(PlaceholderAudio.Clip).ToArray(),
                putClips = put.Select(PlaceholderAudio.Clip).ToArray(),
                customerSpots = spots,
            };
        }

        static GameObject Box(Transform parent, string name, Rect xz, float y0, float height, Material mat, bool solid)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent);
            go.transform.position = new Vector3(xz.center.x, y0 + height * 0.5f, xz.center.y);
            go.transform.localScale = new Vector3(xz.width, height, xz.height);
            go.GetComponent<Renderer>().sharedMaterial = mat;
            if (!solid) UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
            return go;
        }

        static void Fence(Transform parent, string name, Rect xz, float height)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent);
            go.transform.position = new Vector3(xz.center.x, height * 0.5f, xz.center.y);
            go.AddComponent<BoxCollider>().size = new Vector3(xz.width, height, xz.height);
        }

        static Material Mat(string name, Color color)
        {
            Directory.CreateDirectory(MaterialFolder);
            string path = MaterialFolder + "/" + name + ".mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                var shader = Shader.Find("Universal Render Pipeline/Unlit");
                if (shader == null) shader = Shader.Find("Unlit/Color");
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static void AddToBuildSettings()
        {
            var scenes = EditorBuildSettings.scenes.ToList();
            if (scenes.Any(s => s.path == ScenePath)) return;
            scenes.Insert(0, new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }
    }
}
