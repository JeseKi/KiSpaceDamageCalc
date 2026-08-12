using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using KiSpaceDamageCalc.Systems;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Localization;
using Terraria.ModLoader;
using static KiSpaceDamageCalc.Common;
using static KiSpaceDamageCalc.KiSpaceDamageCalc;

namespace KiSpaceDamageCalc;

#region 服务端伤害统计
public static class DamageCalcServer{
    public static int AllPlayersTotalDamage = 0;
    public static bool started = false;
    public static DateTime StartTime;
    public static TimeSpan battleDuration;
    public static int EndTime = 0;
    /// <summary>
    /// 结算等待上限（tick）。原来是 60 tick（约 1 秒），网络稍一抖动就等不到客户端数据、
    /// 直接打印缺失的统计。改为 600 tick（约 10 秒）兜底；数据到齐时会立刻结算，不会让玩家多等。
    /// </summary>
    public const int MAX_WAIT_TIME = 600;
    public static bool InReseting = false;
    public static string CurrentLanguage;
    public static List<string> PlayerCurrentLanguages = new List<string>();
    public static Dictionary<string, int> PlayerToHitTakenCounts = new Dictionary<string, int>();
    /// <summary>
    /// 各玩家造成的总伤害
    /// </summary>
    public static Dictionary<string, int> PlayerToTotalDamage = new Dictionary<string, int>();
    /// <summary>
    /// 造成过伤害的玩家
    /// </summary>
    public static List<string> PlayersDamaged = new List<string>();
    /// <summary>
    /// 各玩家造成了伤害后，结束战斗时是否收到了该玩家的全部伤害数据
    /// </summary>
    public static List<string> PlayersAllDamageDataReceived = new List<string>();
    /// <summary>
    /// 各玩家造成的伤害具体信息
    /// </summary>
    public static Dictionary<string, Dictionary<string, int>> PlayerToDamagesourceDamages = new Dictionary<string, Dictionary<string, int>>();
    public static void Start(){
        // 原来要求 Main.dedServ（专用服务器），主机联机（netMode==2 但 dedServ==false）时
        // 服务端统计完全不启动，整个多人模式都没数据。
        if (started || (int)Main.netMode != KiNetmodeID.Server)
            return;

        started = true;
        StartTime = DateTime.Now;
        SendStartToClient();
    }

    public static void StartReset()
    {
        if (InReseting || (int)Main.netMode != KiNetmodeID.Server) return; 
        battleDuration = DateTime.Now - StartTime;

        InReseting = true;
        EndTime = MainSystem.ServerTick;
        SendEndToClient();
    }

    public static void UpdateReset()
    {
        if (!InReseting || (int)Main.netMode != KiNetmodeID.Server) return;

        if (NeedBroadcast())
        {
            InReseting = false;
            
            Reset();
        }
    }

    public static void Reset(){

        foreach (int totalDamage in PlayerToTotalDamage.Values)
        {
            AllPlayersTotalDamage += totalDamage;
        }

        DisplayDamageStatistics();
        
        AllPlayersTotalDamage = 0;
        StartTime = DateTime.Now;
        EndTime = 0;
        battleDuration = TimeSpan.Zero;
        started = false;
        PlayerCurrentLanguages.Clear();
        PlayerToHitTakenCounts.Clear();
        
        PlayerToTotalDamage.Clear();

        PlayersDamaged.Clear();
        PlayersAllDamageDataReceived.Clear();
        PlayerToDamagesourceDamages.Clear();
    }

    public static bool NeedBroadcast(){
        if (MainSystem.ServerTick - EndTime > MAX_WAIT_TIME) return true;
        
        if (PlayersDamaged.FindIndex(p => !PlayersAllDamageDataReceived.Contains(p)) != -1) return false;
        return true;
    }

    private static Color GetPlayerRankColor(int rank, int totalPlayers)
    {
        if (rank == 0) return Color.Red;
        if (rank == 1) return Color.Yellow;
        if (rank == 2) return Color.Green;
        
        float progress = (rank - 3) / (float)(totalPlayers - 3);
        return Color.Lerp(Color.Green, Color.White, progress);
    }

