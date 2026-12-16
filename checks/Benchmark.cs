using System.Diagnostics;
using Tinglan;

internal static class Benchmark
{
    public static async Task<int> Measure(){
        // Only use the test project’s dedicated data directory.
        Environment.SetEnvironmentVariable("TL_DATA",Path.Combine(AppContext.BaseDirectory,"MeasureData"));
        using var limit=new CancellationTokenSource(240000);
        var ct=limit.Token;
        var song=Song.Make("theDOGS","Hiroyuki Sawano",276,"desktop","youtube-music-desktop-app");
        var p=new Preferences();
        var sheet=Files.Get<Sheet>("fixture")??await Lyrics.Find(song,p,ct);
        if(sheet==null||sheet.Lines.Count==0||sheet.Lines.Any(t=>t.Zh!=""))throw new InvalidDataException("需要无中文的实曲原词样本");
        Files.Set("fixture",sheet);
        Files.Set("cache/"+song.Key,sheet);
        Files.Drop(ChineseLyrics.Key(song,false));Files.Drop(ChineseLyrics.Key(song,true));
        using var model=new Translator();
        var sw=Stopwatch.StartNew();
        string[] input=["When the rain stops, I'll be waiting for you.","La città dorme, ma io resto sveglio.",
            "風の声を聞いて、遠い海を思い出す。","오늘도 네 목소리가 그리워.","The last train has already left.","If I could turn back time, I would stay."];
        for(int i=0;i<4;i++){sw.Restart();await model.Batch(input,p,ct);Console.WriteLine($"预热 {i+1} {sw.Elapsed.TotalMilliseconds:F2} ms");}
        var tests=new List<double>();
        for(int i=0;i<3;i++){
            Translator.Forget(song,p);
            int total=0;var rows=new HashSet<int>();double first=0;
            sw.Restart();
            await model.Run(song,sheet,p,()=>152.8,(patch,done,count)=>{
                total=count;
                if(first==0&&patch.Count>0)first=sw.Elapsed.TotalMilliseconds;
                foreach(var (n,text) in patch)if(Translator.IsTranslation(sheet.Lines[n].Text,text))rows.Add(n);
            },ct);
            tests.Add(sw.Elapsed.TotalMilliseconds);
            Console.WriteLine($"第 {i+1} 次覆盖 {rows.Count}/{sheet.Lines.Count} 行，去重后 {total} 句。首批 {first:F2} ms，整曲 {tests.Last():F2} ms");
            if(rows.Count!=sheet.Lines.Count||total==0)return 1;
        }
        Console.WriteLine($"整曲新译中位耗时 {tests.Order().ElementAt(1):F2} ms");
        var times=new List<double>();
        for(int i=0;i<30;i++){
            sw.Restart();var ready=ReadyLyrics.Replay(song,p);
            if(ready?.Patch.Count!=sheet.Lines.Count)return 1;
            times.Add(sw.Elapsed.TotalMilliseconds);
        }
        Console.WriteLine($"重播读取首次 {times[0]:F3} ms，中位 {times.Order().ElementAt(15):F3} ms，P95 {times.Order().ElementAt(28):F3} ms");
        return 0;
    }
}
