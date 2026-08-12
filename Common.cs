using System;
using System.Collections.Generic;
using Terraria;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;

namespace KiSpaceDamageCalc;

public static class Common
{
    public static class KiNetmodeID
    {
        public const int SinglePlayer = 0;
        public const int MultiplayerClient = 1;
        public const int Server = 2;
        public const int MultiplayerMode = 3;
        public const int Any = 4;
    }
    public static Mod ThisMod => ModLoader.GetMod("KiSpaceDamageCalc");
    public static bool PlayerInBossBattle()
    {
        foreach (NPC npc in Main.npc) {
            if (npc.active && (npc.boss || npc.type == NPCID.EaterofWorldsHead || npc.type == NPCID.EaterofWorldsBody || npc.type == NPCID.EaterofWorldsTail)) {
                return true;
            }
        }
        return false;
    }

    public static string GetKiSpaceDamageCalcText(string key, params object[] args) => Language.GetTextValue($"Mods.KiSpaceDamageCalc.{key}", args);

    /// <summary>
    /// 当前是否为"联机客户端"角色：纯客户端（netMode==1），或主机联机的主机（netMode==2 但非专用服务器）。
    /// 这两种角色都通过 DamageCalcClient 在本地记录自己造成的伤害。
    /// 原代码漏掉了主机联机分支：netMode==2 时既不进客户端分支也不进单机分支，
    /// 主机自己的伤害在联机时永远不会被统计。
    /// </summary>
    private static bool IsClientSide()
    {
        int mode = (int)Main.netMode;
        return mode == KiNetmodeID.MultiplayerClient || (mode == KiNetmodeID.Server && !Main.dedServ);
    }

    public static void AddDamage(int damage, Projectile proj)
    {
        // 原代码用 Main.netMode.Equals(KiNetmodeID.Xxx) 比较，当 netMode 是枚举类型时
        // 永远返回 false，统计会整体失效；统一转 int 比较。
        if (IsClientSide())
        {
            DamageCalcClient.AddDamage(damage, proj);
        }
        else if ((int)Main.netMode == KiNetmodeID.SinglePlayer)
        {
            DamageCalcSinglePlayer.AddDamage(damage, proj);
        }
    }

    public static void AddDamage(int damage, Item item)
    {
        if (IsClientSide())
        {
            DamageCalcClient.AddDamage(damage, item);
        }
        else if ((int)Main.netMode == KiNetmodeID.SinglePlayer)
        {
            DamageCalcSinglePlayer.AddDamage(damage, item);
        }
    }

    public static void AddHitTakenCount()
    {
        if (IsClientSide())
        {
            DamageCalcClient.AddHitTakenCount();
        }
        else if ((int)Main.netMode == KiNetmodeID.SinglePlayer)
        {
            DamageCalcSinglePlayer.AddHitTakenCount();
        }
    }

    public static string FormatBattleTime(TimeSpan duration)
    {
        int hours = duration.Hours;
        int minutes = duration.Minutes;
        int seconds = duration.Seconds;

        string language = LanguageManager.Instance.ActiveCulture.Name;
        bool isChinese = language.StartsWith("zh");

        if (isChinese)
        {
            List<string> parts = new List<string>();
            if (hours > 0)
                parts.Add($"{hours}小时");
            if (minutes > 0 || (hours > 0 && seconds > 0))
                parts.Add($"{minutes}分");
            if (seconds > 0 || parts.Count == 0)
                parts.Add($"{seconds}秒");
                
            return string.Join("", parts);
        }
        else
        {
            List<string> parts = new List<string>();
            if (hours > 0)
                parts.Add($"{hours}h");
            if (minutes > 0 || (hours > 0 && seconds > 0))
                parts.Add($"{minutes}min");
            if (seconds > 0 || parts.Count == 0)
                parts.Add($"{seconds}s");
                
            return string.Join("", parts);
        }
    }

    public static int GetDisplayLength(string text)
    {
        int length = 0;
        foreach (char c in text)
        {
            // 根据Unicode范围判断是否是全角字符
            // CJK统一汉字、全角标点符号等
            if ((c >= 0x4E00 && c <= 0x9FFF) ||   // CJK统一汉字
                (c >= 0x3000 && c <= 0x303F) ||   // CJK标点符号
                (c >= 0xFF00 && c <= 0xFFEF))     // 全角ASCII、全角标点
            {
                length += 2;
            }
            else
            {
                length += 1;
            }
        }
        return length;
    }

    public static string PadRightWidth(string text, int width)
    {
        int currentWidth = GetDisplayLength(text);
        return text + new string(' ', width - currentWidth);
    }
}
