using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine;
using System.Reflection;

namespace CustomRoomTextures
{
    [BepInPlugin("denyscrasav4ik.thedumbfactory.customroomtextures", "Custom Room Textures", "1.1.0")]
    [BepInDependency("mtm101.rulerp.bbplus.baldidevapi", BepInDependency.DependencyFlags.SoftDependency)]
    public class TexturePlugin : BaseUnityPlugin
    {
        public static ConfigEntry<bool> enableRoom = default!;

        private void Awake()
        {
            enableRoom = Config.Bind("General", "EnableRoom", false, "Enable individual room texture changes");
            new Harmony("denyscrasav4ik.thedumbfactory.customroomtextures").PatchAll();
        }

        public static void ApplyChanges()
        {
            string basePath = Path.Combine(Application.streamingAssetsPath, "Modded", "denyscrasav4ik.thedumbfactory.customroomtextures");

            LevelObject[] allLevels = Resources.FindObjectsOfTypeAll<LevelObject>();

            foreach (LevelObject level in allLevels)
            {
                string levelTypeName = level.type.ToString();
                string levelPath = Path.Combine(basePath, levelTypeName);

                string hallPath = Path.Combine(levelPath, "Halls");

                ProcessTextureArray(ref level.hallCeilingTexs, Path.Combine(hallPath, "Ceilings"), level);
                ProcessTextureArray(ref level.hallWallTexs, Path.Combine(hallPath, "Walls"), level);
                ProcessTextureArray(ref level.hallFloorTexs, Path.Combine(hallPath, "Floors"), level);

                if (level.roomGroup != null)
                {
                    string roomsBasePath = Path.Combine(levelPath, "Rooms");
                    foreach (RoomGroup roomGroup in level.roomGroup)
                    {
                        string rgPath = Path.Combine(roomsBasePath, roomGroup.name);
                        ProcessTextureArray(ref roomGroup.ceilingTexture, Path.Combine(rgPath, "Ceilings"), level);
                        ProcessTextureArray(ref roomGroup.wallTexture, Path.Combine(rgPath, "Walls"), level);
                        ProcessTextureArray(ref roomGroup.floorTexture, Path.Combine(rgPath, "Floors"), level);
                    }
                }
            }

            if (!enableRoom.Value) return;
            RoomAsset[] allRoomAssets = Resources.FindObjectsOfTypeAll<RoomAsset>();
            string categoryRoomsBasePath = Path.Combine(basePath, "Individual Rooms");

            foreach (RoomAsset roomAsset in allRoomAssets)
            {

                string categoryPath = Path.Combine(categoryRoomsBasePath, roomAsset.name.ToString());

                ProcessSingleTexture(ref roomAsset.ceilTex, Path.Combine(categoryPath, "Ceilings"));
                ProcessSingleTexture(ref roomAsset.wallTex, Path.Combine(categoryPath, "Walls"));
                ProcessSingleTexture(ref roomAsset.florTex, Path.Combine(categoryPath, "Floors"));
            }
        }

        private static void ParseFilename(string fileNameWithoutExt, out string name, out int weight, out List<string> floors)
        {
            name = fileNameWithoutExt;
            weight = 100;
            floors = new List<string>();

            int bangIndex = fileNameWithoutExt.IndexOf('!');

            if (bangIndex != -1)
            {
                name = fileNameWithoutExt.Substring(0, bangIndex);
                string rest = fileNameWithoutExt.Substring(bangIndex + 1);
                string[] underscoreSplit = rest.Split(new[] { '_' });

                if (int.TryParse(underscoreSplit[0], out int parsedWeight))
                {
                    weight = parsedWeight;
                }

                for (int i = 1; i < underscoreSplit.Length; i++)
                {
                    floors.Add(underscoreSplit[i]);
                }
            }
            else
            {
                string[] underscoreSplit = fileNameWithoutExt.Split(new[] { '_' });
                name = underscoreSplit[0];

                for (int i = 1; i < underscoreSplit.Length; i++)
                {
                    floors.Add(underscoreSplit[i]);
                }
            }
        }

        private static bool IsFloorAllowed(List<string> allowedFloors, LevelObject level)
        {
            if (allowedFloors.Count == 0) return true;

            if (allowedFloors.Contains(level.type.ToString())) return true;
            if (allowedFloors.Contains(level.name)) return true;

            SceneObject[] allScenes = Resources.FindObjectsOfTypeAll<SceneObject>();
            foreach (SceneObject scene in allScenes)
            {
                if (scene.levelObject == level)
                {
                    if (allowedFloors.Contains(scene.levelTitle)) return true;
                    if (allowedFloors.Contains(scene.nameKey)) return true;
                }
            }

            return false;
        }