    private static void DisplayDamageStatistics()
    {
        var playerTotalDamages = PlayerToTotalDamage
            .OrderByDescending(p => p.Value)
            .ToList();
        
        if (!playerTotalDamages.Any()) return;

        string language = DecideLanguage();
        if (language != LanguageManager.Instance.ActiveCulture.Name)
            LanguageManager.Instance.SetLanguage(language);
        
        KiLogger.LogOnMutiMode($"========== {GetKiSpaceDamageCalcText("DamageStatistics")} ==========",Color.Purple, logCodePosition: false, logServerTick: false, logPlatform: false);
        KiLogger.LogOnMutiMode($"{GetKiSpaceDamageCalcText("TotalTeamDamage")}: {AllPlayersTotalDamage}", Color.Purple, logCodePosition: false, logServerTick: false, logPlatform: false);
        KiLogger.LogOnMutiMode($"{GetKiSpaceDamageCalcText("TimeText")}: {FormatBattleTime(battleDuration)}", Color.Purple, logCodePosition: false, logServerTick: false, logPlatform: false);
        // 战斗时间过短时 TotalSeconds 接近 0，直接相除会得到无效 DPS，兜底为至少 1 秒
        double seconds = Math.Max(1.0, battleDuration.TotalSeconds);
        KiLogger.LogOnMutiMode($"{GetKiSpaceDamageCalcText("TeamAverageDPS")}: {(int)(AllPlayersTotalDamage / seconds)}", Color.Purple, logCodePosition: false, logServerTick: false, logPlatform: false);
        
        for (int i = 0; i < playerTotalDamages.Count; i++)
        {
            var player = playerTotalDamages[i];
            float damagePercentage = (float)player.Value / AllPlayersTotalDamage * 100;
            Color rankColor = GetPlayerRankColor(i, playerTotalDamages.Count);
            
            string playerRank = $"{player.Key}: {player.Value} | {damagePercentage:F1}%";
            KiLogger.LogOnMutiMode(playerRank, color: rankColor, logCodePosition: false, logServerTick: false, logPlatform: false);
            KiLogger.LogOnMutiMode($"{GetKiSpaceDamageCalcText("PlayerAverageDPS", player.Key)}: {(int)(player.Value / seconds)}", rankColor, logCodePosition: false, logServerTick: false, logPlatform: false);
            KiLogger.LogOnMutiMode($"{GetKiSpaceDamageCalcText("PlayerHitTakenCount", player.Key)}: {PlayerToHitTakenCounts[player.Key]}", rankColor, logCodePosition: false, logServerTick: false, logPlatform: false);
            
            if (PlayerToDamagesourceDamages.TryGetValue(player.Key, out var itemDamages))
            {
                var sortedDamages = itemDamages
                    .OrderByDescending(x => x.Value)
                    .ToList();
                    
                if (!sortedDamages.Any())
                {
                    continue;
                }

                int maxNameWidth = sortedDamages.Max(x => GetDisplayLength(x.Key));
                    int maxDamageLength = sortedDamages.Max(x => x.Value.ToString().Length);

                    for (int j = 0; j < sortedDamages.Count; j++)
                    {
                        var item = sortedDamages[j];
                        float itemPercentage = (float)item.Value / player.Value * 100;
                        string rank = $"#{j + 1}".PadRight(3);
                        string name = PadRightWidth(item.Key, maxNameWidth);
                        string damage = item.Value.ToString().PadLeft(maxDamageLength);
                        
                        KiLogger.LogOnMutiMode(
                            $"{rank} {name}: {damage} | {itemPercentage:F1}%", 
                            rankColor, 
                            logCodePosition: false, 
                            logServerTick: false, 
                            logPlatform: false
                        );
                    }
            }
        }
        KiLogger.LogOnMutiMode("==========================",Color.Purple, logCodePosition: false, logServerTick: false, logPlatform: false);
    }

    private static string DecideLanguage()
    {
        if (PlayerCurrentLanguages.Count == 0)
            return "en-US";
            
        if (PlayerCurrentLanguages.Count == 1)
            return PlayerCurrentLanguages[0];
            
        var languageCounts = PlayerCurrentLanguages
            .GroupBy(x => x)
            .Select(g => new { Language = g.Key, Count = g.Count() })
            .OrderByDescending(x => x.Count)
            .ToList();
            
        int maxCount = languageCounts[0].Count;
        
        var mostUsedLanguages = languageCounts
            .Where(x => x.Count == maxCount)
            .Select(x => x.Language)
            .ToList();
            
        if (mostUsedLanguages.Count == 1)
            return mostUsedLanguages[0];
            
        if (mostUsedLanguages.Any(lang => lang.StartsWith("en")))
            return mostUsedLanguages.First(lang => lang.StartsWith("en"));
            
        return mostUsedLanguages.OrderByDescending(x => x).First();
    }
    
    #region 同步

