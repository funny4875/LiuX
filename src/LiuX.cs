using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Text;
using System.Reflection;
using System.Globalization;
using System.Windows.Forms;
using System.Net;
using System.Web.Script.Serialization;

internal static class Tables
{
    const string Alphabet = " abcdefghijklmnopqrstuvwxyz,.'[]";
    public static Dictionary<string,List<char>> Read(string file)
    {
        if(file.EndsWith(".dict.yaml",StringComparison.OrdinalIgnoreCase))return ReadRime(file);
        byte[] bytes = File.ReadAllBytes(file);
        if (bytes.Length < 2050) throw new InvalidDataException("碼表不完整");
        Func<int,int> word = address => BitConverter.ToUInt16(bytes,address);
        int header = word(0), high = word(2), count = word(4), flags = word(6);
        int records = header + high + flags * 2;
        if (header != 2050 || high != (count+3)/4 || flags != (count+7)/8 ||
            word(64) != 0 || word(2048) != count || records + count*3 > bytes.Length)
            throw new InvalidDataException("不支援的碼表格式");
        var table = new Dictionary<string,List<char>>();
        for (int bucket=32; bucket<1024; bucket++)
        {
            int first=word(2*bucket), end=word(2*bucket+2);
            if (end<first || end>count) throw new InvalidDataException("碼表索引錯誤");
            for (int i=first; i<end; i++)
            {
                int pos=records+3*i, entry=bytes[pos]<<16 | bytes[pos+1]<<8 | bytes[pos+2];
                int[] keys={bucket/32,bucket%32,entry>>19,(entry>>14)&31};
                string code=new string(keys.Where(k=>k!=0).Select(k=>Alphabet[k]).ToArray());
                int upper=(bytes[header+i/4]>>(6-2*(i%4)))&3;
                List<char> list;
                if (!table.TryGetValue(code,out list)) table[code]=list=new List<char>();
                list.Add((char)((upper<<14) | (entry&16383)));
            }
        }
        return table;
    }
    static Dictionary<string,List<char>> ReadRime(string file)
    {
        var table=new Dictionary<string,List<char>>();
        bool entries=false;
        foreach(string line in File.ReadLines(file,Encoding.UTF8))
        {
            if(!entries){if(line.Trim()=="...")entries=true;continue;}
            if(line.Length==0 || line[0]=='#')continue;
            string[] fields=line.Split('\t');
            if(fields.Length<2)continue;
            string word=fields[0].Trim(),code=fields[1].Trim().TrimStart('~').ToLowerInvariant();
            if(word.Length!=1 || char.IsSurrogate(word[0]) || code.Length<1 || code.Length>4 || code.Any(c=>Alphabet.IndexOf(c)<=0))continue;
            List<char> candidates;
            if(!table.TryGetValue(code,out candidates))table[code]=candidates=new List<char>();
            if(!candidates.Contains(word[0]))candidates.Add(word[0]);
        }
        if(table.Count==0)throw new InvalidDataException("Rime 碼表沒有可用資料。");
        return table;
    }
}

internal static class UpdateDetails
{
    public static bool Find(Dictionary<string,object> json,Version current,out Version latest,out Uri address,out string filename)
    {
        latest=null;address=null;filename=null;object tag,assetList;
        if(!json.TryGetValue("tag_name",out tag) || !Version.TryParse(Convert.ToString(tag).TrimStart('v','V'),out latest) || latest<=current || !json.TryGetValue("assets",out assetList))return false;
        var assets=assetList as System.Collections.IEnumerable;if(assets==null)return false;
        foreach(object entry in assets)
        {
            var asset=entry as Dictionary<string,object>;object name,url;
            if(asset==null || !asset.TryGetValue("name",out name) || !asset.TryGetValue("browser_download_url",out url))continue;
            Uri candidate;string file=Convert.ToString(name);
            if(file=="LiuX-"+latest+"-x64.msi" && Uri.TryCreate(Convert.ToString(url),UriKind.Absolute,out candidate) && candidate.Scheme=="https" && candidate.Host=="github.com" && candidate.AbsolutePath.StartsWith("/funny4875/LiuX/releases/download/",StringComparison.Ordinal))
            {address=candidate;filename=file;return true;}
        }
        return false;
    }
}

internal static class ZhuyinTable
{
    public static Dictionary<string,List<string>> Read()
    {
        var result=new Dictionary<string,List<string>>();
        using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("BPMFBase.txt"))
        using(var reader=new StreamReader(stream,Encoding.UTF8))
        {
            string line;
            while((line=reader.ReadLine())!=null)
            {
                var parts=line.Split((char[])null,StringSplitOptions.RemoveEmptyEntries);
                if(parts.Length<4 || parts[0].Length==0 || parts[3].Length==0) continue;
                List<string> list;
                if(!result.TryGetValue(parts[3],out list)) result[parts[3]]=list=new List<string>();
                if(!list.Contains(parts[0]))list.Add(parts[0]);
            }
        }
        return result;
    }
}

internal sealed class LanguageModel
{
    readonly Dictionary<string,int> frequency=new Dictionary<string,int>();
    readonly Dictionary<string,int> selected=new Dictionary<string,int>();
    readonly Dictionary<string,List<string>> completions=new Dictionary<string,List<string>>();
    readonly string historyPath;

    public LanguageModel(string dataDirectory)
    {
        historyPath=Path.Combine(dataDirectory,"注音選字排序.txt");
        using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("phrase.occ"))
        using(var reader=new StreamReader(stream,Encoding.UTF8))
        {
            string line;
            while((line=reader.ReadLine())!=null)
            {
                int split=line.LastIndexOf(' ');
                int count;
                if(split<=0 || !int.TryParse(line.Substring(split+1),out count))continue;
                string word=line.Substring(0,split);
                frequency[word]=count;
                if(word.Length<2 || word.Length>6 || count<2)continue;
                for(int prefixLength=1;prefixLength<word.Length;prefixLength++)
                {
                    string prefix=word.Substring(0,prefixLength);
                    List<string> list;
                    if(!completions.TryGetValue(prefix,out list))completions[prefix]=list=new List<string>();
                    list.Add(word);
                }
            }
        }
        foreach(var pair in completions)
            pair.Value.Sort((a,b)=>Score(b).CompareTo(Score(a)));
        try
        {
            if(File.Exists(historyPath))
                foreach(string line in File.ReadLines(historyPath,Encoding.UTF8))
                {
                    string[] parts=line.Split('\t');
                    if(parts.Length==2)Increment(parts[0],parts[1]);
                }
        }
        catch(IOException) { }
    }
    public int Score(string word){int count;return frequency.TryGetValue(word,out count)?count:0;}
    int Learned(string code,string word){int count;return selected.TryGetValue(code+"\t"+word,out count)?count:0;}
    void Increment(string code,string word)
    {
        string key=code+"\t"+word;
        int count;
        selected.TryGetValue(key,out count);
        selected[key]=count+1;
    }
    public List<string> Rank(string code,List<string> words)
    {
        return words.OrderByDescending(w=>Learned(code,w)).ThenByDescending(w=>Score(w)).ToList();
    }
    public List<string> RankSequence(string code,List<string> words)
    {
        return words.OrderByDescending(w=>Learned(code,w)).ToList();
    }
    public void Learn(string code,string word)
    {
        Increment(code,word);
        Directory.CreateDirectory(Path.GetDirectoryName(historyPath));
        File.AppendAllText(historyPath,code+"\t"+word+Environment.NewLine,new UTF8Encoding(false));
    }
    public List<string> Suggest(string context)
    {
        for(int length=Math.Min(context.Length,5);length>0;length--)
        {
            string prefix=context.Substring(context.Length-length);
            List<string> matches;
            if(completions.TryGetValue(prefix,out matches))
                return matches.Take(5).ToList();
        }
        return new List<string>();
    }
}

