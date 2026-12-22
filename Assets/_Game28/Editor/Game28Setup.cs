using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Game28.Game;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Game28.EditorTools
{
    /// <summary>
    /// One-click project setup: TextMeshPro essentials, sprite import settings, the ArtLibrary asset,
    /// the Main scene and the phone player settings. Safe to run again at any time.
    /// Menu: Game28 > Setup Project.   Batch: -executeMethod Game28.EditorTools.Game28Setup.RunBatch
    /// </summary>
    public static class Game28Setup
    {
        const string ArtRoot = "Assets/_Game28/Art";
        const string LibraryPath = "Assets/_Game28/Resources/Game28ArtLibrary.asset";
        const string ScenePath = "Assets/_Game28/Scenes/Main.unity";

        [MenuItem("Game28/Setup Project")]
        public static void Run()
        {
            Step("TextMeshPro essentials", ImportTmpEssentials);
            Step("Rendering settings", ConfigureRendering);
            Step("Sprite import settings", ConfigurePngImports);
            Step("SVG import settings", ConfigureSvgImports);
            Step("Fonts", BuildFonts);
            Step("Art library", BuildArtLibrary);
            Step("Main scene", BuildScene);
            Step("Player settings", ConfigurePlayerSettings);
            AssetDatabase.SaveAssets();
            Debug.Log("[Game28] Setup finished.");
        }

        public static void RunBatch()
        {
            Run();
            EditorApplication.Exit(0);
        }

        [MenuItem("Game28/Toggle Auto Player")]
        public static void ToggleAuto()
        {
            bool on = !EditorPrefs.GetBool("g28.auto", false);
            EditorPrefs.SetBool("g28.auto", on);
            Debug.Log("[Game28] Auto player " + (on ? "ON: a bot plays the human seat." : "OFF"));
        }

        [MenuItem("Game28/Toggle Scripted Human")]
        public static void ToggleScripted()
        {
            bool on = !EditorPrefs.GetBool("g28.scripted", false);
            EditorPrefs.SetBool("g28.scripted", on);
            Debug.Log("[Game28] Scripted human " + (on ? "ON: seat 0 is played through the human input paths." : "OFF"));
        }

        [MenuItem("Game28/Local Seat/0")] static void Seat0() => EditorPrefs.SetInt("g28.localseat", 0);
        [MenuItem("Game28/Local Seat/1")] static void Seat1() => EditorPrefs.SetInt("g28.localseat", 1);
        [MenuItem("Game28/Local Seat/2")] static void Seat2() => EditorPrefs.SetInt("g28.localseat", 2);
        [MenuItem("Game28/Local Seat/3")] static void Seat3() => EditorPrefs.SetInt("g28.localseat", 3);

        [MenuItem("Game28/Auto Join From Temp File")]
        static void AutoJoinFromFile()
        {
            string code = System.IO.File.Exists("Temp/g28-autojoin.txt") ? System.IO.File.ReadAllText("Temp/g28-autojoin.txt").Trim() : "";
            EditorPrefs.SetString("g28.autojoin", code);
            Debug.Log("[Game28] auto-join set to '" + code + "'");
        }

        [MenuItem("Game28/Auto Join Off")] static void AutoJoinOff() => EditorPrefs.SetString("g28.autojoin", "");

        [MenuItem("Game28/Toggle Parity State")]
        public static void ToggleParity()
        {
            bool on = !EditorPrefs.GetBool("g28.parity", false);
            EditorPrefs.SetBool("g28.parity", on);
            Debug.Log("[Game28] Parity state " + (on ? "ON: the table shows the artifact's moment." : "OFF"));
        }

        [MenuItem("Game28/Parity On")] static void ParityOn() { EditorPrefs.SetBool("g28.parity", true); EditorPrefs.SetBool("g28.auto", false); EditorPrefs.SetInt("g28.themetest", -1); EditorPrefs.SetInt("g28.gvh", 2340); }
        [MenuItem("Game28/Parity Off")] static void ParityOff() { EditorPrefs.SetBool("g28.parity", false); EditorPrefs.SetInt("g28.paritysheet", 0); EditorPrefs.SetInt("g28.parityvar", 0); }
        [MenuItem("Game28/Parity Sheet/None")] static void SheetNone() => EditorPrefs.SetInt("g28.paritysheet", 0);
        [MenuItem("Game28/Parity Sheet/Menu")] static void SheetMenu() => EditorPrefs.SetInt("g28.paritysheet", 1);
        [MenuItem("Game28/Parity Sheet/Rules")] static void SheetRules() => EditorPrefs.SetInt("g28.paritysheet", 2);
        [MenuItem("Game28/Parity Sheet/Bid")] static void SheetBid() => EditorPrefs.SetInt("g28.paritysheet", 3);
        [MenuItem("Game28/Parity Sheet/Trump")] static void SheetTrump() => EditorPrefs.SetInt("g28.paritysheet", 4);
        [MenuItem("Game28/Parity Sheet/Lobby Start")] static void SheetL5() => EditorPrefs.SetInt("g28.paritysheet", 5);
        [MenuItem("Game28/Parity Sheet/Lobby Host")] static void SheetL6() => EditorPrefs.SetInt("g28.paritysheet", 6);
        [MenuItem("Game28/Parity Sheet/Lobby Join")] static void SheetL7() => EditorPrefs.SetInt("g28.paritysheet", 7);
        [MenuItem("Game28/Parity Sheet/Lobby Wait")] static void SheetL8() => EditorPrefs.SetInt("g28.paritysheet", 8);
        [MenuItem("Game28/Parity Sheet/Lobby Ready")] static void SheetL9() => EditorPrefs.SetInt("g28.paritysheet", 9);
        [MenuItem("Game28/Parity Sheet/Lobby Closed")] static void SheetL10() => EditorPrefs.SetInt("g28.paritysheet", 10);
        [MenuItem("Game28/Parity Sheet/Lobby Drop")] static void SheetL11() => EditorPrefs.SetInt("g28.paritysheet", 11);
        [MenuItem("Game28/Parity Sheet/Game Mode")] static void SheetL12() => EditorPrefs.SetInt("g28.paritysheet", 12);
        [MenuItem("Game28/Parity Sheet/Result Win")] static void SheetL13() => EditorPrefs.SetInt("g28.paritysheet", 13);
        [MenuItem("Game28/Parity Sheet/Result Lose")] static void SheetL14() => EditorPrefs.SetInt("g28.paritysheet", 14);
        [MenuItem("Game28/Parity Sheet/Result Match")] static void SheetL15() => EditorPrefs.SetInt("g28.paritysheet", 15);
        [MenuItem("Game28/Parity Sheet/Online Start")] static void SheetL16() => EditorPrefs.SetInt("g28.paritysheet", 16);
        [MenuItem("Game28/Parity Sheet/Online Host")] static void SheetL17() => EditorPrefs.SetInt("g28.paritysheet", 17);
        [MenuItem("Game28/Parity Sheet/Online Join")] static void SheetL18() => EditorPrefs.SetInt("g28.paritysheet", 18);
        [MenuItem("Game28/Parity Sheet/Online Problem")] static void SheetL19() => EditorPrefs.SetInt("g28.paritysheet", 19);
        [MenuItem("Game28/Parity Sheet/Welcome Name")] static void SheetL20() => EditorPrefs.SetInt("g28.paritysheet", 20);
        [MenuItem("Game28/Parity Sheet/Welcome Age")] static void SheetL21() => EditorPrefs.SetInt("g28.paritysheet", 21);
        [MenuItem("Game28/Parity Sheet/Welcome Privacy")] static void SheetL22() => EditorPrefs.SetInt("g28.paritysheet", 22);
        [MenuItem("Game28/Parity Sheet/Quick Chat")] static void SheetL23() => EditorPrefs.SetInt("g28.paritysheet", 23);
        [MenuItem("Game28/Parity Sheet/Overlap Check")] static void SheetOverlap() => EditorPrefs.SetInt("g28.paritysheet", 90);
        [MenuItem("Game28/Parity Sheet/Settings")] static void SheetL24() => EditorPrefs.SetInt("g28.paritysheet", 24);
        [MenuItem("Game28/Reset Profile (show welcome)")] static void ResetProfile() { UnityEngine.PlayerPrefs.DeleteKey("g28.age"); UnityEngine.PlayerPrefs.DeleteKey("g28.consent"); UnityEngine.PlayerPrefs.Save(); }
        [MenuItem("Game28/Parity Sheet/Variant A")] static void VarA() => EditorPrefs.SetInt("g28.parityvar", 0);
        [MenuItem("Game28/Parity Sheet/Variant B")] static void VarB() => EditorPrefs.SetInt("g28.parityvar", 1);

        [MenuItem("Game28/Open Main Scene")]
        public static void OpenMain()
        {
            EditorSceneManager.OpenScene(ScenePath);
        }

        /// <summary>Sets the Game window to a portrait phone size so screenshots match what a phone shows.</summary>
        [MenuItem("Game28/Game View Phone Size")]
        public static void PhoneGameView()
        {
            try
            {
                int w = 1080, h = EditorPrefs.GetInt("g28.gvh", 2340); // g28.gvh lets tests use a shorter screen like some phones
                var asm = typeof(Editor).Assembly;
                var sizesType = asm.GetType("UnityEditor.GameViewSizes");
                var singleton = typeof(ScriptableSingleton<>).MakeGenericType(sizesType);
                var instance = singleton.GetProperty("instance").GetValue(null);
                var groupType = sizesType.GetProperty("currentGroupType").GetValue(instance);
                var group = sizesType.GetMethod("GetGroup").Invoke(instance, new[] { groupType });
                var sizeType = asm.GetType("UnityEditor.GameViewSize");
                var enumType = asm.GetType("UnityEditor.GameViewSizeType");
                var fixedRes = Enum.Parse(enumType, "FixedResolution");
                var ctor = sizeType.GetConstructor(new[] { enumType, typeof(int), typeof(int), typeof(string) });
                var size = ctor.Invoke(new object[] { fixedRes, w, h, "Phone 1080x2340" });
                group.GetType().GetMethod("AddCustomSize").Invoke(group, new[] { size });
                int index = (int)group.GetType().GetMethod("GetTotalCount").Invoke(group, null) - 1;
                var gameViewType = asm.GetType("UnityEditor.GameView");
                var window = EditorWindow.GetWindow(gameViewType);
                var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
                gameViewType.GetMethod("SizeSelectionCallback", flags).Invoke(window, new object[] { index, size });
                window.Repaint();
                Debug.Log("[Game28] Game view set to " + w + "x" + h);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Game28] Could not set the Game view size: " + e.Message);
            }
        }

        static void Step(string name, Action action)
        {
            try
            {
                action();
                Debug.Log("[Game28] OK: " + name);
            }
            catch (Exception e)
            {
                Debug.LogError("[Game28] FAILED: " + name + "\n" + e);
            }
        }

        // --------------------------------------------------------------------- TMP

        static void ImportTmpEssentials()
        {
            if (File.Exists("Assets/TextMesh Pro/Resources/TMP Settings.asset"))
            {
                Debug.Log("[Game28] TMP essentials already imported.");
                return;
            }
            var info = UnityEditor.PackageManager.PackageInfo.FindForAssembly(typeof(TMPro.TMP_Text).Assembly);
            if (info == null) throw new Exception("Could not locate the TextMeshPro package.");
            string pkg = Path.Combine(info.resolvedPath, "Package Resources", "TMP Essential Resources.unitypackage");
            if (!File.Exists(pkg)) throw new Exception("Missing " + pkg);
            AssetDatabase.ImportPackage(pkg, false);
            AssetDatabase.Refresh();
            Debug.Log("[Game28] Imported TMP essentials. If text looks wrong, run Setup once more.");
        }

        // -------------------------------------------------------------- png imports

        /// <summary>
        /// Gamma colour space so alpha blending, gradients and overlays render exactly like the web artifact, and no HDR buffer
        /// (the UI does not need one and it costs bandwidth on phones).
        /// </summary>
        static void ConfigureRendering()
        {
            if (PlayerSettings.colorSpace != ColorSpace.Gamma) PlayerSettings.colorSpace = ColorSpace.Gamma;
            var rp = UnityEngine.Rendering.GraphicsSettings.defaultRenderPipeline;
            if (rp != null)
            {
                var so = new SerializedObject(rp);
                var hdr = so.FindProperty("m_SupportsHDR");
                if (hdr != null && hdr.boolValue)
                {
                    hdr.boolValue = false;
                    so.ApplyModifiedProperties();
                    EditorUtility.SetDirty(rp);
                }
            }
        }

        static void ConfigurePngImports()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { ArtRoot }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!path.EndsWith(".png", StringComparison.OrdinalIgnoreCase)) continue;
                var ti = AssetImporter.GetAtPath(path) as TextureImporter;
                if (ti == null) continue;

                // pictures that are drawn smaller than their size (cards, portraits, card backs) need mipmaps and trilinear
                // filtering, otherwise thin gold lines shimmer and break up
                bool shrunk = path.Contains("/CardFaces/") || path.Contains("/Themes/") || path.Contains("/Avatars/") || path.Contains("/CardBacks/");
                bool changed = false;
                if (ti.textureType != TextureImporterType.Sprite) { ti.textureType = TextureImporterType.Sprite; changed = true; }
                if (ti.spriteImportMode != SpriteImportMode.Single) { ti.spriteImportMode = SpriteImportMode.Single; changed = true; }
                if (ti.mipmapEnabled != shrunk) { ti.mipmapEnabled = shrunk; changed = true; }
                var wantFilter = shrunk ? FilterMode.Trilinear : FilterMode.Bilinear;
                if (ti.filterMode != wantFilter) { ti.filterMode = wantFilter; changed = true; }
                if (!ti.alphaIsTransparency) { ti.alphaIsTransparency = true; changed = true; }
                if (ti.spritePixelsPerUnit != 100f) { ti.spritePixelsPerUnit = 100f; changed = true; }
                if (ti.maxTextureSize != 1024) { ti.maxTextureSize = 1024; changed = true; }
                if (ti.textureCompression != TextureImporterCompression.CompressedHQ) { ti.textureCompression = TextureImporterCompression.CompressedHQ; changed = true; }
                if (ti.compressionQuality != 100) { ti.compressionQuality = 100; changed = true; }

                var settings = new TextureImporterSettings();
                ti.ReadTextureSettings(settings);
                if (settings.spriteMeshType != SpriteMeshType.FullRect)
                {
                    settings.spriteMeshType = SpriteMeshType.FullRect;
                    ti.SetTextureSettings(settings);
                    changed = true;
                }
                foreach (var platform in new[] { "Android", "iPhone" })
                {
                    var ps = ti.GetPlatformTextureSettings(platform);
                    if (!ps.overridden || ps.format != TextureImporterFormat.ASTC_4x4 || ps.compressionQuality != 100 || ps.maxTextureSize != 1024)
                    {
                        ps.overridden = true;
                        ps.format = TextureImporterFormat.ASTC_4x4;
                        ps.compressionQuality = 100;
                        ps.maxTextureSize = 1024;
                        ti.SetPlatformTextureSettings(ps);
                        changed = true;
                    }
                }
                if (changed) ti.SaveAndReimport();
            }
        }

        // -------------------------------------------------------------- svg imports

        /// <summary>
        /// The SVG importer defaults to UI Toolkit VectorImage assets. uGUI needs Sprites, so the suits and icons
        /// are switched to a sprite output type. The enum values are tried in turn until a Sprite appears.
        /// </summary>
        static void ConfigureSvgImports()
        {
            foreach (var folder in new[] { ArtRoot + "/Sprites/suits", ArtRoot + "/Sprites/icons" })
            {
                foreach (var guid in AssetDatabase.FindAssets("", new[] { folder }))
                {
                    string path = AssetDatabase.GUIDToAssetPath(guid);
                    if (!path.EndsWith(".svg", StringComparison.OrdinalIgnoreCase)) continue;
                    if (LoadSprite(path) != null) continue;
                    string metaPath = path + ".meta";
                    if (!File.Exists(metaPath)) continue;
                    string original = File.ReadAllText(metaPath);
                    bool ok = false;
                    foreach (int type in new[] { 1, 0, 2 })
                    {
                        string edited = System.Text.RegularExpressions.Regex.Replace(original, @"svgType: \d+", "svgType: " + type);
                        File.WriteAllText(metaPath, edited);
                        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate | ImportAssetOptions.ForceSynchronousImport);
                        if (LoadSprite(path) != null) { ok = true; break; }
                    }
                    if (!ok)
                    {
                        File.WriteAllText(metaPath, original);
                        Debug.LogWarning("[Game28] Could not produce a Sprite for " + path);
                    }
                }
            }
        }

        // ------------------------------------------------------------------ fonts

        const string FontSrc = "Assets/_Game28/Fonts";
        const string FontOut = "Assets/_Game28/Resources/Fonts";

        /// <summary>
        /// Turns the Josefin Sans and Limelight .ttf files into TextMeshPro SDF font assets under Resources/Fonts.
        /// Josefin Sans Regular is the main font and carries Josefin Sans Bold as its bold weight, so FontStyles.Bold and the
        /// rich-text bold tag pick the real bold. Missing glyphs fall back to the default TMP font.
        /// </summary>
        [MenuItem("Game28/Setup Fonts")]
        public static void BuildFonts()
        {
            Directory.CreateDirectory(FontOut);
            var bold = MakeFont("JosefinSans-Bold");
            var semi = MakeFont("JosefinSans-SemiBold");
            var regular = MakeFont("JosefinSans-Regular");
            MakeFont("Limelight-Regular");
            MakeFont("AlfaSlabOne-Regular");   // the title sign on the start screen, in every theme

            // the Velvet Room: Jost for everything. Medium is the body weight and carries SemiBold (600, the turn hint) and Bold as its heavier
            // weights; SemiBold (numbers and titles) carries Bold for FontStyles.Bold.
            var jBold = MakeFont("Jost-Bold");
            var jSemi = MakeFont("Jost-SemiBold");
            var jMed = MakeFont("Jost-Medium");
            MakeFont("Jost-Regular");
            if (jMed != null && jSemi != null && jBold != null)
            {
                jMed.fontWeightTable[6].regularTypeface = jSemi;
                jMed.fontWeightTable[7].regularTypeface = jBold;
                jSemi.fontWeightTable[7].regularTypeface = jBold;
                EditorUtility.SetDirty(jMed);
                EditorUtility.SetDirty(jSemi);
            }
            MakeFaceMaterial();

            // the other three tables: Heirloom (Manrope + Playfair Display Black Italic), Tournament (Archivo) and Observatory (Manrope + Marcellus)
            var mrBold = MakeFont("Manrope-Bold");
            var mrSemi = MakeFont("Manrope-SemiBold");
            MakeFont("Manrope-ExtraBold");
            if (mrSemi != null && mrBold != null)
            {
                mrSemi.fontWeightTable[7].regularTypeface = mrBold; // FontStyles.Bold picks Manrope Bold; the regular face is SemiBold
                EditorUtility.SetDirty(mrSemi);
            }
            var arBold = MakeFont("Archivo-Bold");
            var arXBold = MakeFont("Archivo-ExtraBold");
            if (arBold != null)
            {
                arBold.fontWeightTable[7].regularTypeface = arBold;
                EditorUtility.SetDirty(arBold);
            }
            MakeFont("PlayfairDisplay-BlackItalic");
            MakeFont("PlayfairDisplay-Black");
            MakeFont("Marcellus-Regular");
            if (regular != null && bold != null)
            {
                regular.fontWeightTable[7].regularTypeface = bold; // slot 7 is the Bold weight
                if (semi != null) regular.fontWeightTable[6].regularTypeface = semi; // slot 6 is SemiBold (600), used by the turn hint
                EditorUtility.SetDirty(regular);
            }
            AssetDatabase.SaveAssets();
        }

        /// <summary>
        /// The material the start screen copies for its picture-filled and outlined text (HomeView.PaintText). It lives in Resources so that a build
        /// carries TextMeshPro's full Distance Field shader and its OUTLINE_ON variant: the shader is not referenced by any font asset (they use the
        /// mobile one), so Shader.Find alone finds nothing on a phone and the text falls back to plain white.
        /// </summary>
        public static void MakeFaceMaterial()
        {
            const string path = "Assets/_Game28/Resources/Materials/MenuFaceText.mat";
            Directory.CreateDirectory("Assets/_Game28/Resources/Materials");
            var shader = Shader.Find("TextMeshPro/Distance Field");
            if (shader == null) { Debug.LogError("[Game28] TextMeshPro/Distance Field was not found; import TMP Essential Resources."); return; }
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader) { name = "MenuFaceText" };
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.shader = shader;
            mat.EnableKeyword(TMPro.ShaderUtilities.Keyword_Outline);
            mat.SetFloat(TMPro.ShaderUtilities.ID_OutlineWidth, 0f);
            EditorUtility.SetDirty(mat);
            AssetDatabase.SaveAssets();
        }

        static TMPro.TMP_FontAsset MakeFont(string name)
        {
            string outPath = FontOut + "/" + name + " SDF.asset";
            var existing = AssetDatabase.LoadAssetAtPath<TMPro.TMP_FontAsset>(outPath);
            if (existing != null) return existing;

            var font = AssetDatabase.LoadAssetAtPath<Font>(FontSrc + "/" + name + ".ttf");
            if (font == null) { Debug.LogWarning("[Game28] Missing font file " + name + ".ttf"); return null; }

            var fa = TMPro.TMP_FontAsset.CreateFontAsset(font, 90, 9, UnityEngine.TextCore.LowLevel.GlyphRenderMode.SDFAA, 1024, 1024,
                TMPro.AtlasPopulationMode.Dynamic, true);
            fa.name = name + " SDF";
            AssetDatabase.CreateAsset(fa, outPath);
            fa.atlasTexture.name = name + " Atlas";
            fa.material.name = name + " Material";
            AssetDatabase.AddObjectToAsset(fa.atlasTexture, fa);
            AssetDatabase.AddObjectToAsset(fa.material, fa);

            // pre-fill the glyphs the game uses so the atlas is already baked on first launch
            var chars = new System.Text.StringBuilder();
            for (int c = 32; c < 127; c++) chars.Append((char)c);
            chars.Append("·—–×−…’“”éÉ");
            fa.TryAddCharacters(chars.ToString(), out _);
            fa.fallbackFontAssetTable = new List<TMPro.TMP_FontAsset> { TMPro.TMP_Settings.defaultFontAsset };
            EditorUtility.SetDirty(fa);
            Debug.Log("[Game28] Created font asset " + outPath);
            return fa;
        }

        // ------------------------------------------------------------------ library

        static Sprite LoadSprite(string path)
        {
            var s = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (s != null) return s;
            return AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().FirstOrDefault();
        }

        static void BuildArtLibrary()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(LibraryPath));
            var lib = AssetDatabase.LoadAssetAtPath<ArtLibrary>(LibraryPath);
            if (lib == null)
            {
                lib = ScriptableObject.CreateInstance<ArtLibrary>();
                AssetDatabase.CreateAsset(lib, LibraryPath);
            }
            lib.entries = new List<ArtLibrary.Entry>();
            int missing = 0;
            foreach (var guid in AssetDatabase.FindAssets("", new[] { ArtRoot }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                string ext = Path.GetExtension(path).ToLowerInvariant();
                if (ext != ".svg" && ext != ".png") continue;
                var sprite = LoadSprite(path);
                string key = Path.GetFileNameWithoutExtension(path);
                if (sprite == null)
                {
                    missing++;
                    var types = AssetDatabase.LoadAllAssetsAtPath(path).Select(a => a == null ? "null" : a.GetType().Name);
                    Debug.LogWarning("[Game28] No Sprite for " + path + ". Sub-assets: " + string.Join(", ", types));
                    continue;
                }
                lib.entries.Add(new ArtLibrary.Entry { key = key, sprite = sprite });
            }
            EditorUtility.SetDirty(lib);
            Debug.Log("[Game28] Art library: " + lib.entries.Count + " sprites, " + missing + " missing.");
        }

        // -------------------------------------------------------------------- scene

        static void BuildScene()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var camGo = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
            camGo.tag = "MainCamera";
            var cam = camGo.GetComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Theme.Felt3;
            cam.orthographic = true;

            new GameObject("Bootstrap", typeof(Bootstrap));

            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        }

        // ------------------------------------------------------------------ settings

        static void ConfigurePlayerSettings()
        {
            PlayerSettings.productName = "Bid Royale 28";
            PlayerSettings.companyName = "Game28";
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
            PlayerSettings.allowedAutorotateToPortrait = true;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = false;
            PlayerSettings.allowedAutorotateToLandscapeRight = false;
            PlayerSettings.runInBackground = false;

            Try(() => PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "com.game28.cards"));
            Try(() => PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.iOS, "com.game28.cards"));
            Try(() => PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP));
            Try(() => PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64);
            Try(() => PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26);
        }

        static void Try(Action a)
        {
            try { a(); }
            catch (Exception e) { Debug.LogWarning("[Game28] Setting skipped: " + e.Message); }
        }
    }
}