    /// <summary>
    /// 通知客户端开始记录，避免某些情况下客户端应当开始记录但未开始记录的情况
    /// </summary>
    public static void SendStartToClient()
    {
        ModPacket packet = ThisMod.GetPacket();
        packet.Write((byte)NetMessageType.StartRecording);
        // 说明：tML 的 mod 包只有 UDP 通道（ModPacket.Send 没有可靠性参数）。
        // 该包丢失也无妨——客户端本地检测到 boss 战开始/结束同样会启动/结束记录。
        packet.Send();
    }

    /// <summary>
    /// 通知客户端结束记录，避免某些情况下客户端未结束记录的情况
    /// </summary>
    public static void SendEndToClient()
    {
        ModPacket packet = ThisMod.GetPacket();
        packet.Write((byte)NetMessageType.EndRecording);
        packet.Send();
    }

    /// <summary>
    /// 接收记录玩家是否造成了伤害
    /// </summary>
    /// <param name="playerName"></param>
    /// <param name="projDamaged"></param>
    /// <param name="itemDamaged"></param>
    public static void ReceivePlayerDamaged(BinaryReader reader)
    {
        string playerName = reader.ReadString();
        bool itemDamaged = reader.ReadBoolean();

        if (itemDamaged && !PlayersDamaged.Contains(playerName))
            PlayersDamaged.Add(playerName);
    }

    /// <summary>
    /// 接收记录玩家造成的伤害和玩家的受击次数
    /// </summary>
    /// <param name="reader"></param>
    public static void ReceiveAllDamageDataFromClient(BinaryReader reader)
    {
        string playerName = reader.ReadString();
        int hitTakenCount = reader.ReadInt32();
        int totalDamage = reader.ReadInt32();
        int count = reader.ReadInt32();
        Dictionary<string, int> sourceDamages = new Dictionary<string, int>();
        for (int i = 0; i < count; i++)
        {
            string itemName = reader.ReadString();
            int damage = reader.ReadInt32();
            sourceDamages[itemName] = damage;
        }

        SubmitClientData(playerName, hitTakenCount, totalDamage, sourceDamages);
    }

    /// <summary>
    /// 记录某位玩家整场战斗的数据（网络包解析与主机联机本地合并共用）。
    /// 原实现要求玩家必须先发过 PlayerDamaged 包才接受数据，但两个包是分开发送的，
    /// 网络乱序时 AllDamageData 先到，该玩家的数据就会被整个丢弃——这正是多人下
    /// "两个人都有输出却只统计到一个人"的直接原因。收到数据包本身就说明该玩家造成了伤害，
    /// 直接记录即可，不再依赖先到的 PlayerDamaged 包。
    /// </summary>
    public static void SubmitClientData(string playerName, int hitTakenCount, int totalDamage, Dictionary<string, int> sourceDamages)
    {
        if ((int)Main.netMode != KiNetmodeID.Server) return;
        // 只接收"结算等待窗口"内的数据：既防止客户端早于服务端结束记录，
        // 也防止上一场战斗迟到的包污染下一场战斗的统计
        if (!InReseting) return;
        // 客户端可能因"本地检测到战斗结束"和"收到 EndRecording 广播"各触发一次发送，这里去重
        if (PlayersAllDamageDataReceived.Contains(playerName)) return;

        PlayersAllDamageDataReceived.Add(playerName);
        if (!PlayersDamaged.Contains(playerName))
            PlayersDamaged.Add(playerName);

        PlayerToHitTakenCounts[playerName] = hitTakenCount;
        PlayerToTotalDamage[playerName] = totalDamage;
        PlayerToDamagesourceDamages[playerName] = new Dictionary<string, int>(sourceDamages);
    }

    /// <summary>
    /// 接收客户端语言
    /// </summary>
    /// <param name="reader"></param>
    public static void ReceiveClinetLanguageFromServer(BinaryReader reader)
    {
        string language = reader.ReadString();
        ReceiveClientLanguageLocal(language);
    }

    /// <summary>
    /// 记录客户端语言（网络接收与主机联机本地合并共用）。按语言去重，
    /// 避免同一玩家每场战斗重复上报导致 DecideLanguage 权重统计失真。
    /// </summary>
    public static void ReceiveClientLanguageLocal(string language)
    {
        if (!PlayerCurrentLanguages.Contains(language))
            PlayerCurrentLanguages.Add(language);
    }
    #endregion
    #endregion
}

#region 客户端伤害统计
public static class DamageCalcClient
{
    public static int LocalTotalDamage = 0;
    public static Dictionary<string, int> DamagesourceToTotalDamage = new Dictionary<string, int>();
    public static int HitTakenCount = 0;
    public static bool Damaged = false;
    public static bool started = false;