        private static void ProcessTextureArray(ref WeightedTexture2D[] array, string folderPath, LevelObject level)
        {
            if (!Directory.Exists(folderPath))
            {
                Directory.CreateDirectory(folderPath);
                return;
            }

            List<WeightedTexture2D> newTextureList = new List<WeightedTexture2D>(array ?? new WeightedTexture2D[0]);

            string[] customFiles = Directory.GetFiles(folderPath, "*.png");
            foreach (string file in customFiles)
            {
                string fileName = Path.GetFileNameWithoutExtension(file);
                ParseFilename(fileName, out string name, out int weight, out List<string> floors);

                if (!IsFloorAllowed(floors, level))
                {
                    continue;
                }

                byte[] fileData = File.ReadAllBytes(file);

                Texture2D customTex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                customTex.LoadImage(fileData);

                if (customTex.width != 256 || customTex.height != 256)
                {
                    Debug.LogWarning($"[Custom Room Textures] Rejected {file}: Dimensions are {customTex.width}x{customTex.height}. Expected 256x256.");
                    UnityEngine.Object.Destroy(customTex);
                    continue;
                }

                customTex.filterMode = FilterMode.Point;
                customTex.name = name;

                WeightedTexture2D weightedTex = new WeightedTexture2D();
                weightedTex.selection = customTex;
                weightedTex.weight = weight;

                newTextureList.Add(weightedTex);
            }

            array = newTextureList.ToArray();
        }

        private static void ProcessSingleTexture(ref Texture2D tex, string folderPath)
        {
            if (!Directory.Exists(folderPath))
            {
                Directory.CreateDirectory(folderPath);
                return;
            }

            string[] customFiles = Directory.GetFiles(folderPath, "*.png");

            if (customFiles.Length > 0)
            {
                List<Tuple<string, string, int>> validFiles = new List<Tuple<string, string, int>>();
                int totalWeight = 0;

                foreach (string file in customFiles)
                {
                    string fileName = Path.GetFileNameWithoutExtension(file);
                    ParseFilename(fileName, out string name, out int weight, out List<string> floors);

                    validFiles.Add(new Tuple<string, string, int>(file, name, weight));
                    totalWeight += weight;
                }

                if (totalWeight <= 0) return;

                int randomValue = UnityEngine.Random.Range(0, totalWeight);
                string selectedFile = validFiles[0].Item1;
                string finalName = validFiles[0].Item2;

                foreach (var fileData in validFiles)
                {
                    if (randomValue < fileData.Item3)
                    {
                        selectedFile = fileData.Item1;
                        finalName = fileData.Item2;
                        break;
                    }
                    randomValue -= fileData.Item3;
                }

                byte[] fileDataBytes = File.ReadAllBytes(selectedFile);

                Texture2D customTex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                customTex.LoadImage(fileDataBytes);

                if (customTex.width != 256 || customTex.height != 256)
                {
                    Debug.LogWarning($"[Custom Room Textures] Rejected {selectedFile}: Dimensions are {customTex.width}x{customTex.height}. Expected 256x256.");
                    UnityEngine.Object.Destroy(customTex);
                    return;
                }

                customTex.filterMode = FilterMode.Point;
                customTex.name = finalName;

                tex = customTex;
            }
        }
    }

    [HarmonyPatch(typeof(NameManager), "Update")]
    internal static class NameManagerPatch
    {
        private static bool changesDone = false;

        private static bool isApiChecked = false;
        private static bool hasApi = false;
        private static FieldInfo cachedDoneLoadingField = default!;

        [HarmonyPrefix]
        private static bool Prefix()
        {
            if (changesDone) return true;

            if (!IsDevApiDoneLoading())
            {
                return true;
            }

            TexturePlugin.ApplyChanges();
            changesDone = true;
            return true;
        }

        private static bool IsDevApiDoneLoading()
        {
            if (!isApiChecked)
            {
                hasApi = BepInEx.Bootstrap.Chainloader.PluginInfos.ContainsKey("mtm101.rulerp.bbplus.baldidevapi");
                if (hasApi)
                {
                    foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
                    {
                        Type t = assembly.GetType("MTM101BaldAPI.ModLoadingScreenManager");
                        if (t != null)
                        {
                            cachedDoneLoadingField = t.GetField("doneLoading", BindingFlags.Public | BindingFlags.Static);
                            break;
                        }
                    }
                }
                isApiChecked = true;
            }
            if (!hasApi || cachedDoneLoadingField == null)
                return true;
            return (bool)cachedDoneLoadingField.GetValue(null);
        }
    }
}