internal sealed class PhraseModel
{
    readonly Dictionary<string,List<string>> phrases=new Dictionary<string,List<string>>();
    readonly Dictionary<string,List<string>> readingsBySound=new Dictionary<string,List<string>>();
    static readonly char[] ToneKeys={'6','3','4','7'};
    readonly Dictionary<string,List<string>> singles;
    readonly LanguageModel model;
    const string Keys="1qaz2wsxedcrfv5tgbyhnujm8ik,9ol.0p;/-6347";
    const string Symbols="ㄅㄆㄇㄈㄉㄊㄋㄌㄍㄎㄏㄐㄑㄒㄓㄔㄕㄖㄗㄘㄙㄧㄨㄩㄚㄛㄜㄝㄞㄟㄠㄡㄢㄣㄤㄥㄦˊˇˋ˙";

    public PhraseModel(Dictionary<string,List<string>> singleTable,LanguageModel language) : this(singleTable,language,null) {}
    public PhraseModel(Dictionary<string,List<string>> singleTable,LanguageModel language,Dictionary<string,List<string>> changes)
    {
        singles=singleTable;
        model=language;
        foreach(string resource in new[]{"BPMFMappings.txt","ChewingCommon.txt"})
        using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream(resource))
        using(var reader=new StreamReader(stream,Encoding.UTF8))
        {
            string line;
            while((line=reader.ReadLine())!=null)
            {
                string[] parts=line.Split((char[])null,StringSplitOptions.RemoveEmptyEntries);
                if(parts.Length<3 || parts.Length>9)continue;
                var codes=new List<string>();
                bool valid=true;
                foreach(string reading in parts.Skip(1))
                {
                    var code=new StringBuilder();
                    foreach(char symbol in reading)
                    {
                        int index=Symbols.IndexOf(symbol);
                        if(index<0){valid=false;break;}
                        code.Append(Keys[index]);
                    }
                    if(!valid)break;
                    codes.Add(code.ToString());
                }
                if(!valid)continue;
                string codeKey=string.Join("|",codes);
                List<string> words;
                if(!phrases.TryGetValue(codeKey,out words))
                {
                    phrases[codeKey]=words=new List<string>();
                    string soundKey=SoundKey(codes);
                    List<string> readings;
                    if(!readingsBySound.TryGetValue(soundKey,out readings))
                        readingsBySound[soundKey]=readings=new List<string>();
                    readings.Add(codeKey);
                }
                if(!words.Contains(parts[0]))words.Add(parts[0]);
            }
        }
        if(changes!=null)foreach(var change in changes)
        {
            List<string> words;
            if(!phrases.TryGetValue(change.Key,out words))
            {
                phrases[change.Key]=words=new List<string>();
                string soundKey=SoundKey(change.Key.Split('|'));List<string> readings;
                if(!readingsBySound.TryGetValue(soundKey,out readings))readingsBySound[soundKey]=readings=new List<string>();
                readings.Add(change.Key);
            }
            foreach(string item in change.Value)if(item[0]=='-')words.Remove(item.Substring(1));else if(!words.Contains(item.Substring(1)))words.Add(item.Substring(1));
        }
        foreach(var pair in phrases)
        {
            pair.Value.Sort((a,b)=>model.Score(b).CompareTo(model.Score(a)));

        }
    }

    static string SoundKey(IEnumerable<string> codes)
    {
        return string.Join("|",codes.Select(code=>code.TrimEnd(ToneKeys)));
    }

    IEnumerable<string> FullPhraseCandidates(IList<string> codes,string fullKey)
    {
        List<string> exact;
        if(phrases.TryGetValue(fullKey,out exact) && exact.Count>0)
        {
            foreach(string word in exact)yield return word;
            yield break;
        }

        List<string> readings;
        if(!readingsBySound.TryGetValue(SoundKey(codes),out readings))yield break;
        var alternatives=new List<string>();
        foreach(string reading in readings)
        {
            if(reading==fullKey)continue;
            string[] parts=reading.Split('|');
            bool matches=true;
            for(int i=0;i<codes.Count;i++)
            {
                if(Array.IndexOf(ToneKeys,codes[i][codes[i].Length-1])>=0 && codes[i]!=parts[i])
                {
                    matches=false;
                    break;
                }
            }
            if(matches)alternatives.AddRange(phrases[reading]);
        }
        foreach(string word in alternatives.OrderByDescending(model.Score))yield return word;
    }

    public List<string> Convert(IList<string> codes)
    {
        if(codes.Count==0)return new List<string>();
        string key=string.Join("|",codes);
        if(codes.Count==1)
        {
            List<string> words;
            return singles.TryGetValue(key,out words)?model.Rank(key,words):new List<string>();
        }
        return model.RankSequence(key,FullPhraseCandidates(codes,key).Distinct().ToList());
    }
}