    public static void AddDamage(int damage){
        if (!started || Main.dedServ)
            return;

        LocalTotalDamage += damage;
    }

    public static void AddDamage(int damage, Projectile proj){
        if (!started || Main.dedServ)
            return;

        if (!DamagesourceToTotalDamage.ContainsKey(proj.Name))
            DamagesourceToTotalDamage[proj.Name] = 0;
        
        DamagesourceToTotalDamage[proj.Name] += damage;
        
        Damaged = true;
        AddDamage(damage);
    }

    public static void AddDamage(int damage, Item item){
        if (!started || Main.dedServ)
            return;

        if (!DamagesourceToTotalDamage.ContainsKey(item.Name))
            DamagesourceToTotalDamage[item.Name] = 0;
        
        DamagesourceToTotalDamage[item.Name] += damage;
        
        Damaged = true;
        AddDamage(damage);
    }

    public static void AddHitTakenCount(){
        if (!started || Main.dedServ)
            return;

        HitTakenCount++;
    }

    public static void Start(){
        if (started || Main.dedServ)
            return;

        started = true;
    }

    public static void Reset(){
        if (Main.dedServ) return;

        if ((int)Main.netMode == KiNetmodeID.Server)
        {
            // 主机联机：服务端收不到自己广播的包，本地直接把统计合并进服务端数据
            if (Damaged)
            {
                DamageCalcServer.SubmitClientData(Main.LocalPlayer.name, HitTakenCount, LocalTotalDamage, new Dictionary<string, int>(DamagesourceToTotalDamage));
            }
            DamageCalcServer.ReceiveClientLanguageLocal(LanguageManager.Instance.ActiveCulture.Name);
        }
        else
        {
            SendClinetLanguageToServer();
            SendAllDamageDataToServer();
        }

        started = false;
        LocalTotalDamage = 0;
        HitTakenCount=0;
        DamagesourceToTotalDamage.Clear();
        Damaged = false;
        return;
    }

    #region 同步
    /// <summary>
    /// 使客户端开始记录，避免某些情况下客户端应当开始记录但未开始记录的情况
    /// </summary>
    public static void ReceiveStartFromServer()
    {
        if (Main.dedServ) return;
        Start();
    }

    /// <summary>
    /// 客户端接收结束记录，避免某些情况下客户端未结束记录的情况
    /// </summary>
    public static void ReceiveEndFromServer()
    {
        if (Main.dedServ) return;
        Reset();
    }

    /// <summary>
    /// 发送本地玩家所有伤害数据和受击次数到服务端
    /// </summary>
    public static void SendAllDamageDataToServer()
    {
        if (!Damaged || Main.dedServ) return;

        _pendingPayload = BuildAllDamageDataPayload();
        _resendTicks = 15;
        SendPendingPayload();
    }

    /// <summary>
    /// 每帧调用（MainSystem.PreUpdateEntities），在战斗结束后的 15 tick 内
    /// 每 5 tick 重发一次统计载荷，弥补 UDP 丢包。
    /// </summary>
    public static void UpdateResend()
    {
        if (_pendingPayload == null) return;
        if (_resendTicks-- <= 0)
        {
            _pendingPayload = null;
            return;
        }
        if (_resendTicks % 5 == 0)
        {
            SendPendingPayload();
        }
    }

    private static byte[] _pendingPayload = null;
    private static int _resendTicks = 0;

    private static void SendPendingPayload()
    {
        if (_pendingPayload == null) return;
        ModPacket packet = ThisMod.GetPacket();
        packet.Write(_pendingPayload);
        packet.Send();
    }

    private static byte[] BuildAllDamageDataPayload()
    {
        using (MemoryStream ms = new MemoryStream())
        using (BinaryWriter bw = new BinaryWriter(ms))
        {
            bw.Write((byte)NetMessageType.AllDamageData);
            bw.Write(Main.LocalPlayer.name);
            bw.Write(HitTakenCount);
            bw.Write(LocalTotalDamage);
            bw.Write(DamagesourceToTotalDamage.Count);
            foreach (var pair in DamagesourceToTotalDamage)
            {
                bw.Write(pair.Key);
                bw.Write(pair.Value);
            }
            return ms.ToArray();
        }
    }

    /// <summary>
    /// 向服务端发送本地玩家的语言设置
    /// </summary>
    public static void SendClinetLanguageToServer()
    {
        if (Main.dedServ) return;

        ModPacket packet = ThisMod.GetPacket();
        packet.Write((byte)NetMessageType.ClientLanguage);
        packet.Write(LanguageManager.Instance.ActiveCulture.Name);
        packet.Send();
    }
    #endregion
    #endregion
}

