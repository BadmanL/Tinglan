namespace Tinglan;

// Work on originals only. Translations, credits and non-lexical refrains are
// unreliable language evidence. Never overwrite the pinned or downloaded sheet.
internal static class LyricPolicy
{
    // The Windows mapping leaves some traditional characters untouched
    // because they can also occur in names. Keep this override lyric-only.
    internal static string Simplify(string s)=>Meta.Han(s).Replace('後','后').Replace('麽','么').Replace('麼','么');
    internal static bool Traditional(Sheet sheet){
        if(sheet.SingleChinese)return true;
        int han=0,other=0,chinese=0,foreign=0;
        bool converted=false;
        foreach(var line in sheet.Lines){
            var s=line.Text;
            if(ChineseLyrics.IsCredit(s))continue;
            int local=0,latin=0;
            foreach(char c in s){
                if(c is >= '\u3400' and <= '\u9fff')local++;
                else if(c is >= '\u3040' and <= '\u30ff' or >= '\uac00' and <= '\ud7af')return false;
                else if(char.IsLetter(c))latin++;
            }
            if(local==0&&(latin==0||Translator.Vocal(s)!=null))continue;
            if(local>0){
                if(!converted&&Simplify(s)!=s)converted=true;
                chinese++;
            }else foreign++;
            han+=local;other+=latin;
        }
        return converted&&han>0&&chinese>=foreign*3&&han>=other*2;
    }
    internal static Sheet View(Sheet raw){
        if(raw.SingleChinese||!Traditional(raw))return raw;
        var rows=raw.Lines.Select(row=>new Line(row.Time,Simplify(row.Text))).ToList();
        return raw with{Lines=rows,Credit="",SingleChinese=true};
    }
    internal static bool HasPlatform(Sheet sheet){
        static bool Platform(string name)=>name is "网易云音乐" or "QQ 音乐" or "LRCLIB";
        bool attributed=Platform(sheet.From)||sheet.Credit.Split(" + ").Any(Platform);
        return sheet.Lines.Any(row=>(attributed||Platform(row.Provider))&&!string.IsNullOrWhiteSpace(row.Zh)&&
            !ChineseLyrics.IsCredit(row.Text)&&!ChineseLyrics.IsCredit(row.Zh)&&row.Zh!=row.Text&&row.Zh.Any(c=>c is >= '\u3400' and <= '\u9fff'));
    }
    internal static bool Block(Sheet view,Preferences p)=>view.SingleChinese||p.SkipAiWithPlatform&&HasPlatform(view);
    internal static Preferences For(Sheet view,Preferences p)=>Block(view,p)?p with{Engine="off"}:p;
}
