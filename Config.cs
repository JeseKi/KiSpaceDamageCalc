using System.ComponentModel;
using Terraria.ModLoader;
using Terraria.ModLoader.Config;

namespace KiSpaceDamageCalc;

public enum ReportLanguage
{
    [LabelKey("$Mods.KiSpaceDamageCalc.Configs.DamageCalcConfig.Values.Language.English.Label")]
    [TooltipKey("$Mods.KiSpaceDamageCalc.Configs.DamageCalcConfig.Values.Language.English.Tooltip")]
    English = 0,

    [LabelKey("$Mods.KiSpaceDamageCalc.Configs.DamageCalcConfig.Values.Language.ChineseSimplified.Label")]
    [TooltipKey("$Mods.KiSpaceDamageCalc.Configs.DamageCalcConfig.Values.Language.ChineseSimplified.Tooltip")]
    ChineseSimplified = 1
}

public class DamageCalcConfig : ModConfig
{
    public static DamageCalcConfig Instance;

    public override ConfigScope Mode => ConfigScope.ServerSide;

    [Header("$Mods.KiSpaceDamageCalc.Configs.DamageCalcConfig.Headers.Language")]
    [DefaultValue(ReportLanguage.ChineseSimplified)]
    public ReportLanguage Language { get; set; } = ReportLanguage.ChineseSimplified;

    /// <summary>
    /// 战报使用的语言文化名。仅在格式化战报时临时切换，输出后恢复服务端原语言。
    /// </summary>
    public string GetCultureName()
    {
        return Language switch
        {
            ReportLanguage.ChineseSimplified => "zh-Hans",
            _ => "en-US"
        };
    }
}
