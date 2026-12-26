using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.UI;
using static Kivo.VR.Panel;

namespace Kivo.VR
{
    public sealed partial class Cinema
    {
        // An episode reached from its show's page goes back there for the others.
        void Detail(string id,bool fromShow=false) => Read(()=>Detail(id,fromShow),"works/"+id,work=>
        {
            if ((string)work["kind"]=="series") ShowPage(new Show { Work=work,Id=id,Read=changes });
            else if (work["season"]?["seriesId"] is JToken show) OpenShow((string)show,id);
            else TitlePage(work,new Selection {workId=id},fromShow);
        });

        // The title's picture, fading into the page on the left, and below when it stops short.
        void Backdrop(JObject work,int height)
        {
            var art=panel.Art(464,0,976,height);
            Fill(art,panel.Label("",500,0,900,height),work,()=>true,true,true);
            if (!symbols.TryGetValue("Fade",out var gradient))
            {
                gradient=new Texture2D(256,1,TextureFormat.RGBA32,false) {wrapMode=TextureWrapMode.Clamp};
                for(int x=0;x<256;x++)
                {
                    var c=Ink;
                    c.a=1-.94f*Mathf.SmoothStep(0,1,(x-60)/184f);
                    gradient.SetPixel(x,0,c);
                }
                gradient.Apply(false,true);
                symbols["Fade"]=gradient;
            }
            void Fade(float x,float y,float w,float h,float turn)
            {
                var fade=panel.Art(x,y,w,h);
                fade.texture=gradient;
                fade.enabled=true;
                fade.rectTransform.localRotation=Quaternion.Euler(0,0,turn);
            }
            Fade(464,0,976,height,0);
            // Turned a quarter, the same fade runs up from the lower edge.
            if (height<Height) Fade(464,height,height,976,90);
        }

        void MoreButton(int x,int y,params (string,bool,Action)[] rows)
        {
            panel.Area(x,y,162,82,Tile,_=>Menu(x,y+90,320,rows));
            Icon("More",x+18,y+25,32,Color.white);
            panel.Label("More",x+62,y+2,96,78,31,bold:true);
        }

