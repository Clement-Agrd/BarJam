using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using BarJam.Characters;

namespace BarJam.WaiterModeEditor
{
    /// <summary>Menu BarJam/Build Waiter Mode: creates the mode manager and the button in the open scene.</summary>
    public static class WaiterModeBuilder
    {
        private const string ButtonPath = "Assets/Arts/easter_egg_button .fbx";

        [MenuItem("BarJam/Build Waiter Mode")]
        public static void Build()
        {
            var old = Object.FindAnyObjectByType<WaiterModeManager>();
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var oldButton = GameObject.Find("EasterEggButton");
            if (oldButton != null) Object.DestroyImmediate(oldButton);

            var player = Object.FindAnyObjectByType<BarPlayerController>();
            var weapons = Object.FindAnyObjectByType<BarWeapons>();
            var run = Object.FindAnyObjectByType<BarRunState>();
            var effects = Object.FindAnyObjectByType<BonusManager>();
            var director = Object.FindAnyObjectByType<BonusDirector>();
            var template = Object.FindAnyObjectByType<WaiterServing>();

            var root = new GameObject("WaiterMode");
            var waiterPlayer = root.AddComponent<WaiterPlayer>();
            var manager = root.AddComponent<WaiterModeManager>();

            var tray = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Arts/plateau_serveur.prefab");
            var marker = AssetDatabase.LoadAssetAtPath<Material>("Assets/BarJam/Bonus/Burst.mat");
            var drinks = new System.Collections.Generic.List<GameObject>();
            foreach (var d in template.drinkPrefabs)
                if (d != null && (d.name.StartsWith("Drink_") && d.name != "Drink_Eau")) drinks.Add(d);

            var so = new SerializedObject(waiterPlayer);
            so.FindProperty("weapons").objectReferenceValue = weapons;
            so.FindProperty("run").objectReferenceValue = run;
            so.FindProperty("trayPrefab").objectReferenceValue = tray;
            so.FindProperty("markerMaterial").objectReferenceValue = marker;
            var list = so.FindProperty("drinkPrefabs");
            so.FindProperty("barrelPrefab").objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/BarJam/Drinks/Barrel_Biere.prefab");
            so.FindProperty("boardPrefab").objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/BarJam/Drinks/planche_a_shot.prefab");
            list.arraySize = drinks.Count;
            for (int i = 0; i < drinks.Count; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = drinks[i];
            so.ApplyModifiedPropertiesWithoutUndo();

            var buttonModel = AssetDatabase.LoadAssetAtPath<GameObject>(ButtonPath);
            var so2 = new SerializedObject(manager);
            so2.FindProperty("player").objectReferenceValue = player;
            so2.FindProperty("weapons").objectReferenceValue = weapons;
            so2.FindProperty("run").objectReferenceValue = run;
            so2.FindProperty("effects").objectReferenceValue = effects;
            so2.FindProperty("waiterPlayer").objectReferenceValue = waiterPlayer;
            so2.FindProperty("bonusDirector").objectReferenceValue = director;
            so2.FindProperty("saboteurPrefab").objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/BarJam/Bonus/BonusWaiter.prefab");
            so2.FindProperty("buttonPrefab").objectReferenceValue = buttonModel;
            so2.ApplyModifiedPropertiesWithoutUndo();

            // the button the player shoots: the one already placed in the scene, otherwise a new one next to the player
            GameObject button = null;
            foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include))
                if (t.parent == null && t.name.StartsWith("easter_egg_button")) { button = t.gameObject; break; }
            if (button == null)
            {
                button = (GameObject)PrefabUtility.InstantiatePrefab(buttonModel);
                button.name = "EasterEggButton";
                Vector3 p = player.transform.position;
                button.transform.position = p + player.transform.forward * 1.6f + player.transform.right * 1.2f + Vector3.up * 1.1f;
                button.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);
                button.transform.localScale = Vector3.one * 2.5f;
            }
            manager.SetupButton(button);

            EditorSceneManager.MarkSceneDirty(root.scene);
            Selection.activeGameObject = root;
        }
    }
}
