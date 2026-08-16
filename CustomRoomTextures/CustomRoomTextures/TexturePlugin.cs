using BepInEx;
using HarmonyLib;
using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine;
using System.Reflection;

namespace CustomRoomTextures
{
    [BepInPlugin("denyscrasav4ik.thedumbfactory.customroomtextures", "Custom Room Textures", "1.0.0")]
    [BepInDependency("mtm101.rulerp.bbplus.baldidevapi", BepInDependency.DependencyFlags.SoftDependency)]
    public class TexturePlugin : BaseUnityPlugin
    {
        private void Awake()
        {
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
                ProcessTextureArray(ref level.hallCeilingTexs, Path.Combine(hallPath, "Ceilings"));
                ProcessTextureArray(ref level.hallWallTexs, Path.Combine(hallPath, "Walls"));
                ProcessTextureArray(ref level.hallFloorTexs, Path.Combine(hallPath, "Floors"));

                if (level.roomGroup != null)
                {
                    string roomsBasePath = Path.Combine(levelPath, "Rooms");
                    foreach (RoomGroup roomGroup in level.roomGroup)
                    {
                        string rgPath = Path.Combine(roomsBasePath, roomGroup.name);
                        ProcessTextureArray(ref roomGroup.ceilingTexture, Path.Combine(rgPath, "Ceilings"));
                        ProcessTextureArray(ref roomGroup.wallTexture, Path.Combine(rgPath, "Walls"));
                        ProcessTextureArray(ref roomGroup.floorTexture, Path.Combine(rgPath, "Floors"));
                    }
                }
            }

            RoomAsset[] allRoomAssets = Resources.FindObjectsOfTypeAll<RoomAsset>();
            string categoryRoomsBasePath = Path.Combine(basePath, "Individual Rooms (most of the time, don't use)");

            foreach (RoomAsset roomAsset in allRoomAssets)
            {
                string categoryPath = Path.Combine(categoryRoomsBasePath, roomAsset.name.ToString());

                ProcessSingleTexture(ref roomAsset.ceilTex, Path.Combine(categoryPath, "Ceilings"));
                ProcessSingleTexture(ref roomAsset.wallTex, Path.Combine(categoryPath, "Walls"));
                ProcessSingleTexture(ref roomAsset.florTex, Path.Combine(categoryPath, "Floors"));
            }
        }

        private static void ProcessTextureArray(ref WeightedTexture2D[] array, string folderPath)
        {
            if (!Directory.Exists(folderPath))
            {
                Directory.CreateDirectory(folderPath);
            }

            List<WeightedTexture2D> newTextureList = new List<WeightedTexture2D>(array ?? new WeightedTexture2D[0]);

            string[] customFiles = Directory.GetFiles(folderPath, "*.png");
            foreach (string file in customFiles)
            {
                byte[] fileData = File.ReadAllBytes(file);

                Texture2D customTex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                customTex.LoadImage(fileData);

                if (customTex.width != 256 || customTex.height != 256)
                {
                    Debug.LogWarning($"[Custom Room Textures] Rejected {file}: Dimensions are {customTex.width}x{customTex.height}. Expected 256x256.");
                    Destroy(customTex);
                    continue;
                }

                customTex.filterMode = FilterMode.Point;
                customTex.name = Path.GetFileNameWithoutExtension(file);

                WeightedTexture2D weightedTex = new WeightedTexture2D();
                weightedTex.selection = customTex;
                newTextureList.Add(weightedTex);
            }

            foreach (WeightedTexture2D wt in newTextureList)
            {
                if (wt != null)
                {
                    wt.weight = 100;
                }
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
                int randomIndex = UnityEngine.Random.Range(0, customFiles.Length);
                string file = customFiles[randomIndex];

                byte[] fileData = File.ReadAllBytes(file);

                Texture2D customTex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                customTex.LoadImage(fileData);

                if (customTex.width != 256 || customTex.height != 256)
                {
                    Debug.LogWarning($"[Custom Room Textures] Rejected {file}: Dimensions are {customTex.width}x{customTex.height}. Expected 256x256.");
                    Destroy(customTex);
                    return;
                }

                customTex.filterMode = FilterMode.Point;
                customTex.name = Path.GetFileNameWithoutExtension(file);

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
