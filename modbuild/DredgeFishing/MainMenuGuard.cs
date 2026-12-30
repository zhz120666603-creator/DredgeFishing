using System;
using HarmonyLib;
using UnityEngine;

namespace DredgeFishing
{
    // v3.11.23：修复偶发「主菜单读档点击无反应 / 进不去存档」。
    // 现场日志：MainMenuUIController.Awake 里 NewGameData.HardReset() 的第一行
    //   Destroy(Instance.gameObject)
    // 在 NewGameData 单例尚未建立时抛 NullReferenceException，Awake 中断导致
    // MainMenuUIController.Instance 一直为 null；随后 LoadGameUI.LoadSlot 调
    //   MainMenuUIController.Instance.StartNewGameClick()
    // 再次空引用，玩家就进不去任何存档。
    // 这里只在 Awake 之前发现单例缺失时补建一个 NewGameData，让原版 HardReset 正常执行。
    [HarmonyPatch(typeof(MainMenuUIController), "Awake")]
    internal static class MainMenuNewGameDataGuardPatch
    {
        private static void Prefix()
        {
            try
            {
                if (NewGameData.Instance != null) return;
                GameObject go = new GameObject("NewSingleton");
                NewGameData data = go.AddComponent<NewGameData>();
                UnityEngine.Object.DontDestroyOnLoad(go);
                data.isInMainMenu = true;
                Debug.LogWarning("[DredgeFishing] NewGameData 单例在主菜单初始化前缺失，已预先重建，避免 MainMenuUIController.Awake 空引用导致无法读档。");
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] 预建 NewGameData 失败：" + e);
            }
        }
    }
}