        void TitlePage(JObject work,Selection choice,bool fromShow=false)
        {
            string id=choice.workId;
            Begin(()=>TitlePage(work,choice,fromShow));
            Rail();
            Backdrop(work,Height);
            int beside=Top(null);
            if (work["episode"]?["seriesTitle"]!=null)
                panel.Label((string)work["episode"]["seriesTitle"],beside,24,747,72,31,Muted);
            panel.Label(Title(work),46,125,879,118,58,bold:true);
            var versions=work["versions"].Where(v=>(bool)v["available"]).ToList();
            var last=versions.FirstOrDefault(v=>(string)v["id"]==(string)work["userState"]?["versionId"]);
            var version=versions.FirstOrDefault(v=>(string)v["id"]==choice.versionId) ?? last ?? versions.FirstOrDefault();
            long duration=(long?)version?["durationMs"]??(long?)work["durationMs"]??0;
            long resume=(long?)work["userState"]?["positionMs"]??0;
            if (last!=null && (string)last["edition"]!=(string)version?["edition"]) resume=0;
            int minutes=(int)(duration/60000);
            var meta=new[]{(string)work["year"],(string)work["contentRating"],
                minutes==0?null:minutes<60?$"{minutes} min":$"{minutes/60} h {minutes%60} min",
                string.Join(", ",work["genres"].Take(2))};
            panel.Label(string.Join("   ·   ",meta.Where(m=>!string.IsNullOrEmpty(m))),46,243,826,57,30,Muted);
            void Play(bool restart)
            {
                Watch(work,new Selection { workId=id,versionId=choice.versionId,audioTrackId=choice.audioTrackId,
                    subtitleTrackId=choice.subtitleTrackId,positionMs=restart?0L:null },now=>Detail(now,fromShow));
            }
            if ((bool)work["available"] && version!=null)
                panel.Button(resume>0?"Resume "+Clock(resume):"Play",46,320,276,()=>Play(false),true,82);
            else panel.Label("Unavailable",46,320,276,82,31,Muted);
            int next=333;
            if (work["episode"]?["seriesId"] is JToken show)
            {
                panel.Button("All episodes",next,320,236,()=>
                {
                    if (fromShow) Back();
                    else Push(()=>OpenShow((string)show,(string)work["episode"]["seasonId"],id));
                },false,82);
                next+=247;
            }
            WatchlistButton(work,id,next,320);
            next+=243;
            WatchedButton(work,choice,next,320,fromShow);
            var rows=new List<(string,bool,Action)>();
            if (resume>0 && version!=null) rows.Add(("Start over",false,()=>Play(true)));
            rows.Add(("Add to a list",false,()=>Push(()=>EditLists(work,choice))));
            MoreButton(next+225,320,rows.ToArray());
            if (resume>0 && version!=null)
            {
                panel.Box(46,415,276,6,Tile);
                panel.Box(46,415,276*Mathf.Clamp01((float)resume/Math.Max(1,duration)),6,Accent);
            }
            string about=(string)work["overview"]??"";
            if (about.Length>204) about=about.Substring(0,204).TrimEnd()+"…";
            panel.Label(about,46,444,795,157,31,null,TextAnchor.UpperLeft);
            var directors=work["credits"]?.Where(c=>(string)c["role"]=="director").Select(c=>(string)c["name"]).Take(2);
            if (directors?.Any()==true) panel.Label("Directed by "+string.Join(", ",directors),46,603,790,49,28,Muted);
            if (version==null) return;
            panel.Label("Audio and subtitles",46,676,780,54,32,bold:true);
            void Pick(string type,int x,int width,string selected)
            {
                bool audio=type=="audio";
                var tracks=version["tracks"].Where(t=>(string)t["type"]==type).ToArray();
                var current=tracks.FirstOrDefault(t=>(string)t["id"]==selected);
                string label=audio?"Audio":"Subtitles";
                string name=(string)current?["name"]??(audio?"Default":"Off");
                if (tracks.Length==0) { panel.Label(label+"   "+(audio?"None":"Off"),x,743,width,75,28,Muted); return; }
                void Select(string key)
                {
                    if (audio) choice.audioTrackId=key;
                    else choice.subtitleTrackId=key;
                    Back();
                }
                panel.Button(label+"   "+name,x,743,width,()=>Push(()=>
                {
                    var options=new List<(string,Action)>();
                    if (!audio) options.Add(("Off",()=>Select("off")));
                    foreach (var track in tracks) options.Add(((string)track["fullName"]??(string)track["name"],()=>Select((string)track["id"])));
                    Options(label,options);
                }));
            }
            Pick("audio",46,332,choice.audioTrackId??(string)version["audioTrackId"]);
            Pick("subtitle",394,363,choice.subtitleTrackId??(string)version["subtitleTrackId"]);
            if(versions.Count>1) panel.Button((string)version["name"]??"Versions",774,743,320,()=>Push(()=>
            {
                var options=new List<(string,Action)>();
                foreach(var v in versions)
                    options.Add(((string)v["name"],()=>{ choice.versionId=(string)v["id"]; choice.audioTrackId=choice.subtitleTrackId=null; Back(); }));
                Options("Versions",options);
            }));
        }

        string watchlist; // Its id, once the server has named it.
        readonly HashSet<string> saving=new();

        static JArray ListIds(JObject work)
        {
            // Setting the array again would store a copy and leave the page editing a stray one.
            if (work["listIds"] is not JArray) work["listIds"]=new JArray();
            return (JArray)work["listIds"];
        }
        static bool InList(JObject work,string list) => ListIds(work).Any(v=>(string)v==list);

