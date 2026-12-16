namespace Tinglan;

sealed partial class Shell
{
    // One session owns the music even if the hidden WebView has been released.
    // Store only the latest state. Never queue time ticks, commands or toasts.
    sealed class Playback(Shell host)
    {
        readonly Dictionary<string,object?> messages=[];
        string state="idle";
        TranslationState? translation;
        object? error;
        bool checking;
        public int? Clip;

        public void Replay(){
            foreach(var name in new[]{"account","sources","song","cover","time","shift",state})
                if(messages.TryGetValue(name,out var data))host.SendView(name,data);
            if(translation!=null){
                host.SendView("clearTranslation",translation);
                if(translation.Total>0)host.SendView("patch",translation);
            }
            if(checking)host.SendView("platformCheck",null);
            if(error!=null)host.SendView("aiError",error);
            if(messages.TryGetValue("queue",out var list))host.SendView("queue",list);
            if(messages.TryGetValue("previewReady",out var next))host.SendView("previewReady",next);
        }
        void ClearSheet(string type,object? data){
            messages.Remove(state);state=type;messages[type]=data;
            translation=null;checking=false;error=null;
        }
        public void Push(string type,object? data){
            switch(type){
                case "account":case "sources":case "queue":case "previewReady":
                case "cover":case "time":case "shift":
                    messages[type]=data;break;
                case "song":case "idle":
                    messages.Remove("song");messages.Remove("shift");messages.Remove("time");
                    messages.Remove("cover");messages.Remove("previewReady");
                    if(type=="song")messages[type]=data;
                    ClearSheet(type=="idle"?"idle":"loading",null);
                    Clip=null;break;
                case "listening":if(host.lyrics?.Lines.Count>0)return;goto case "none";
                case "none":case "loading":case "sheet":ClearSheet(type,data);break;
                case "clearTranslation":
                    translation=(TranslationState)data!;checking=false;error=null;break;
                case "patch":
                    var change=(TranslationState)data!;
                    if(translation!=null){
                        foreach(var (i,value) in change.Patch)translation.Patch[i]=value;
                        translation=translation with{Done=change.Done,Total=change.Total};
                    }
                    break;
                case "aiError":error=data;break;
                case "platformCheck":checking=true;break;
                case "checked":checking=false;break;
            }
        }
    }

    bool background,editing,shownOnce;
    int visibilitySerial;
    bool Hidden=>!Visible||WindowState==FormWindowState.Minimized;
    async void UpdateVisibility(){
        if(quitting||!shownOnce)return;
        var id=++visibilitySerial;
        if(!Hidden){
            if(web==null)await OpenView();
            else if(background&&webReady){
                background=false;Apply();surface.Replay();
                SendView("panel",new{action="",anchor=surface.Clip});
            }
            return;
        }
        // Keep the entire document if a dialog, queue, manual scroll or
        // accessibility session is active. The music clock never pauses here.
        if(ReaderActive()||editing||!prefs.Follow||!webReady)return;
        await Task.Delay(6000);
        if(id!=visibilitySerial||quitting||!Hidden||editing||!webReady||!prefs.Follow)return;
        background=true;
        ReleaseView();
    }
}
