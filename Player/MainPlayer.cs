using Terraria;
using Terraria.ModLoader;
using static KiSpaceDamageCalc.Common;
using static Terraria.Player;

namespace KiSpaceDamageCalc.Players
{
    public class MainPlayer : ModPlayer
    {
        // 注意：这里不再检查 PlayerInBossBattle()。
        // 原实现会在 boss 死亡的那一帧漏掉致命一击——boss 被击杀时 npc.active 已经变 false，
        // 最后一击（往往是最高的收尾伤害）触发 hook 时检测不到 boss 存在直接 return，
        // 导致统计偏低且"时准时不准"。是否在战斗中由 AddDamage 内部的 started 状态控制：
        // started 在战斗开始帧置位、战斗结束帧（PostUpdateNPCs）才复位，天然覆盖死亡帧。
        //
        // 另外改用 damageDone 而不是 hit.Damage：hit.Damage 是扣除防御之前的伤害，
        // damageDone 才是 NPC 实际受到的伤害（与游戏内飘字一致）。boss 防御越高差异越明显。
        public override void OnHitNPCWithItem(Item item, NPC target, NPC.HitInfo hit, int damageDone)
        {
            if (Main.myPlayer != Player.whoAmI) return;
            AddDamage(damageDone, item);
        }

        public override void OnHitNPCWithProj(Projectile proj, NPC target, NPC.HitInfo hit, int damageDone)
        {
            if (Main.myPlayer != Player.whoAmI) return;
            AddDamage(damageDone, proj);
        }

        // 原实现用 FreeDodge 统计"受击次数"，但 FreeDodge 只在成功闪避时触发，
        // 统计到的其实是闪避次数，与标签完全不符。改为 PostHurt 统计真实受击
        // （实际扣血才计数，闪避/无伤不计数）。
        public override void PostHurt(HurtInfo hurtInfo)
        {
            if (Main.myPlayer != Player.whoAmI) return;
            if (hurtInfo.Damage <= 0) return;
            AddHitTakenCount();
        }
    }
}
