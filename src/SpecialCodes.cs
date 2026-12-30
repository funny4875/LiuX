using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;

internal sealed class SpecialCodes
{
    readonly string path;
    public List<KeyValuePair<string,string>> Entries = new List<KeyValuePair<string,string>>();
    public SpecialCodes(string directory) : this(directory,true) {}
    public SpecialCodes(string directory,bool load) { path=Path.Combine(directory,"special-codes.txt"); if(load && File.Exists(path)) Entries=Parse(File.ReadAllText(path,Encoding.UTF8)); }
    public static string ReadText(string file) { try { using(var r=new StreamReader(file,new UTF8Encoding(false,true),true)) return r.ReadToEnd(); } catch(DecoderFallbackException) { return File.ReadAllText(file,Encoding.GetEncoding(950)); } }
    public static List<KeyValuePair<string,string>> Parse(string text)
    {
        var result=new List<KeyValuePair<string,string>>(); int number=0;
        foreach(string raw in text.Replace("\r\n","\n").Replace('\r','\n').Split('\n')) {
            number++; string line=raw.Trim();
            if(line.Length==0 || line.All(c=>c=='=')) continue;
            var m=Regex.Match(line,@"^(\S+)\s+(.+)$");
            if(!m.Success) throw new FormatException("第 "+number+" 行格式錯誤：請輸入特別碼、空白或 Tab、輸出文字。");
            result.Add(new KeyValuePair<string,string>(m.Groups[1].Value,m.Groups[2].Value.TrimEnd()));
        }
        return result;
    }
    public static string Format(IEnumerable<KeyValuePair<string,string>> entries) { return string.Join("\r\n",entries.Select(e=>e.Key+"\t"+e.Value))+"\r\n"; }
    public bool HasPrefix(string code) { return code.Length>0 && Entries.Any(e=>e.Key.StartsWith(code,StringComparison.OrdinalIgnoreCase)); }
    public List<string> Find(string code) { return Entries.Where(e=>String.Equals(e.Key,code,StringComparison.OrdinalIgnoreCase)).Select(e=>e.Value).ToList(); }
    public void Save(string content) { var parsed=Parse(content); Directory.CreateDirectory(Path.GetDirectoryName(path)); File.WriteAllText(path,Format(parsed),new UTF8Encoding(true)); Entries=parsed; }
}
internal sealed class SpecialCodeEditor : Form
{
    readonly SpecialCodes store; readonly TextBox text=new TextBox();
    public SpecialCodeEditor(SpecialCodes value) {
        store=value; Text="管理特別碼"; Width=760; Height=550; StartPosition=FormStartPosition.CenterScreen;
        var hint=new Label{Dock=DockStyle.Top,Height=50,Text="每行輸入「特別碼」及「輸出文字」，以空白或 Tab 分隔；可重複代碼。\r\n蝦米模式直接輸入代碼，按空白鍵送出；同碼依候選順序選擇。"};
        text.Multiline=true; text.AcceptsTab=true; text.ScrollBars=ScrollBars.Both; text.WordWrap=false; text.Dock=DockStyle.Fill; text.Text=SpecialCodes.Format(store.Entries);
        var buttons=new FlowLayoutPanel{Dock=DockStyle.Bottom,Height=42};
        var import=new Button{Text="載入文字檔",AutoSize=true}; var export=new Button{Text="匯出文字檔",AutoSize=true}; var save=new Button{Text="儲存",AutoSize=true}; var cancel=new Button{Text="取消",AutoSize=true};
        import.Click+=(s,e)=>{using(var d=new OpenFileDialog{Filter="文字檔 (*.txt)|*.txt|所有檔案 (*.*)|*.*"}) if(d.ShowDialog()==DialogResult.OK) try { var content=SpecialCodes.ReadText(d.FileName); SpecialCodes.Parse(content); text.Text=content; } catch(Exception ex){MessageBox.Show(ex.Message,"載入失敗");}};
        export.Click+=(s,e)=>{using(var d=new SaveFileDialog{Filter="文字檔 (*.txt)|*.txt",FileName="特別碼.txt"}) if(d.ShowDialog()==DialogResult.OK) try {File.WriteAllText(d.FileName,SpecialCodes.Format(SpecialCodes.Parse(text.Text)),new UTF8Encoding(true));}catch(Exception ex){MessageBox.Show(ex.Message,"匯出失敗");}};
        save.Click+=(s,e)=>{try {store.Save(text.Text); DialogResult=DialogResult.OK; Close();}catch(Exception ex){MessageBox.Show(ex.Message,"儲存失敗");}}; cancel.Click+=(s,e)=>Close();
        buttons.Controls.AddRange(new Control[]{import,export,save,cancel}); Controls.Add(text); Controls.Add(hint); Controls.Add(buttons);
    }
}
