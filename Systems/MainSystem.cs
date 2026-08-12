using Terraria;
using Terraria.ModLoader;
using static KiSpaceDamageCalc.Common;

namespace KiSpaceDamageCalc.Systems
{
    public class MainSystem : ModSystem
    {
        private static int _serverTick;
        public static int ServerTick { get => _serverTick; set => _serverTick = value; }
        public override void PreUpdateEntities()
        {
            KiLogger.UpdateLogTimer();
            if (PlayerInBossBattle())
            {
                StartDamageCalc();
            }
            // 战斗结束统计载荷的 UDP 丢包重发（客户端才可能挂起载荷，服务端调用是空操作）
            DamageCalcClient.UpdateResend();
            // 服务端（含主机联机）维护服务器 Tick。
            // 原实现会让每个客户端每帧发送 ServerData 请求、服务端每帧向所有客户端广播回复，
            // 纯属浪费网络流量，而且这些 UDP 包会挤占统计包的带宽和发送队列，加剧统计丢包。
            // 客户端其实根本用不到 ServerTick，该同步机制已整体移除。
            if ((int)Main.netMode != KiNetmodeID.MultiplayerClient)
            {
                ServerTick++;
            }
        }

        public override void PostUpdateNPCs()
        {
            DamageCalcServer.UpdateReset();

            if (!PlayerInBossBattle())
            {
                EndDamageCalc();
            }
        }
        #region 辅助方法

        private void StartDamageCalc() {
            switch ((int)Main.netMode) {
                case KiNetmodeID.SinglePlayer:
                    if (!DamageCalcSinglePlayer.started) DamageCalcSinglePlayer.Start();
                    break;
                case KiNetmodeID.MultiplayerClient:
                    if (!DamageCalcClient.started) DamageCalcClient.Start();
                    break;
                case KiNetmodeID.Server:
                    if (!DamageCalcServer.started) DamageCalcServer.Start();
                    // 主机联机：服务端广播的 StartRecording 主机自己收不到，
                    // 需要同步启动本机的客户端统计，否则主机自己的伤害完全不会被记录
                    if (!Main.dedServ && !DamageCalcClient.started) DamageCalcClient.Start();
                    break;
            }
        }
        private void EndDamageCalc() {
            switch ((int)Main.netMode) {
                case KiNetmodeID.SinglePlayer:
                    if (DamageCalcSinglePlayer.started) DamageCalcSinglePlayer.Reset();
                    break;
                case KiNetmodeID.MultiplayerClient:
                    if (DamageCalcClient.started) DamageCalcClient.Reset();
                    break;
                case KiNetmodeID.Server:
                    if (DamageCalcServer.started) DamageCalcServer.StartReset();
                    // 主机联机：先进入结算等待窗口，再把主机本地统计合并进服务端
                    if (!Main.dedServ && DamageCalcClient.started) DamageCalcClient.Reset();
                    break;
            }
        }

        #endregion
    }
}