internal sealed class InputBar : Form
{
    delegate IntPtr KeyboardProc(int code, IntPtr message, IntPtr data);
    [DllImport("user32",SetLastError=true)] static extern IntPtr SetWindowsHookEx(int id,KeyboardProc proc,IntPtr module,uint thread);
    [DllImport("user32")] static extern bool UnhookWindowsHookEx(IntPtr hook);
    [DllImport("user32")] static extern IntPtr CallNextHookEx(IntPtr hook,int code,IntPtr message,IntPtr data);
    [DllImport("kernel32",CharSet=CharSet.Unicode)] static extern IntPtr GetModuleHandle(string name);
    [DllImport("user32")] static extern short GetAsyncKeyState(int key);
    [DllImport("user32")] static extern bool SetWindowPos(IntPtr hwnd,IntPtr insertAfter,int x,int y,int width,int height,uint flags);
    [DllImport("user32")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32")] static extern uint GetWindowThreadProcessId(IntPtr hwnd,out uint pid);
    [DllImport("user32")] static extern bool GetGUIThreadInfo(uint thread,ref GuiInfo info);
    [StructLayout(LayoutKind.Sequential)] struct GuiInfo
    {
        public int size, flags;
        public IntPtr active, focus, capture, menu, move, caret;
        public Rectangle rect;
    }
    // Built for x64. Native INPUT has an 8-byte union offset and 40-byte stride.
    [StructLayout(LayoutKind.Explicit,Size=40)] struct NativeInput
    {
        [FieldOffset(0)] public uint type;
        [FieldOffset(8)] public ushort virtualKey;
        [FieldOffset(10)] public ushort scan;
        [FieldOffset(12)] public uint flags;
        [FieldOffset(24)] public IntPtr extraInfo;
    }
    [DllImport("user32",SetLastError=true)] static extern uint SendInput(uint count,NativeInput[] input,int size);
    SpecialCodes specialCodes;
    readonly string[] files;
    readonly string[] modes={"繁體","簡體","打繁出簡","日文"};
    readonly NotifyIcon tray=new NotifyIcon();
    readonly Label status=new Label();
    readonly Label codeLabel=new Label();
    readonly Label modeLabel=new Label();
    readonly HashSet<int> swallowed=new HashSet<int>();

    readonly int processId=Process.GetCurrentProcess().Id;
    readonly KeyboardProc callback;
    readonly string folder;
    BoxSettings boxSettings;
    IntPtr hook, target, targetWindow;
    bool enabled=true;
    bool english=false;
    readonly ShiftGesture shiftGesture=new ShiftGesture();
    string context="";
    List<string> predictions=new List<string>();
    readonly LanguageModel languageModel;
    bool zhuyin=false;
    bool choosing=false;
    readonly List<string> syllables=new List<string>();
    readonly List<string> converted=new List<string>();
    PhraseModel phraseModel;
    WordStore wordStore;
    readonly InlineComposition inline;
    readonly TsfClient tsf;
    int inlineProcess;
    int inlineSession=1;
    int inlinePage;
    bool inlineOpen;
    Dictionary<string,List<string>> zhuyinTable;
    readonly string dataDirectory=Environment.GetEnvironmentVariable("LIUINPUT_DATA_DIR") ??
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"LiuInput");
    string logPath { get { return Path.Combine(dataDirectory,"注音練習紀錄.txt"); } }
    int page, mode;
    int pendingLiuSelection=-1;
    char pendingLiuKey='\0';
    string buffer="", notice="";
    Dictionary<string,List<char>> table;
    HashSet<string> liuPrefixes;