#region 单人的伤害统计
public static class DamageCalcSinglePlayer
{
    public static int TotalDamage = 0;
    public static int HitTakenCount = 0;
    public static bool started = false;
    public static DateTime StartTime;
    public static TimeSpan battleDuration;
    /// <summary>
    /// 伤害的具体信息
    /// </summary>
    public static Dictionary<string, int> DamagesourceDamages = new Dictionary<string, int>();
    public static void Start(){
        if (started || (int)Main.netMode != KiNetmodeID.SinglePlayer)
            return;

        started = true;
        StartTime = DateTime.Now;
    }
    public static void AddDamage(int damage){
        if (!started || Main.dedServ)
            return;

        TotalDamage += damage;
    }

    public static void AddDamage(int damage, Projectile proj){
        if (!started || Main.dedServ)
            return;

        if (!DamagesourceDamages.ContainsKey(proj.Name))
            DamagesourceDamages[proj.Name] = 0;
        
        DamagesourceDamages[proj.Name] += damage;
        
        AddDamage(damage);
    }

    public static void AddDamage(int damage, Item item){
        if (!started || Main.dedServ)
            return;

        if (!DamagesourceDamages.ContainsKey(item.Name))
            DamagesourceDamages[item.Name] = 0;
        
        DamagesourceDamages[item.Name] += damage;
        
        AddDamage(damage);
    }

    public static void AddHitTakenCount(){
        if (!started || Main.dedServ)
            return;

        HitTakenCount++;
    }
    public static void Reset(){
        if ((int)Main.netMode != KiNetmodeID.SinglePlayer || !started) return;
        battleDuration = DateTime.Now - StartTime;
        DisplayDamageStatistics();
        
        TotalDamage = 0;
        HitTakenCount = 0;
        StartTime = DateTime.Now;
        battleDuration = TimeSpan.Zero;
        started = false;
        DamagesourceDamages.Clear();
    }

    private static void DisplayDamageStatistics()
    {                
        var sortedDamages = DamagesourceDamages
            .OrderByDescending(x => x.Value)
            .ToList();

        if (!sortedDamages.Any())
        {
            return;
        }

        KiLogger.LogOnMutiMode($"========== {GetKiSpaceDamageCalcText("DamageStatistics")} ==========",Color.Purple, logCodePosition: false, logServerTick: false, logPlatform: false);
        KiLogger.LogOnMutiMode($"{GetKiSpaceDamageCalcText("TotalTeamDamage")}: {TotalDamage}", Color.Purple, logCodePosition: false, logServerTick: false, logPlatform: false);
        KiLogger.LogOnMutiMode($"{GetKiSpaceDamageCalcText("TimeText")}: {FormatBattleTime(battleDuration)}", Color.Purple, logCodePosition: false, logServerTick: false, logPlatform: false);
        double seconds = Math.Max(1.0, battleDuration.TotalSeconds);
        KiLogger.LogOnMutiMode($"{GetKiSpaceDamageCalcText("PlayerAverageDPS", Main.LocalPlayer.name)}: {(int)(TotalDamage / seconds)}", Color.Purple, logCodePosition: false, logServerTick: false, logPlatform: false);
        KiLogger.LogOnMutiMode($"{GetKiSpaceDamageCalcText("LocalHitTakenCount")}: {HitTakenCount}", Color.Purple, logCodePosition: false, logServerTick: false, logPlatform: false);

        int maxNameWidth = sortedDamages.Max(x => GetDisplayLength(x.Key));
        int maxDamageLength = sortedDamages.Max(x => x.Value.ToString().Length);

        for (int j = 0; j < sortedDamages.Count; j++)
        {
            var item = sortedDamages[j];
            float itemPercentage = (float)item.Value / TotalDamage * 100;
            string rank = $"#{(j + 1)}".PadRight(3);
            string name = PadRightWidth(item.Key, maxNameWidth);
            string damage = item.Value.ToString().PadLeft(maxDamageLength);
            
            KiLogger.LogOnMutiMode(
                $"{rank} {name}: {damage} | {itemPercentage:F1}%", 
                Color.Red, 
                logCodePosition: false, 
                logServerTick: false, 
                logPlatform: false
            );
        }
        KiLogger.LogOnMutiMode("==========================",Color.Purple, logCodePosition: false, logServerTick: false, logPlatform: false);
    }
}
#endregion