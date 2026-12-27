using System.IO;
using ByteDance.PICO.XR;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.XR;
using UnityEngine.Rendering;

namespace LastCrate.EditorTools
{
    /// <summary>Builds the procedural gallery scene and the Android APK.</summary>
    public static class GalleryBuilder
    {
        const string ScenePath = "Assets/Scenes/MainGallery.unity", ApkPath = "Builds/LastCrate.apk";
        const float EyeHeight = 1.5f;

        public static void Scene()
        {
            Directory.CreateDirectory("Assets/Scenes");
            Directory.CreateDirectory("Assets/Materials");
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(.42f, .43f, .47f);

            var solid = Lit("Solid", Color.white, .35f);
            var stone = Lit("Stone", new Color(.16f, .18f, .21f), .1f);
            var brass = Lit("Brass", new Color(.83f, .53f, .18f), .6f);
            var ghost = MaterialAsset("StripedGhost", Shader.Find("LastCrate/Contact"));

            var light = new GameObject("Key Light").AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.1f;
            light.color = new Color(1, .95f, .87f);
            light.transform.rotation = Quaternion.Euler(48, -32, 0);

            Block("Floor", new Vector3(0, -.05f, 1), new Vector3(8, .1f, 8), stone);
            Block("Plinth", new Vector3(0, .53f, 1.2f), new Vector3(.62f, 1.06f, .62f), stone);
            Block("Plinth Trim", new Vector3(0, 1.065f, 1.2f), new Vector3(.66f, .02f, .66f), brass);

            var aim = Rig();

            var carriage = new GameObject("Carriage");
            carriage.transform.SetPositionAndRotation(new Vector3(0, 1.3f, 1.2f), Quaternion.Euler(0, 24, 0));
            var board = carriage.AddComponent<CarriagePresenter>();
            board.puzzles = AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Levels/puzzles.json");
            board.solid = solid;
            board.stripedGhost = ghost;

            var input = new GameObject("Input").AddComponent<EmulatorInputController>();
            input.board = board;
            input.aimPose = aim;
            input.turnLeftButton = Button("< Turn", -.225f, .975f, .135f, brass);
            input.minusButton = Button("Slide -", -.075f, .975f, .135f, brass);
            input.plusButton = Button("Slide +", .075f, .975f, .135f, brass);
            input.turnRightButton = Button("Turn >", .225f, .975f, .135f, brass);
            input.undoButton = Button("Undo", -.2f, .885f, .17f, brass);
            input.resetButton = Button("Reset", 0, .885f, .17f, brass);
            input.nextButton = Button("Next", .2f, .885f, .17f, brass);
            input.beam = Beam(aim);

            var title = Label(new Vector3(0, 1.75f, 1.6f), Quaternion.identity, new Color(.86f, .78f, .62f), .009f);
            title.name = "Level Title";
            board.title = title;

            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            AssetDatabase.SaveAssets();
        }

        public static void Apk()
        {
            Directory.CreateDirectory("Builds");
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = ApkPath,
                target = BuildTarget.Android,
            });
            Debug.Log($"APK {report.summary.result}: {report.summary.totalErrors} errors");
            if (report.summary.result != BuildResult.Succeeded) EditorApplication.Exit(1);
        }

        static Transform Rig()
        {
            var origin = new GameObject("XR Origin").AddComponent<XROrigin>();
            var offset = new GameObject("Camera Offset").transform;
            offset.SetParent(origin.transform, false);

            var camera = new GameObject("Main Camera") { tag = "MainCamera" }.AddComponent<Camera>();
            camera.transform.SetParent(offset, false);
            camera.nearClipPlane = .05f;
            camera.farClipPlane = 40;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.055f, .062f, .078f);
            camera.gameObject.AddComponent<AudioListener>();
            Track(camera.gameObject, "<XRHMD>", "centerEyePosition", "centerEyeRotation");

            origin.Origin = origin.gameObject;
            origin.CameraFloorOffsetObject = offset.gameObject;
            origin.Camera = camera;
            origin.RequestedTrackingOriginMode = XROrigin.TrackingOriginMode.Device;
            origin.CameraYOffset = EyeHeight;
            origin.gameObject.AddComponent<PXR_Manager>(); // required by the PICO SDK

            Hand("Left Aim", offset, "LeftHand");
            return Hand("Right Aim", offset, "RightHand");
        }

        static Transform Hand(string name, Transform parent, string usage)
        {
            var hand = new GameObject(name);
            hand.transform.SetParent(parent, false);
            Track(hand, $"<XRController>{{{usage}}}", "pointerPosition", "pointerRotation");
            return hand.transform;
        }

        static void Track(GameObject target, string device, string position, string rotation)
        {
            var driver = target.AddComponent<TrackedPoseDriver>();
            driver.positionInput = new InputActionProperty(new InputAction("Position", binding: $"{device}/{position}", expectedControlType: "Vector3"));
            driver.rotationInput = new InputActionProperty(new InputAction("Rotation", binding: $"{device}/{rotation}", expectedControlType: "Quaternion"));
            driver.ignoreTrackingState = true;
        }

        static Collider Button(string label, float x, float y, float width, Material material)
        {
            var button = Block(label + " Button", new Vector3(x, y, .87f), new Vector3(width, .065f, .05f), material);
            var tilt = Quaternion.Euler(35, 0, 0);
            button.transform.rotation = tilt;
            Label(button.transform.position + tilt * Vector3.back * .027f, tilt, new Color(.1f, .08f, .05f), .0042f).text = label.ToUpperInvariant();
            return button.GetComponent<Collider>();
        }

        static TextMesh Label(Vector3 position, Quaternion rotation, Color color, float size)
        {
            var text = new GameObject("Label").AddComponent<TextMesh>();
            text.transform.SetPositionAndRotation(position, rotation);
            text.anchor = TextAnchor.MiddleCenter;
            text.fontSize = 64;
            text.characterSize = size;
            text.color = color;
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.GetComponent<Renderer>().sharedMaterial = text.font.material;
            return text;
        }

        static Transform Beam(Transform aim)
        {
            var pivot = new GameObject("Beam").transform;
            pivot.SetParent(aim, false);
            var material = MaterialAsset("Beam", Shader.Find("Universal Render Pipeline/Unlit"));
            material.SetColor("_BaseColor", new Color(.45f, .85f, 1));
            var line = Block("Line", new Vector3(0, 0, .55f), new Vector3(.0015f, .0015f, .9f), material);
            Object.DestroyImmediate(line.GetComponent<Collider>());
            line.transform.SetParent(pivot, false);
            return pivot;
        }

        static GameObject Block(string name, Vector3 position, Vector3 size, Material material)
        {
            var block = GameObject.CreatePrimitive(PrimitiveType.Cube);
            block.name = name;
            block.transform.position = position;
            block.transform.localScale = size;
            block.GetComponent<Renderer>().sharedMaterial = material;
            return block;
        }

        static Material Lit(string name, Color color, float smoothness)
        {
            var material = MaterialAsset(name, Shader.Find("Universal Render Pipeline/Lit"));
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Smoothness", smoothness);
            return material;
        }

        static Material MaterialAsset(string name, Shader shader)
        {
            string path = $"Assets/Materials/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!material) AssetDatabase.CreateAsset(material = new Material(shader), path);
            material.shader = shader;
            return material;
        }
    }
}