    public InputBar(string directory)
    {
        folder=directory;
        bool rime=File.Exists(Path.Combine(folder,"liur_Trad.dict.yaml"));
        files=rime?new[]{"liur_Trad.dict.yaml","liur_TradToSimp.dict.yaml","liur_TradToSimp.dict.yaml","liur_Japan.dict.yaml"}:new[]{"liu-uni.tab","liu-uni2.tab","liu-uni3.tab","liu-uni4.tab"};
        string legacyBox=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),"XLiu","liu.box");
        boxSettings=BoxSettings.Load(dataDirectory,File.Exists(legacyBox)?legacyBox:Path.Combine(dataDirectory,"liu.box"));
        table=Tables.Read(Path.Combine(folder,files[0]));
        BuildLiuPrefixes();
        languageModel=new LanguageModel(dataDirectory);
        wordStore=new WordStore(dataDirectory);
        try { specialCodes=new SpecialCodes(dataDirectory); } catch(Exception ex) { MessageBox.Show("特別碼載入失敗："+ex.Message); specialCodes=new SpecialCodes(dataDirectory,false); }
        ReloadWords();
        inline=new InlineComposition(
            code=>{List<string> words;return zhuyinTable.TryGetValue(code,out words)?languageModel.Rank(code,words):null;},
            codes=>phraseModel.Convert(codes));
        tsf=new TsfClient((session,error)=>{
            if(IsHandleCreated && !IsDisposed)BeginInvoke((Action)(()=>{
                if(session!=inlineSession)return;
                CancelInline();notice=error;RefreshBar();
            }));
        });
        callback=OnKey;
        Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath); Text="LiuX 0.9.16"; TopMost=true; FormBorderStyle=FormBorderStyle.None;
        ShowInTaskbar=true;
        StartPosition=FormStartPosition.Manual;
        AutoScaleMode=AutoScaleMode.None;
        ClientSize=new Size(700,32);
        Rectangle screen=Screen.PrimaryScreen.WorkingArea;
        Location=new Point(screen.Right-Width-18,screen.Bottom-Height-18);
        BackColor=Color.FromArgb(235,235,235);
        Opacity=0.5;
        modeLabel.SetBounds(2,3,48,24);
        modeLabel.BorderStyle=BorderStyle.Fixed3D;
        modeLabel.ForeColor=Color.SaddleBrown;
        modeLabel.Font=new Font("Microsoft JhengHei UI",10);
        codeLabel.SetBounds(54,3,88,24);
        codeLabel.BorderStyle=BorderStyle.Fixed3D;
        codeLabel.Font=new Font("Microsoft JhengHei UI",10);
        status.SetBounds(146,3,390,24);
        status.BorderStyle=BorderStyle.Fixed3D;
        status.Font=new Font("Microsoft JhengHei UI",10);
        Controls.AddRange(new Control[]{modeLabel,codeLabel,status});
        Point drag=Point.Empty;
        foreach(Control control in new Control[]{modeLabel,codeLabel,status})
        {
            control.MouseDown+=(sender,e)=>{if(e.Button==MouseButtons.Left)drag=e.Location;};
            control.MouseMove+=(sender,e)=>{if(e.Button==MouseButtons.Left)Location=new Point(Left+e.X-drag.X,Top+e.Y-drag.Y);};
        }
        var menu=new ContextMenuStrip();
        for(int i=0;i<files.Length;i++)
        {
            int choice=i;
            var item=menu.Items.Add(modes[i]);
            item.Enabled=File.Exists(Path.Combine(folder,files[i]));
            item.Click+=(s,e)=>{try {var next=Tables.Read(Path.Combine(folder,files[choice]));
                table=next; BuildLiuPrefixes();mode=choice; Clear();} catch(Exception ex){MessageBox.Show(ex.Message);} };
        }
        var fontMenu=new ToolStripMenuItem("字體大小");
        foreach(int size in new[]{10,12,14,16,18,20,24})
        {
            int selected=size;
            fontMenu.DropDownItems.Add(size+" pt",null,(s,e)=>SetFontSize(selected));
        }
        menu.Items.Add(fontMenu);
        SetFontSize(14);
        var transparency=new ToolStripMenuItem("透明度");
        foreach(int percent in new[]{100,90,80,70,60,50,40,30})
        {
            int selected=percent;
            transparency.DropDownItems.Add(percent+"%",null,(s,e)=>Opacity=selected/100.0);
        }
        menu.Items.Add(transparency);
        menu.Items.Add("LiuX 0.9.16").Enabled=false; menu.Items.Add("開啟 liu.box",null,(s,e)=>{
            try {Process.Start("notepad.exe","\""+boxSettings.LocalPath+"\"");}
            catch(Exception ex){MessageBox.Show(ex.Message);}
        });
        menu.Items.Add("設定 liu.box 與雲端同步",null,(s,e)=>{
            if(inline.Active || inlineOpen)CancelInline();Clear();shiftGesture.Reset();
            try{using(var manager=new BoxManager(boxSettings,dataDirectory,value=>boxSettings=value))manager.ShowDialog();}
            finally{shiftGesture.Reset();ResetContext();Clear();}
        });
        menu.Items.Add("開啟注音練習紀錄",null,(s,e)=>{
            try { Directory.CreateDirectory(Path.GetDirectoryName(logPath)); if(!File.Exists(logPath)) File.WriteAllText(logPath,"",Encoding.UTF8); Process.Start("notepad.exe","\""+logPath+"\""); }
            catch(Exception ex){MessageBox.Show(ex.Message);}
        });
        menu.Items.Add("管理常用字詞",null,(s,e)=>{
            if(inline.Active || inlineOpen)CancelInline();
            using(var editor=new WordEditor(wordStore,()=>{ReloadWords();ResetContext();Clear();}))editor.ShowDialog();
        });
        menu.Items.Add("管理特別碼",null,(s,e)=>{
            if(inline.Active || inlineOpen)CancelInline(); Clear();
            try { using(var editor=new SpecialCodeEditor(specialCodes)) editor.ShowDialog(); }
            finally { if(inline.Active || inlineOpen)CancelInline(); shiftGesture.Reset(); ResetContext(); Clear(); }
        });
        menu.Items.Add("切換蝦米／注音 (L;)",null,(s,e)=>SwitchInput());
        menu.Items.Add("切換輸入／直通 (Ctrl+Space / F11)",null,(s,e)=>Toggle());
        menu.Items.Add("關於 LiuX",Icon.ToBitmap(),(s,e)=>{using(var about=new AboutLiuX())about.ShowDialog();});
        menu.Items.Add("結束",null,(s,e)=>Close());
        tray.Icon=Icon; tray.Text="LiuX"; tray.ContextMenuStrip=menu; tray.Visible=true;
        tray.MouseClick+=(sender,e)=>{if(e.Button==MouseButtons.Left){if(!enabled)Toggle();else if(WindowState==FormWindowState.Minimized)WindowState=FormWindowState.Normal;}};
        status.ContextMenuStrip=menu;
        codeLabel.ContextMenuStrip=menu;
        modeLabel.ContextMenuStrip=menu;
        RefreshBar();
    }
    void ReloadWords()
    {
        var next=ZhuyinTable.Read();
        var changes=wordStore.Apply(next);
        var nextPhrases=new PhraseModel(next,languageModel,changes);
        zhuyinTable=next;phraseModel=nextPhrases;
    }
    void SetFontSize(int size)
    {
        foreach(Control control in new Control[]{modeLabel,codeLabel,status})
        {
            Font old=control.Font;
            control.Font=new Font("Microsoft JhengHei UI",size);
            ((Label)control).TextAlign=ContentAlignment.MiddleLeft;
            old.Dispose();
        }
        int height=TextRenderer.MeasureText("無半",status.Font).Height+5;
        int modeWidth=TextRenderer.MeasureText("無 半",modeLabel.Font).Width+7;
        int codeWidth=TextRenderer.MeasureText("MMMMMMMMMMMM",codeLabel.Font).Width+8;
        ClientSize=new Size(Math.Max(700,modeWidth+codeWidth+520),height);
        modeLabel.SetBounds(0,0,modeWidth,height);
        codeLabel.SetBounds(modeWidth,0,codeWidth,height);
        status.SetBounds(modeWidth+codeWidth,0,ClientSize.Width-modeWidth-codeWidth,height);
        if(IsHandleCreated) SetWindowPos(Handle,IntPtr.Zero,0,0,ClientSize.Width,height,0x16);
    }
    void FitCodeWidth()
    {
        int minimum=TextRenderer.MeasureText("MMMMMMMMMMMM",codeLabel.Font).Width+8;
        int desired=Math.Max(minimum,TextRenderer.MeasureText(codeLabel.Text+"  ",codeLabel.Font).Width+8);
        int screenWidth=Screen.FromControl(this).WorkingArea.Width;
        int width=Math.Min(desired,Math.Max(minimum,screenWidth-modeLabel.Width-340));
        int total=Math.Min(screenWidth,Math.Max(700,modeLabel.Width+width+340));
        if(codeLabel.Width==width && ClientSize.Width==total)return;
        codeLabel.Width=width;
        status.SetBounds(modeLabel.Width+width,0,total-modeLabel.Width-width,status.Height);
        if(IsHandleCreated)
        {
            Rectangle area=Screen.FromControl(this).WorkingArea;
            int x=Math.Max(area.Left,Math.Min(Left,area.Right-total));
            SetWindowPos(Handle,IntPtr.Zero,x,Top,total,status.Height,0x14);
        }
    }
    protected override CreateParams CreateParams
    {
        get {var parameters=base.CreateParams;parameters.ExStyle|=0x08000000;return parameters;}
    }
    protected override bool ShowWithoutActivation {get{return true;}}
    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        SetWindowPos(Handle,IntPtr.Zero,0,0,ClientSize.Width,status.Bottom,0x16);
        if(hook!=IntPtr.Zero)return;
        hook=SetWindowsHookEx(13,callback,GetModuleHandle(null),0);
        if(hook==IntPtr.Zero){MessageBox.Show(new Win32Exception().Message); Close();}
        else CheckForUpdates();
    }
    void CheckForUpdates()
    {
        var worker=new Thread(()=>{
            try
            {
                ServicePointManager.SecurityProtocol|=SecurityProtocolType.Tls12;
                using(var client=new WebClient())
                {
                    client.Headers.Add("User-Agent","LiuX-Update-Check");
                    client.Encoding=Encoding.UTF8;
                    var json=new JavaScriptSerializer().Deserialize<Dictionary<string,object>>(client.DownloadString("https://api.github.com/repos/funny4875/LiuX/releases/latest"));
                    Version latest;Uri address;string filename;
                    if(UpdateDetails.Find(json,new Version(0,9,16),out latest,out address,out filename))
                    {
                        if(IsDisposed || !IsHandleCreated)return;
                        BeginInvoke((Action)(()=>{
                            if(MessageBox.Show("發現 LiuX "+latest+"，要下載並啟動安裝程式嗎？","LiuX 更新",MessageBoxButtons.YesNo,MessageBoxIcon.Information)!=DialogResult.Yes)return;
                            var download=new Thread(()=>{
                                try{
                                    string downloadDirectory=Path.Combine(Path.GetTempPath(),"LiuX-update-"+Guid.NewGuid().ToString("N"));
                                    Directory.CreateDirectory(downloadDirectory);
                                    string destination=Path.Combine(downloadDirectory,filename);
                                    using(var downloader=new WebClient()){downloader.Headers.Add("User-Agent","LiuX-Update-Check");downloader.DownloadFile(address,destination);}
                                    BeginInvoke((Action)(()=>{try{Process.Start(new ProcessStartInfo("msiexec.exe","/i \""+destination+"\""){UseShellExecute=true});Close();}catch(Exception ex){MessageBox.Show(ex.Message,"LiuX 更新失敗");}}));
                                }catch(Exception ex){if(!IsDisposed && IsHandleCreated)BeginInvoke((Action)(()=>MessageBox.Show(ex.Message,"LiuX 下載失敗")));}
                            });download.IsBackground=true;download.Start();
                        }));
                    }
                }
            }
            catch(Exception) { }
        });worker.IsBackground=true;worker.Start();
    }
    protected override void OnFormClosed(FormClosedEventArgs e)
    { tray.Visible=false;tray.Dispose();if(hook!=IntPtr.Zero) UnhookWindowsHookEx(hook); if(inline.Active || inlineOpen)CancelInline();tsf.Dispose();base.OnFormClosed(e); }
    void Toggle()
    {
        if(inline.Active || inlineOpen)CancelInline();
        enabled=!enabled; ResetContext(); Clear();
        if(enabled)Show();else Hide();
    }
    protected override void WndProc(ref Message m)
    {
        const int WM_SYSCOMMAND=0x0112, SC_RESTORE=0xF120;
        if(m.Msg==WM_SYSCOMMAND && ((long)m.WParam & 0xFFF0)==SC_RESTORE && !enabled)
        { Toggle(); return; }
        base.WndProc(ref m);
    }
    void ResetContext(){context="";predictions.Clear();}
    void Clear(){buffer="";syllables.Clear();converted.Clear();page=0;choosing=false;pendingLiuSelection=-1;pendingLiuKey='\0';notice="";RefreshBar();}
    void SwitchInput(){if(inline.Active || inlineOpen)CancelInline();zhuyin=!zhuyin; english=false;ResetContext();Clear();}
    List<string> ZhuyinCandidates()
    {
        List<string> words;
        return zhuyinTable.TryGetValue(buffer,out words)?languageModel.Rank(buffer,words):null;
    }
    static char ZhuyinKey(int key)
    {
        if(key>=65 && key<=90)return (char)(key+32);
        if(key>=48 && key<=57)return (char)key;
        switch(key){case 188:return ',';case 190:return '.';case 191:return '/';case 186:return ';';case 189:return '-';default:return '\0';}
    }
    static string ZhuyinSymbols(string code)
    {
        const string keys="1qaz2wsxedcrfv5tgbyhnujm8ik,9ol.0p;/-6347";
        const string symbols="ㄅㄆㄇㄈㄉㄊㄋㄌㄍㄎㄏㄐㄑㄒㄓㄔㄕㄖㄗㄘㄙㄧㄨㄩㄚㄛㄜㄝㄞㄟㄠㄡㄢㄣㄤㄥㄦˊˇˋ˙";
        var display=new StringBuilder();
        foreach(char ch in code){int i=keys.IndexOf(ch); if(i>=0) display.Append(symbols[i]);}
        return display.ToString();
    }
    void SendZhuyin(string word, bool prediction=false)
    {
        var input=new List<NativeInput>();
        foreach(char ch in word)
        {
            input.Add(new NativeInput{type=1,scan=ch,flags=4});
            input.Add(new NativeInput{type=1,scan=ch,flags=6});
        }
        if(SendInput((uint)input.Count,input.ToArray(),40)!=(uint)input.Count)
        {notice="送字失敗";RefreshBar();return;}
        string selectedCode=syllables.Count>0?string.Join("|",syllables):buffer;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(logPath));
            File.AppendAllText(logPath,DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")+"\t"+word+Environment.NewLine,new UTF8Encoding(false));
            if(!prediction)languageModel.Learn(selectedCode,word);
            context+=word;
            if(context.Length>5)context=context.Substring(context.Length-5);
            predictions=languageModel.Suggest(context).Where(wordStore.IsActive).ToList();
            Clear();
        }
        catch(Exception)
        {
            Clear();
            notice="出字成功，紀錄寫入失敗";
            RefreshBar();
        }
    }
    bool HasTone(string code)
    {
        return code.Length>0 && "6347".IndexOf(code[code.Length-1])>=0;
    }
    bool FinishSyllable()
    {
        if(buffer.Length==0)return true;
        if(!zhuyinTable.ContainsKey(buffer))
        {notice="無此注音";RefreshBar();return false;}
        if(syllables.Count>=12)
        {notice="最多 12 音節";RefreshBar();return false;}
        syllables.Add(buffer);
        buffer="";
        notice="";
        return true;
    }
    void ShowConversion()
    {
        if(!FinishSyllable())return;
        if(syllables.Count==0)return;
        converted.Clear();
        converted.AddRange(phraseModel.Convert(syllables));
        if(converted.Count==0){notice="無符合的詞句";RefreshBar();return;}
        choosing=true;
        page=0;
        RefreshBar();
    }
    void UpdateInline()
    {
        if(!inline.Active){CancelInline();return;}
        if(inlineProcess==0)
        {
            uint process;
            GetWindowThreadProcessId(targetWindow,out process);
            inlineProcess=(int)process;
        }
        string payload=inline.Cursor+","+inline.SelectionStartOffset+","+inline.SelectionEndOffset+";"+inline.Display;
        if(tsf.Enqueue(inlineProcess,inlineSession,inlineOpen?"compose_update":"compose_begin",payload))inlineOpen=true;
        else notice="文字服務尚未啟用";
    }
    void CancelInline()
    {
        if(inlineOpen)tsf.Enqueue(inlineProcess,inlineSession,"compose_cancel","");
        inline.Clear();inlineOpen=false;inlineProcess=0;inlinePage=0;inlineSession++;
    }
    void CommitInline()
    {
        if(!inline.Finish()){notice="無此注音";RefreshBar();return;}
        if(!inline.Active)return;
        string text=inline.Display,code=inline.AllCodes;
        int process=inlineProcess;
        if(!inlineOpen){notice="文字服務尚未啟用";RefreshBar();return;}
        if(tsf.Enqueue(process,inlineSession,"compose_commit",text,success=>{
            if(!success)return;
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(logPath));
                File.AppendAllText(logPath,DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")+"\t"+text+Environment.NewLine,new UTF8Encoding(false));
                languageModel.Learn(code,text);
            }
            catch(Exception){}
        }))
        {
            inline.Clear();inlineOpen=false;inlineProcess=0;inlinePage=0;inlineSession++;
            context+=text;
            if(context.Length>5)context=context.Substring(context.Length-5);
            predictions=languageModel.Suggest(context).Where(wordStore.IsActive).ToList();
        }
        RefreshBar();
    }
    bool HandleZhuyin(int key)
    {
        // A leading L may be the L; mode shortcut. Defer TSF until its
        // next key, so switching modes never starts a throwaway composition.
        if(inline.Active && !inlineOpen && inlineProcess==0)UpdateInline();
        char ch=ZhuyinKey(key);
        bool shifted=shiftGesture.Pressed || Down(Keys.ShiftKey);
        if(!inline.Active && predictions.Count>0 && shifted && key>=49 && key<=53)
        {
            int index=key-49;
            if(index<predictions.Count)
            {
                string phrase=predictions[index];
                int overlap=Math.Min(context.Length,phrase.Length-1);
                while(overlap>0 && !context.EndsWith(phrase.Substring(0,overlap)))overlap--;
                SendZhuyin(phrase.Substring(overlap),true);
                return true;
            }
        }
        if(key==27 && inline.Active){CancelInline();RefreshBar();return true;}
        if(inline.Choosing)
        {
            if(key==33 || key==34)
            {
                inlinePage=Math.Max(0,Math.Min((inline.Candidates.Count-1)/10,inlinePage+(key==33?-1:1)));
                RefreshBar();return true;
            }
            int n=key>=48 && key<=57?key-48:key>=96 && key<=105?key-96:-1;
            if(n>=0 || key==32 || key==13)
            {
                int index=inlinePage*10+(n<0?0:n==0?9:n-1);
                if(inline.Choose(index)){UpdateInline();inlinePage=0;notice="";}
                else notice="無此候選";
                RefreshBar();return true;
            }
        }
        if(inline.Active && (key==37 || key==39 || key==36 || key==35))
        {
            bool ok=key==36?inline.Home(shifted):key==35?inline.End(shifted):inline.Move(key==37?-1:1,shifted);
            if(ok){UpdateInline();notice="";}else notice="無此注音";
            RefreshBar();return true;
        }
        if(inline.Active && (key==8 || key==46))
        {
            if(key==8)inline.Backspace();else inline.Delete();
            UpdateInline();notice="";RefreshBar();return true;
        }
        if(inline.Active && key==9)
        {
            if(inline.Move(1,true)){UpdateInline();notice="";}
            else notice="無此注音";
            RefreshBar();return true;
        }
        if(inline.Active && key==40)
        {
            if(inline.ShowCandidates(true)){inlinePage=0;UpdateInline();notice="";}
            else notice="無符合的候選字";
            RefreshBar();return true;
        }
        if(inline.Active && key==13){CommitInline();return true;}
        if(inline.Active && key==32)
        {
            if(inline.Pending.Length>0)
            {
                if(inline.Finish()){UpdateInline();notice="";}
                else notice="無此注音";
            }
            else if(inline.ShowCandidates(true)){inlinePage=0;UpdateInline();notice="";}
            else notice="無符合的候選字";
            RefreshBar();return true;
        }
        if(ch!='\0' && "1qaz2wsxedcrfv5tgbyhnujm8ik,9ol.0p;/-6347".IndexOf(ch)>=0)
        {
            bool deferSwitchKey=!inline.Active && ch=='l';
            if(inline.Type(ch)){if(!deferSwitchKey)UpdateInline();notice="";}
            else notice="無此注音";
            RefreshBar();return true;
        }
        if(!inline.Active && (key==8 || key==13 || key==27 || key==37 || key==38 || key==39 || key==40 || key==46))
        {ResetContext();RefreshBar();}
        return false;
    }
    void BuildLiuPrefixes()
    {
        liuPrefixes=new HashSet<string>();foreach(string code in table.Keys)for(int i=1;i<code.Length;i++)liuPrefixes.Add(code.Substring(0,i));
    }
    int SuffixSelection()
    {
        if(buffer.Length<2 || table.ContainsKey(buffer) || liuPrefixes.Contains(buffer) || specialCodes.HasPrefix(buffer))return -1;
        int offset=LiuSelection.SuffixOffset(buffer[buffer.Length-1]);List<char> list;
        return offset>=0 && table.TryGetValue(buffer.Substring(0,buffer.Length-1),out list) && offset<list.Count?offset:-1;
    }
    List<string> Candidates()
    {
        var result=new List<string>(); List<char> list;
        if(buffer=="," || buffer=="." || buffer=="..") result.Add(buffer==","?"，":buffer=="."?"。":"：");
        else if(table.TryGetValue(buffer,out list)) result.AddRange(list.Select(c=>c.ToString()));
        else { int suffix=SuffixSelection(); if(suffix>=0 && table.TryGetValue(buffer.Substring(0,buffer.Length-1),out list)) result.AddRange(list.Select(c=>c.ToString())); }
        result.AddRange(specialCodes.Find(buffer));
        return result;
    }
    void RefreshBar()
    {
        var words=Candidates();
        int suffixSelection=SuffixSelection();
        bool liuChoosing=choosing || buffer.Length==4 || suffixSelection>=0;
        string choices=zhuyin
            ?string.Join("  ",inline.Candidates.Skip(10*inlinePage).Take(10).Select((word,i)=>((i+1)%10)+" "+word))
            :words==null?"無候選":string.Join("  ",words.Skip(10*page).Take(10).Select((ch,i)=>(liuChoosing && i>0 && i<5?"vrsf"[i-1].ToString():i.ToString())+" "+ch));
        modeLabel.Text=!enabled?"直 半":english?"英 半":zhuyin?"注 半":"無 半";
        codeLabel.Text=zhuyin?ZhuyinSymbols(inline.Pending):buffer+(pendingLiuSelection>=0?pendingLiuKey.ToString():"");
        FitCodeWidth();
        string suggestions=zhuyin && !english && enabled && !inline.Active && predictions.Count>0
            ?string.Join("  ",predictions.Select((word,i)=>"⇧"+(i+1)+" "+word)):"";
        int selected=pendingLiuSelection>=0?pendingLiuSelection:suffixSelection>=0?page*10+suffixSelection:-1;
        status.Text=notice.Length>0?notice:zhuyin?(inline.Choosing?choices:(inline.Active?"←→ 移動　↓ 選詞　Enter 送出":suggestions)):(buffer.Length==0?"":selected>=0 && words!=null && selected<words.Count?"空白送出 "+words[selected]+"　"+choices:choices);
    }
    static bool Down(Keys key){return GetAsyncKeyState((int)key)<0;}
    static char Letter(int key)
    {
        if(key>=65 && key<=90)return (char)('a'+key-65);
        switch(key){case 188:return ',';case 190:return '.';case 222:return '\'';case 219:return '[';case 221:return ']';default:return '\0';}
    }
    IntPtr OnKey(int code,IntPtr message,IntPtr data)
    {
        if(code>=0)
        {
            int key=Marshal.ReadInt32(data);
            int flags=Marshal.ReadInt32(data,8);
            bool up=(flags&0x80)!=0;
            bool ownEvent=(flags&0x10)!=0 && Marshal.ReadIntPtr(data,16)==new IntPtr(0x4c4955);
            if(ownEvent)return CallNextHookEx(hook,code,message,data);
            if(key==16 || key==160 || key==161)
            {
                if(!up)shiftGesture.Down(key,Down(Keys.ControlKey)||Down(Keys.Menu)||Down(Keys.LWin)||Down(Keys.RWin),GetForegroundWindow(),Stopwatch.GetTimestamp());
                else if(shiftGesture.Up(key,GetForegroundWindow(),Stopwatch.GetTimestamp()))
                {
                    uint focusedPid;GetWindowThreadProcessId(GetForegroundWindow(),out focusedPid);
                    if(enabled && (focusedPid!=processId || GetForegroundWindow()==Handle || IsOwnTextFocus()))
                    {if(inline.Active || inlineOpen)CancelInline();english=!english;ResetContext();Clear();}
                }
            }
            else if(!up)shiftGesture.OtherKey();
            if(up && swallowed.Remove(key))
            {
                return (IntPtr)1;
            }
            if(!up && key!=231 && HandleDown(key))
            {
                swallowed.Add(key); return (IntPtr)1;
            }
        }
        return CallNextHookEx(hook,code,message,data);
    }
    [DllImport("user32")] static extern short GetKeyState(int key);
    bool HandleEnglish(int key)
    {
        char ch='\0';
        bool shift=Down(Keys.ShiftKey);
        if(key>=65 && key<=90)
        {
            bool upper=shift ^ ((GetKeyState(20)&1)!=0);
            ch=(char)((upper?'A':'a')+key-65);
        }
        else if(key>=48 && key<=57)
        {
            const string shifted=")!@#$%^&*(";
            ch=shift?shifted[key-48]:(char)key;
        }
        else if(key==106 || key==107 || key==109 || key==110 || key==111)
        {
            switch(key){case 106:ch='*';break;case 107:ch='+';break;case 109:ch='-';break;case 110:ch='.';break;case 111:ch='/';break;}
        }
        else
        {
            const string lower=";=,-./`[\\]'";
            const string upper=":+<_>?~{|}\"";
            int[] keys={186,187,188,189,190,191,192,219,220,221,222};
            int index=Array.IndexOf(keys,key);
            if(index>=0)ch=(shift?upper:lower)[index];
        }
        if(ch=='\0')return false;
        var input=new List<NativeInput>();
        input.Add(new NativeInput{type=1,scan=ch,flags=4});
        input.Add(new NativeInput{type=1,scan=ch,flags=6});
        if(SendInput((uint)input.Count,input.ToArray(),40)!=(uint)input.Count){notice="送字失敗";RefreshBar();}
        return true;
    }
    bool IsOwnTextFocus()
    {
        IntPtr foreground=GetForegroundWindow(); uint pid;
        uint thread=GetWindowThreadProcessId(foreground,out pid);
        if(pid!=processId)return false;
        var info=new GuiInfo{size=Marshal.SizeOf(typeof(GuiInfo))};
        if(thread==0 || !GetGUIThreadInfo(thread,ref info))return false;
        Control control=Control.FromHandle(info.focus) ?? Control.FromChildHandle(info.focus);
        var text=control as TextBoxBase;
        if(text!=null)return text.Enabled && !text.ReadOnly;
        var combo=control as ComboBox;
        return combo!=null && combo.Enabled && combo.DropDownStyle!=ComboBoxStyle.DropDownList;
    }
    void OpenBox()
    {
        try { Process.Start("notepad.exe", "\""+boxSettings.LocalPath+"\""); }
        catch(Exception ex){MessageBox.Show(ex.Message,"LiuX");}
    }
    bool SendLiuCharacter(char value) { return SendLiuText(value.ToString()); }
    bool SendLiuText(string value)
    {
        IntPtr expectedWindow=targetWindow,expectedFocus=target;
        return tsf.EnqueueSend(()=>{
            if(GetForegroundWindow()!=expectedWindow)return;
            uint process;uint thread=GetWindowThreadProcessId(expectedWindow,out process);
            var info=new GuiInfo{size=Marshal.SizeOf(typeof(GuiInfo))};
            if(thread!=0 && GetGUIThreadInfo(thread,ref info) && info.focus!=IntPtr.Zero && info.focus!=expectedFocus)return;
            var inputs=new List<NativeInput>();
            foreach(char c in value) { inputs.Add(new NativeInput{type=1,scan=c,flags=4,extraInfo=new IntPtr(0x4c4955)}); inputs.Add(new NativeInput{type=1,scan=c,flags=6,extraInfo=new IntPtr(0x4c4955)}); }
            if(SendInput((uint)inputs.Count,inputs.ToArray(),40)!=(uint)inputs.Count && IsHandleCreated && !IsDisposed)
                BeginInvoke((Action)(()=>{notice="送字失敗";RefreshBar();}));
        });
    }
    static char ZhuyinPunctuation(int key,bool control,bool shift)
    {
        if(control)
        {
            if(!shift){switch(key){case 188:return '，';case 190:return '。';case 222:return '、';case 186:return '；';case 219:return '〖';case 221:return '〗';}}
            else {switch(key){case 186:return '：';case 191:return '？';case 49:return '！';case 219:return '｛';case 221:return '｝';}}
            return '\0';
        }
        if(!shift){switch(key){case 222:return '、';case 219:return '「';case 221:return '」';default:return '\0';}}
        const string shiftedDigits=")!@#$%^&*(";
        if(key>=48 && key<=57)return shiftedDigits[key-48];
        switch(key){case 188:return '<';case 190:return '>';case 191:return '?';case 186:return ':';case 222:return '\"';case 219:return '{';case 221:return '}';case 220:return '|';case 192:return '~';case 189:return '_';case 187:return '+';default:return '\0';}
    }
    bool HandleZhuyinPunctuation(int key)
    {
        if(!enabled || !zhuyin || english || Down(Keys.Menu) || Down(Keys.LWin) || Down(Keys.RWin))return false;
        bool control=Down(Keys.ControlKey),shift=Down(Keys.ShiftKey);
        if(!control && shift && key>=49 && key<=53 && !inline.Active && predictions.Count>0)return false;
        char symbol=ZhuyinPunctuation(key,control,shift);if(symbol=='\0')return false;
        IntPtr foreground=GetForegroundWindow();uint pid;
        uint thread=GetWindowThreadProcessId(foreground,out pid);
        var info=new GuiInfo{size=Marshal.SizeOf(typeof(GuiInfo))};
        IntPtr focus=thread!=0 && GetGUIThreadInfo(thread,ref info) && info.focus!=IntPtr.Zero?info.focus:foreground;
        if(foreground==IntPtr.Zero || (pid==processId && foreground!=Handle && !IsOwnTextFocus()))return false;
        if(foreground!=targetWindow || focus!=target)
        {if(inline.Active || inlineOpen)CancelInline();target=focus;targetWindow=foreground;ResetContext();Clear();}
        if(inline.Active)
        {
            if(!inline.Finish()){notice="無此注音";RefreshBar();return true;}
            if(!inlineOpen)UpdateInline();
            if(!inlineOpen){notice="文字服務尚未啟用";RefreshBar();return true;}
            CommitInline();
        }
        int session=inlineSession++;
        if(!tsf.Enqueue((int)pid,session,"insert",symbol.ToString(),ok=>{
            if(!ok && IsHandleCreated && !IsDisposed)BeginInvoke((Action)(()=>{notice="標點未送出，請重試";RefreshBar();}));
        })){notice="文字服務暫時無法連接，請重試";RefreshBar();}
        return true;
    }
    bool HandleDown(int key)
    {
        if(key==(int)Keys.B && Down(Keys.ControlKey) && Down(Keys.Menu) && !Down(Keys.ShiftKey) && !Down(Keys.LWin) && !Down(Keys.RWin))
        {
            if(!swallowed.Contains(key)){if(inline.Active || inlineOpen)CancelInline();ResetContext();Clear();BeginInvoke((Action)OpenBox);}
            return true;
        }
        if(key==(int)Keys.Space && Down(Keys.ControlKey) && !Down(Keys.ShiftKey) && !Down(Keys.Menu) && !Down(Keys.LWin) && !Down(Keys.RWin))
        {if(!swallowed.Contains(key))BeginInvoke((Action)Toggle);return true;}
        if(key==16 || key==17 || key==18 || (key>=160 && key<=165))return false;
        if(HandleZhuyinPunctuation(key))return true;
        if(Down(Keys.ControlKey)||Down(Keys.Menu)||Down(Keys.LWin)||Down(Keys.RWin))
        {if(inline.Active || inlineOpen)CancelInline();ResetContext();if(buffer.Length>0 || syllables.Count>0)Clear();return false;}
        if(key==(int)Keys.F11){if(!swallowed.Contains(key))BeginInvoke((Action)Toggle);return true;}
        if(!enabled)return false;
        IntPtr foreground=GetForegroundWindow();
        uint pid;
        uint thread=GetWindowThreadProcessId(foreground,out pid);
        var info=new GuiInfo{size=Marshal.SizeOf(typeof(GuiInfo))};
        IntPtr focus=thread!=0 && GetGUIThreadInfo(thread,ref info) && info.focus!=IntPtr.Zero?info.focus:foreground;
        if((zhuyin?inline.Pending=="l" && inline.Display=="ㄠ":buffer=="l") &&
           key==186 && targetWindow==foreground && (pid!=processId || foreground==Handle || IsOwnTextFocus()))
        {SwitchInput();return true;}
        if(foreground!=targetWindow || focus!=target){if(inline.Active || inlineOpen)CancelInline();target=focus;targetWindow=foreground;ResetContext();Clear();}
        if(pid==processId && foreground!=Handle && !IsOwnTextFocus())return false;
        if(english)return HandleEnglish(key);
        if(zhuyin)return HandleZhuyin(key);
        char specialKey=SpecialCodeKey(key);
        if(!choosing && specialKey!='\0' && specialCodes.HasPrefix(buffer+specialKey))
        {
            buffer+=specialKey; page=0; pendingLiuSelection=-1; pendingLiuKey='\0'; notice=""; RefreshBar(); return true;
        }
        if((key==222 || key==219 || key==221) && !Down(Keys.ShiftKey))
        {if(buffer.Length>0)Clear();if(!SendLiuCharacter(key==222?'、':key==219?'「':'」')){notice="送字失敗";RefreshBar();}return true;}
        if(buffer.Length>0 && key==40 && !Down(Keys.ShiftKey))
        {
            var found=Candidates();if(found!=null && found.Count>0){choosing=true;page=0;notice="";}else notice="無候選";
            RefreshBar();return true;
        }
        if(!Down(Keys.ShiftKey))
        {
            int index=LiuSelection.ShortcutIndex(key,zhuyin,english,choosing,buffer.Length,page);
            if(index>=0)
            {
                var found=Candidates();
                if(found!=null && index<found.Count)
                {
                    pendingLiuSelection=index;pendingLiuKey=Char.ToLowerInvariant((char)key);notice="";RefreshBar();
                }
                else {notice="無此候選";RefreshBar();}
                return true;
            }
        }
        if(Array.IndexOf(new[]{106,107,109,110,111,186,187,189,191,192,219,220,221,222},key)>=0 ||
           (Down(Keys.ShiftKey) && key>=48 && key<=57))
        {
            if(buffer.Length>0)Clear();
            return HandleEnglish(key);
        }
        char letter=Letter(key);
        if(key==76 && buffer.Length==0 && Down(Keys.ShiftKey)){buffer="l";RefreshBar();return true;}
        if(Down(Keys.ShiftKey)){if(buffer.Length>0)Clear();return false;}
        if(letter!='\0')
        {
            choosing=false;
            pendingLiuSelection=-1;pendingLiuKey='\0';
            if(buffer==",,bo" && letter=='x')
            {
                Clear(); BeginInvoke((Action)OpenBox); return true;
            }
            if(buffer.Length<4){buffer+=letter;page=0;notice="";}else notice="最多四碼";
            RefreshBar();return true;
        }
        if(buffer.Length==0)return false;
        var words=Candidates();
        if(key==32 || (key>=48 && key<=57) || (key>=96 && key<=105))
        {
            int suffix=SuffixSelection();
            int n=key==32 && pendingLiuSelection>=0?pendingLiuSelection:key==32 && suffix>=0?page*10+suffix:page*10+(key==32?0:key>=96?key-96:key-48);
            if(words!=null && n<words.Count)
            {
                string word=words[n];
                if(SendLiuText(word))Clear();else {notice="送字失敗";RefreshBar();}
            }
            else if(key==32 && (words==null || words.Count==0))Clear();
            else {notice="無此候選";RefreshBar();}
            return true;
        }
        if(key==8){if(pendingLiuSelection>=0){pendingLiuSelection=-1;pendingLiuKey='\0';}else buffer=buffer.Substring(0,buffer.Length-1);page=0;choosing=false;notice="";RefreshBar();return true;}
        if(key==27){Clear();return true;}
        if(key==33 || key==34)
        {pendingLiuSelection=-1;pendingLiuKey='\0';page=Math.Max(0,Math.Min((words==null?0:(words.Count-1)/10),page+(key==33?-1:1)));RefreshBar();return true;}
        if(key!=16 && key!=160 && key!=161)Clear();
        return false;
    }
    static char SpecialCodeKey(int key)
    {
        bool shift=Down(Keys.ShiftKey);
        if(key>=65 && key<=90)return (char)('a'+key-65);
        if(key>=48 && key<=57)return shift?")!@#$%^&*("[key-48]:(char)key;
        if(key>=96 && key<=105)return (char)('0'+key-96);
        const string lower=";=,-./`[\\]'", upper=":+<_>?~{|}\"";
        int[] keys={186,187,188,189,190,191,192,219,220,221,222};
        int index=Array.IndexOf(keys,key);
        return index>=0?(shift?upper:lower)[index]:'\0';
    }
    [DllImport("ProfileControl.dll")] static extern int LiuActivate();
    [DllImport("ProfileControl.dll")] static extern int LiuRestore();
    [STAThread] static void Main()
    {
        bool first;
        using(var mutex=new Mutex(true,"Local\\XLiuCompatibleInputBar",out first))
        {
            if(!first)return;
            Application.EnableVisualStyles();
            string userData=Environment.GetEnvironmentVariable("LIUINPUT_DATA_DIR") ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"LiuInput");
            string dir=Path.Combine(userData,"RimeTables");
            if(!File.Exists(Path.Combine(dir,"liur_Trad.dict.yaml")))dir=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"RimeTables");
            if(!File.Exists(Path.Combine(dir,"liur_Trad.dict.yaml")))dir=AppDomain.CurrentDomain.BaseDirectory;
            if(!File.Exists(Path.Combine(dir,"liu-uni.tab")) && !File.Exists(Path.Combine(dir,"liur_Trad.dict.yaml")))
                dir=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),"XLiu");
            if(!File.Exists(Path.Combine(dir,"liu-uni.tab")) && !File.Exists(Path.Combine(dir,"liur_Trad.dict.yaml")))
            {
                using(var picker=new FolderBrowserDialog{Description="選擇含有 liu-uni.tab 的資料夾"})
                {if(picker.ShowDialog()!=DialogResult.OK)return;dir=picker.SelectedPath;}
            }
            bool activationAttempted=false;
            try
            {
                activationAttempted=true;
                int result=LiuActivate();
                if(result!=0)
                {
                    MessageBox.Show("無法啟用注音文字服務（"+result.ToString("X8")+"）。請先執行安裝。","蝦米輸入列");
                    return;
                }
                Application.Run(new InputBar(dir));
            }
            catch(Exception ex){MessageBox.Show(ex.Message,"蝦米輸入列");}
            finally{if(activationAttempted)try{LiuRestore();}catch{}}

        }
    }
}
