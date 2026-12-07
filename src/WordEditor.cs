using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Text;
using System.Reflection;
using System.Windows.Forms;
using System.Drawing;
using System.Web.Script.Serialization;

internal sealed class WordEntry { public string Word {get;set;} public string Reading {get;set;} public bool Deleted {get;set;} }
internal sealed class WordStore
{
    const string Keys="1qaz2wsxedcrfv5tgbyhnujm8ik,9ol.0p;/-6347";
    const string Symbols="ㄅㄆㄇㄈㄉㄊㄋㄌㄍㄎㄏㄐㄑㄒㄓㄔㄕㄖㄗㄘㄙㄧㄨㄩㄚㄛㄜㄝㄞㄟㄠㄡㄢㄣㄤㄥㄦˊˇˋ˙";
    readonly Dictionary<string,WordEntry> entries=new Dictionary<string,WordEntry>();
    readonly HashSet<string> original=new HashSet<string>();
    readonly Dictionary<string,string> originalSingleCodes=new Dictionary<string,string>();
    readonly Dictionary<string,List<string>> readingIndex=new Dictionary<string,List<string>>();
    HashSet<string> activeWords=new HashSet<string>();
    readonly string path;
    static string Key(string word,string reading){return word+"\t"+reading;}
    public static string Code(string reading){return string.Join("|",reading.Split(' ').Select(s=>string.Concat(s.Select(c=>Keys[Symbols.IndexOf(c)]))));}
    public WordStore(string directory)
    {
        path=Path.Combine(directory,"常用字詞.json");
        foreach(string resource in new[]{"BPMFBase.txt","BPMFMappings.txt","ChewingCommon.txt"})
        using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream(resource))
        using(var reader=new StreamReader(stream,Encoding.UTF8))
        {
            string line; while((line=reader.ReadLine())!=null)
            {
                string[] p=line.Split((char[])null,StringSplitOptions.RemoveEmptyEntries);
                if(p.Length<2)continue;
                string word=p[0], reading=resource=="BPMFBase.txt"?p[1]:string.Join(" ",p.Skip(1));
                if(!Valid(word,reading))continue;
                string k=Key(word,reading);original.Add(k);entries[k]=new WordEntry{Word=word,Reading=reading};
                if(resource=="BPMFBase.txt" && p.Length>=4)originalSingleCodes[k]=p[3];
            }
        }
        if(File.Exists(path))
        {
            var json=new JavaScriptSerializer{MaxJsonLength=int.MaxValue};
            foreach(var e in json.Deserialize<List<WordEntry>>(File.ReadAllText(path,Encoding.UTF8)))
                if(e!=null && Valid(e.Word,e.Reading))entries[Key(e.Word,e.Reading)]=e;
        }
        foreach(var e in entries.Values.Where(e=>!e.Deleted))IndexAdd(e.Word,e.Reading);
    }
    public static bool Valid(string word,string reading)
    {
        if(string.IsNullOrWhiteSpace(word)||string.IsNullOrWhiteSpace(reading)||word.Any(char.IsWhiteSpace))return false;
        var parts=reading.Split(new[]{' '},StringSplitOptions.RemoveEmptyEntries);
        if(parts.Length<1 || parts.Length>8 || new System.Globalization.StringInfo(word).LengthInTextElements!=parts.Length)return false;
        return parts.All(p=>p.Length>0 && p.Length<=4 && p.All(c=>Symbols.IndexOf(c)>=0) && !"ˊˇˋ˙".Contains(p[0]) && p.Take(p.Length-1).All(c=>!"ˊˇˋ˙".Contains(c)));
    }
    public IEnumerable<WordEntry> Search(string text){return entries.Values.Where(e=>!e.Deleted && (text.Length==0 || e.Word.IndexOf(text,StringComparison.OrdinalIgnoreCase)>=0 || e.Reading.IndexOf(text,StringComparison.OrdinalIgnoreCase)>=0)).OrderBy(e=>e.Word,StringComparer.Ordinal).ThenBy(e=>e.Reading,StringComparer.Ordinal);}
    void IndexAdd(string word,string reading){List<string> values;if(!readingIndex.TryGetValue(word,out values))readingIndex[word]=values=new List<string>();if(!values.Contains(reading))values.Add(reading);}
    public List<string> Readings(string word){List<string> values;return readingIndex.TryGetValue(word,out values)?new List<string>(values):new List<string>();}
    public void Put(string word,string reading){entries[Key(word,reading)]=new WordEntry{Word=word,Reading=reading};IndexAdd(word,reading);}
    public void Delete(string word,string reading){string k=Key(word,reading);if(original.Contains(k))entries[k]=new WordEntry{Word=word,Reading=reading,Deleted=true};else entries.Remove(k);List<string> values;if(readingIndex.TryGetValue(word,out values)){values.Remove(reading);if(values.Count==0)readingIndex.Remove(word);}}
    public void Save()
    {
        var changes=entries.Where(p=>p.Value.Deleted || !original.Contains(p.Key)).Select(p=>p.Value).ToList();
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        string temp=path+".tmp";File.WriteAllText(temp,new JavaScriptSerializer{MaxJsonLength=int.MaxValue}.Serialize(changes),new UTF8Encoding(false));
        if(File.Exists(path))File.Replace(temp,path,null);else File.Move(temp,path);
    }
    public Dictionary<string,List<string>> Apply(Dictionary<string,List<string>> singles)
    {
        activeWords=new HashSet<string>(entries.Values.Where(e=>!e.Deleted).Select(e=>e.Word));
        var extra=new Dictionary<string,List<string>>();
        foreach(var p in entries)
        {
            var e=p.Value; bool isOriginal=original.Contains(p.Key); if(!e.Deleted && isOriginal)continue;
            string code; if(!originalSingleCodes.TryGetValue(p.Key,out code))code=Code(e.Reading);List<string> list;
            if(code.IndexOf('|')<0)
            {
                if(!singles.TryGetValue(code,out list)){if(e.Deleted)continue;singles[code]=list=new List<string>();}
                if(e.Deleted)list.Remove(e.Word);else if(!list.Contains(e.Word))list.Insert(0,e.Word);
            }
            else
            {
                if(!extra.TryGetValue(code,out list))extra[code]=list=new List<string>();
                list.Add((e.Deleted?"-":"+")+e.Word);
            }
        }
        return extra;
    }
    public bool IsActive(string word){return activeWords.Contains(word);}
}
internal sealed class WordEditor : Form
{
    readonly WordStore store; readonly Action changed;
    readonly TextBox search=new TextBox(),word=new TextBox(); readonly ComboBox reading=new ComboBox();
    readonly ListView list=new ListView(); readonly Label count=new Label();
    readonly Label readingHint=new Label(); bool settingEntry; string autoReading="";
    int page=0; const int PageSize=200; List<WordEntry> matches=new List<WordEntry>();
    public WordEditor(WordStore words,Action onChanged)
    {
        store=words;changed=onChanged;Text="常用字詞管理";Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);StartPosition=FormStartPosition.CenterScreen;Size=new Size(850,600);MinimumSize=new Size(680,480);
        var top=new FlowLayoutPanel{Dock=DockStyle.Top,Height=39};top.Controls.Add(new Label{Text="搜尋字詞或注音",AutoSize=true,Padding=new Padding(0,7,0,0)});search.Width=260;top.Controls.Add(search);
        var find=new Button{Text="搜尋",AutoSize=true};find.Click+=(s,e)=>Reload();top.Controls.Add(find);
        var previous=new Button{Text="上一頁",AutoSize=true};previous.Click+=(s,e)=>{if(page>0){page--;ShowPage();}};top.Controls.Add(previous);
        var next=new Button{Text="下一頁",AutoSize=true};next.Click+=(s,e)=>{if((page+1)*PageSize<matches.Count){page++;ShowPage();}};top.Controls.Add(next);top.Controls.Add(count);
        list.Dock=DockStyle.Fill;list.View=View.Details;list.FullRowSelect=true;list.MultiSelect=false;list.Columns.Add("字詞",240);list.Columns.Add("注音（字與字間用空白）",400);
        list.SelectedIndexChanged+=(s,e)=>{if(list.SelectedItems.Count>0){var x=(WordEntry)list.SelectedItems[0].Tag;settingEntry=true;word.Text=x.Word;SetReadings(store.Readings(x.Word),x.Reading);settingEntry=false;}};
        var bottom=new FlowLayoutPanel{Dock=DockStyle.Bottom,Height=96};bottom.Controls.Add(new Label{Text="字詞",AutoSize=true,Padding=new Padding(0,7,0,0)});word.Width=120;bottom.Controls.Add(word);bottom.Controls.Add(new Label{Text="注音",AutoSize=true,Padding=new Padding(0,7,0,0)});reading.Width=260;reading.DropDownStyle=ComboBoxStyle.DropDown;bottom.Controls.Add(reading);
        var save=new Button{Text="新增／儲存修改",AutoSize=true};save.Click+=(s,e)=>SaveEntry();bottom.Controls.Add(save);
        var clear=new Button{Text="新增字詞",AutoSize=true};clear.Click+=(s,e)=>{list.SelectedItems.Clear();settingEntry=true;word.Clear();SetReadings(new List<string>(),"");settingEntry=false;word.Focus();};bottom.Controls.Add(clear);
        var delete=new Button{Text="刪除選取",AutoSize=true};delete.Click+=(s,e)=>DeleteEntry();bottom.Controls.Add(delete);
        readingHint.AutoSize=true;readingHint.Padding=new Padding(3,8,0,0);bottom.Controls.Add(readingHint);
        word.TextChanged+=(s,e)=>{if(!settingEntry)FillReading();};
        Controls.Add(list);Controls.Add(bottom);Controls.Add(top);search.KeyDown+=(s,e)=>{if(e.KeyCode==Keys.Enter){Reload();e.SuppressKeyPress=true;}};
        SetReadings(new List<string>(),"");Reload();
    }
    void SetReadings(List<string> choices,string selected)
    {
        reading.BeginUpdate();reading.Items.Clear();foreach(string choice in choices)reading.Items.Add(choice);reading.Text=selected;reading.EndUpdate();autoReading=selected;
        readingHint.Text=choices.Count>1?"有多個讀音，請從注音下拉選單選擇。":choices.Count==1?"已帶入詞庫注音，可手動修改。":"無完整詞庫讀音，請自行輸入注音；每字間加空格。";
    }
    void FillReading()
    {
        if(reading.Text.Length>0 && reading.Text!=autoReading)return;
        string text=word.Text.Trim();var choices=store.Readings(text);
        if(choices.Count==0 && text.Length>0)
        {
            var pieces=new List<string>();var chars=System.Globalization.StringInfo.GetTextElementEnumerator(text);bool unique=true;
            while(chars.MoveNext()){var variants=store.Readings(chars.GetTextElement());if(variants.Count!=1){unique=false;break;}pieces.Add(variants[0]);}
            if(unique && pieces.Count>0)choices.Add(string.Join(" ",pieces));
        }
        SetReadings(choices,choices.Count==1?choices[0]:"");
    }
    void Reload(){matches=store.Search(search.Text.Trim()).ToList();page=0;ShowPage();}
    void ShowPage(){list.BeginUpdate();list.Items.Clear();foreach(var e in matches.Skip(page*PageSize).Take(PageSize)){var item=new ListViewItem(e.Word){Tag=e};item.SubItems.Add(e.Reading);list.Items.Add(item);}list.EndUpdate();count.Text=matches.Count+" 筆　第 "+(page+1)+"／"+Math.Max(1,(matches.Count+PageSize-1)/PageSize)+" 頁";count.AutoSize=true;count.Padding=new Padding(0,7,0,0);}
    void SaveEntry()
    {
        string w=word.Text.Trim(),r=string.Join(" ",reading.Text.Split((char[])null,StringSplitOptions.RemoveEmptyEntries));
        if(!WordStore.Valid(w,r)){MessageBox.Show("請輸入字詞與對應注音，每個字的注音用空白分開，最多八字。","字詞格式錯誤");return;}
        try{if(list.SelectedItems.Count>0){var old=(WordEntry)list.SelectedItems[0].Tag;if(old.Word!=w || old.Reading!=r)store.Delete(old.Word,old.Reading);}store.Put(w,r);store.Save();changed();Reload();}catch(Exception ex){MessageBox.Show(ex.Message,"儲存失敗");}
    }
    void DeleteEntry()
    {
        if(list.SelectedItems.Count==0)return;var old=(WordEntry)list.SelectedItems[0].Tag;
        if(MessageBox.Show("刪除「"+old.Word+"」的讀音「"+old.Reading+"」？","刪除字詞",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;
        try{store.Delete(old.Word,old.Reading);store.Save();changed();Reload();}catch(Exception ex){MessageBox.Show(ex.Message,"儲存失敗");}
    }
}
