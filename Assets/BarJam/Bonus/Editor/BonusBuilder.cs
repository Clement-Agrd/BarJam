using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using BarJam.Characters;

namespace BarJam.BonusEditor
{
    /// <summary>Builds the bonus waiter prefab, the minigun, the HUD texts and the scene objects. Menu: BarJam / Build Bonus.</summary>
    public static class BonusBuilder
    {
        const string Dir = "Assets/BarJam/Bonus";
        const string PlayerPrefab = "Assets/BarJam/Player/BarPlayer.prefab";

        [MenuItem("BarJam/Build Bonus")]
        public static void Build()
        {
            var burst = Material("Burst", "Universal Render Pipeline/Particles/Unlit");
            var pickup = BuildPickupPrefab();
            BuildPlayer();
            var waiter = BuildWaiterPrefab();
            BuildScene(waiter, pickup, burst);
            AssetDatabase.SaveAssets();
        }

        // ------------------------------------------------------------------ assets

        static Material Material(string name, string shader)
        {
            string path = Dir + "/" + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find(shader)); AssetDatabase.CreateAsset(m, path); }
            m.shader = Shader.Find(shader);
            m.SetColor("_BaseColor", Color.white);
            EditorUtility.SetDirty(m);
            return m;
        }

        static GameObject BuildPickupPrefab()
        {
            var root = new GameObject("Minigun_Pickup");
            var model = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Arts/Minigun.fbx"), root.transform);
            model.transform.localScale = Vector3.one * 0.2f;
            foreach (var c in model.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
            var l = new GameObject("Glow").AddComponent<Light>();
            l.transform.SetParent(root.transform, false);
            l.transform.localPosition = Vector3.up * 0.3f;
            l.type = LightType.Point; l.color = new Color(1f, 0.55f, 0.25f); l.range = 5f; l.intensity = 2.5f; l.shadows = LightShadows.None;
            string path = Dir + "/Minigun_Pickup.prefab";
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            return prefab;
        }

        // ------------------------------------------------------------------ player: minigun weapon and HUD texts

        static void BuildPlayer()
        {
            var root = PrefabUtility.LoadPrefabContents(PlayerPrefab);
            try
            {
                var weapons = root.GetComponentInChildren<BarWeapons>(true);
                var so = new SerializedObject(weapons);
                var armes = (Transform)so.FindProperty("viewModel").objectReferenceValue;

                var old = armes.Find("Minigun");
                if (old != null) Object.DestroyImmediate(old.gameObject);
                var gun = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Arts/Minigun.fbx"), armes);
                gun.name = "Minigun";
                gun.transform.localPosition = new Vector3(-0.02f, -0.005f, -0.06f);
                gun.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
                gun.transform.localScale = Vector3.one * 0.12f;
                foreach (var c in gun.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
                var barrel = gun.transform.Find("Minigun_canon").GetComponent<MeshFilter>();
                Bounds barrelBounds = barrel.sharedMesh.bounds;
                var muzzle = new GameObject("Bouche minigun").transform;
                muzzle.SetParent(gun.transform, false);
                muzzle.position = barrel.transform.TransformPoint(new Vector3(barrelBounds.min.x, barrelBounds.center.y, barrelBounds.center.z));
                gun.SetActive(false);

                var models = so.FindProperty("models");
                int modelIndex = -1;
                for (int i = 0; i < models.arraySize; i++) if (models.GetArrayElementAtIndex(i).objectReferenceValue == null || ((GameObject)models.GetArrayElementAtIndex(i).objectReferenceValue).name == "Minigun") modelIndex = i;
                if (modelIndex < 0) { models.arraySize++; modelIndex = models.arraySize - 1; }
                models.GetArrayElementAtIndex(modelIndex).objectReferenceValue = gun;

                var list = so.FindProperty("weapons");
                int w = -1;
                for (int i = 0; i < list.arraySize; i++) if (list.GetArrayElementAtIndex(i).FindPropertyRelative("bonusOnly").boolValue) w = i;
                if (w < 0) { list.arraySize++; w = list.arraySize - 1; }
                var e = list.GetArrayElementAtIndex(w);
                e.FindPropertyRelative("name").stringValue = "Minigun";
                e.FindPropertyRelative("interval").floatValue = 0.055f;
                e.FindPropertyRelative("spread").floatValue = 2.2f;
                e.FindPropertyRelative("projectiles").intValue = 1;
                e.FindPropertyRelative("range").floatValue = 45f;
                e.FindPropertyRelative("repeatWhileHeld").boolValue = true;
                e.FindPropertyRelative("projectilePrefab").objectReferenceValue =
                    AssetDatabase.LoadAssetAtPath<GameObject>("Assets/BarJam/Player/BarProjectile.prefab").GetComponent<BarProjectile>();
                e.FindPropertyRelative("muzzle").objectReferenceValue = muzzle;
                e.FindPropertyRelative("projectileSpeed").floatValue = 220f;
                e.FindPropertyRelative("projectileScale").floatValue = 0.8f;
                e.FindPropertyRelative("aimFieldOfView").floatValue = 0f;
                e.FindPropertyRelative("damageProfile").enumValueIndex = 1;      // pistol damage
                e.FindPropertyRelative("casingModel").objectReferenceValue =
                    AssetDatabase.LoadAssetAtPath<GameObject>("Assets/BarJam/Player/Models/Minigun_douille.fbx");
                e.FindPropertyRelative("casingScale").floatValue = 0.075f;
                e.FindPropertyRelative("bonusOnly").boolValue = true;
                so.ApplyModifiedProperties();

                // HUD texts
                var hud = root.GetComponentInChildren<BarPlayerHud>(true);
                var hudT = hud.transform;
                var font = hudT.GetComponentInChildren<Text>(true).font;
                foreach (var n in new[] { "Annonce bonus", "Bonus actifs" }) { var o = hudT.Find(n); if (o != null) Object.DestroyImmediate(o.gameObject); }

                var announce = NewText("Annonce bonus", hudT, font, 24, FontStyle.Bold, TextAnchor.MiddleLeft);
                announce.rectTransform.anchorMin = announce.rectTransform.anchorMax = new Vector2(0f, 1f);
                announce.rectTransform.pivot = new Vector2(0f, 1f);
                announce.rectTransform.sizeDelta = new Vector2(290f, 28f);
                announce.rectTransform.anchoredPosition = new Vector2(262f, -16f);
                announce.gameObject.AddComponent<Outline>().effectDistance = new Vector2(1.6f, -1.6f);
                announce.gameObject.SetActive(false);

                var effects = NewText("Bonus actifs", hudT, font, 18, FontStyle.Bold, TextAnchor.UpperLeft);
                effects.rectTransform.anchorMin = effects.rectTransform.anchorMax = new Vector2(0f, 1f);
                effects.rectTransform.pivot = new Vector2(0f, 1f);
                effects.rectTransform.sizeDelta = new Vector2(290f, 76f);
                effects.rectTransform.anchoredPosition = new Vector2(262f, -53f);
                effects.color = new Color(1f, 0.85f, 0.35f);
                effects.gameObject.AddComponent<Outline>().effectDistance = new Vector2(1.5f, -1.5f);

                var bonusHud = hud.GetComponent<BonusHud>() ?? hud.gameObject.AddComponent<BonusHud>();
                var hso = new SerializedObject(bonusHud);
                hso.FindProperty("announcement").objectReferenceValue = announce;
                hso.FindProperty("effects").objectReferenceValue = effects;
                hso.ApplyModifiedProperties();

                PrefabUtility.SaveAsPrefabAsset(root, PlayerPrefab);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        static Text NewText(string name, Transform parent, Font font, int size, FontStyle style, TextAnchor anchor)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var t = go.AddComponent<Text>();
            t.font = font; t.fontSize = size; t.fontStyle = style; t.alignment = anchor;
            t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false; t.color = Color.white;
            return t;
        }

        // ------------------------------------------------------------------ the bonus waiter

        static BonusWaiter BuildWaiterPrefab()
        {
            var source = Object.FindObjectsByType<WaiterServing>(FindObjectsInactive.Exclude).First();
            var clone = Object.Instantiate(source.gameObject);
            clone.name = "BonusWaiter";
            clone.transform.position = new Vector3(0f, 0f, 0f);
            clone.transform.rotation = Quaternion.identity;
            try
            {
                // no tray, no drinks
                var tray = clone.transform.Find("right_hand").GetChild(0);
                for (int i = tray.childCount - 1; i >= 0; i--) Object.DestroyImmediate(tray.GetChild(i).gameObject);
                tray.gameObject.SetActive(false);

                var serving = clone.GetComponent<WaiterServing>();
                serving.holdServing = true;
                serving.extraObstacles = new Renderer[0];

                var target = clone.GetComponent<BarTarget>();
                var tso = new SerializedObject(target);
                tso.FindProperty("kind").enumValueIndex = (int)BarTarget.TargetKind.Bonus;
                tso.ApplyModifiedProperties();

                // the hat sits on the head
                var head = clone.transform.Find("tête") ?? clone.transform.Find("tete");
                var hat = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Arts/Chapeau .fbx"));
                hat.name = "Chapeau";
                hat.transform.SetParent(head, false);
                var headBounds = head.GetComponent<Renderer>().bounds;
                var hatRenderer = hat.GetComponentInChildren<Renderer>();
                float k = headBounds.size.x * 1.55f / hatRenderer.bounds.size.x;
                hat.transform.localScale *= k;
                foreach (var c in hat.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
                Vector3 baseWorld = new Vector3(headBounds.center.x, headBounds.max.y - headBounds.size.y * 0.32f, headBounds.center.z);
                hat.transform.position += baseWorld - new Vector3(hatRenderer.bounds.center.x, hatRenderer.bounds.min.y, hatRenderer.bounds.center.z);

                var bw = clone.AddComponent<BonusWaiter>();
                bw.shakerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Arts/shaker.prefab");
                bw.hat = hat.transform;

                var prefab = PrefabUtility.SaveAsPrefabAsset(clone, Dir + "/BonusWaiter.prefab");
                return prefab.GetComponent<BonusWaiter>();
            }
            finally { Object.DestroyImmediate(clone); }
        }

        // ------------------------------------------------------------------ scene objects

        static void BuildScene(BonusWaiter waiter, GameObject pickup, Material burst)
        {
            foreach (var n in new[] { "BonusManager", "BonusDirector", "BonusSpawn" })
            { var o = GameObject.Find(n); if (o != null) Object.DestroyImmediate(o); }

            var weapons = Object.FindAnyObjectByType<BarWeapons>();
            var run = weapons.GetComponent<BarRunState>();
            var hud = Object.FindAnyObjectByType<BonusHud>();

            var mgr = new GameObject("BonusManager").AddComponent<BonusManager>();
            var mso = new SerializedObject(mgr);
            mso.FindProperty("run").objectReferenceValue = run;
            mso.FindProperty("weapons").objectReferenceValue = weapons;
            mso.FindProperty("hud").objectReferenceValue = hud;
            mso.FindProperty("minigunPrefab").objectReferenceValue = pickup;
            mso.FindProperty("hourglassPrefab").objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Arts/sablier.fbx");
            mso.FindProperty("fxMaterial").objectReferenceValue = burst;
            mso.ApplyModifiedProperties();

            var spawn = new GameObject("BonusSpawn").transform;
            spawn.position = new Vector3(-2.5f, 0f, -3.5f);

            var dir = new GameObject("BonusDirector").AddComponent<BonusDirector>();
            var dso = new SerializedObject(dir);
            dso.FindProperty("waiterPrefab").objectReferenceValue = waiter;
            dso.FindProperty("manager").objectReferenceValue = mgr;
            dso.FindProperty("template").objectReferenceValue = Object.FindObjectsByType<WaiterServing>(FindObjectsInactive.Exclude).First();
            dso.FindProperty("spawnPoint").objectReferenceValue = spawn;
            dso.FindProperty("run").objectReferenceValue = run;
            dso.ApplyModifiedProperties();

            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
        }
    }
}