        // Shows the change at once and takes it back if the server refuses.
        async void ToggleList(JObject work,string workId,string list,Action<bool> show)
        {
            if (!saving.Add(workId+list)) return;
            var ids=ListIds(work);
            bool add=!InList(work,list);
            void Put(bool member)
            {
                var entry=ids.FirstOrDefault(v=>(string)v==list);
                if (member && entry==null) ids.Add(list);
                else if (!member) entry?.Remove();
            }
            Put(add);
            show(false);
            var cancel=page.Token;
            try
            {
                await api.Send(add?"POST":"DELETE","lists/"+list+"/works"+(add?"":"/"+workId),add?new { workId }:null);
                changes++;
            }
            catch (UnauthorizedAccessException) { Put(!add); if (!cancel.IsCancellationRequested) ForgetSession(); }
            catch
            {
                Put(!add);
                show(true);
            }
            finally { saving.Remove(workId+list); }
        }

        async void WatchlistButton(JObject work,string id,int x,int y)
        {
            RawImage plus=null,check=null;
            Text label=null;
            panel.Area(x,y,232,82,Tile,async _=>
            {
                if (watchlist==null) await Find();
                if (!check) return;
                if (watchlist==null) Show(true);
                else ToggleList(work,id,watchlist,Show);
            });
            plus=Icon("Plus",x+20,y+25,32,Color.white);
            check=Icon("Check",x+20,y+25,32,Accent);
            label=panel.Label("Watchlist",x+64,y+2,160,78,31,bold:true);
            void Show(bool failed)
            {
                if (!check) return; // The page has gone.
                bool member=watchlist!=null && InList(work,watchlist);
                check.enabled=member;
                plus.enabled=!member;
                label.text=failed?"Try again":"Watchlist";
            }
            var cancel=page.Token;
            async Task Find()
            {
                try
                {
                    var lists=await api.Send("GET","lists",null,cancel);
                    watchlist=(string)lists["items"].FirstOrDefault(l=>(bool?)l["builtIn"]==true)?["id"];
                }
                catch (Exception e) { if (!cancel.IsCancellationRequested) Debug.LogWarning("Kivo watchlist unavailable: "+e.GetType().Name); }
            }
            Show(false);
            if (watchlist!=null) return;
            await Find();
            Show(false);
        }

        // Checked at once, like Watchlist. Either way the server forgets the resume point.
        void WatchedButton(JObject work,Selection choice,int x,int y,bool fromShow)
        {
            string id=choice.workId;
            RawImage check=null;
            Text label=null;
            bool played=(bool?)work["userState"]?["played"]==true;
            void Show(bool failed)
            {
                check.color=played?Accent:Hex(0x8d94a6);
                label.text=failed?"Try again":"Watched";
            }
            panel.Area(x,y,214,82,Tile,_=>Toggle());
            check=Icon("Check",x+20,y+25,32,Accent);
            label=panel.Label("",x+64,y+2,144,78,31,bold:true);
            Show(false);
            async void Toggle()
            {
                if (!saving.Add(id)) return;
                played=!played;
                Show(false);
                var cancel=page.Token;
                try
                {
                    var state=await api.Send("PATCH",$"works/{id}/user-state",new { played });
                    changes++;
                    bool resumed=((long?)work["userState"]?["positionMs"]??0)>0;
                    work["userState"]=state;
                    if (resumed && !cancel.IsCancellationRequested) TitlePage(work,choice,fromShow);
                }
                catch (UnauthorizedAccessException) { if (!cancel.IsCancellationRequested) ForgetSession(); }
                catch
                {
                    played=!played;
                    if (!cancel.IsCancellationRequested) Show(true);
                }
                finally { saving.Remove(id); }
            }
        }

        void EditLists(JObject work,Selection choice) => Read(()=>EditLists(work,choice),"lists",data=>
        {
            var lists=data["items"].Where(l=>(string)l["kind"]=="manual").ToList();
            Action shown=null;
            void Show(int offset,string refused=null)
            {
                var options=new List<(string,Action)>();
                for (int i=0;i<lists.Count;i++)
                {
                    string key=(string)lists[i]["id"],name=(string)lists[i]["name"];
                    int first=i/10*10;
                    options.Add(((key==refused?"Try again   ":InList(work,key)?"✓   ":"Add to ")+name,()=>ToggleList(work,choice.workId,key,failed=>
                    {
                        if (redraw==shown) Show(first,failed?key:null);
                    })));
                }
                Options("Lists",options,offset);
                shown=redraw;
            }
            Show(0);
        });
    }
}
