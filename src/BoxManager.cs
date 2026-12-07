using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;

internal sealed class BoxManager : Form
{
    readonly BoxSettings settings;readonly string directory;readonly Action<BoxSettings> applied;
    readonly TextBox local=new TextBox(),driveId=new TextBox(),googleId=new TextBox(),googleSecret=new TextBox(),githubId=new TextBox(),githubLink=new TextBox(),owner=new TextBox(),repo=new TextBox(),branch=new TextBox(),remotePath=new TextBox();
    readonly ComboBox provider=new ComboBox();readonly Label result=new Label();readonly Button cancel=new Button();bool busy;CancellationTokenSource cancellation;
    public BoxManager(BoxSettings source,string dataDirectory,Action<BoxSettings> onApplied)
    {
        settings=source.Copy();directory=dataDirectory;applied=onApplied;
        Text="liu.box 位置與雲端同步";Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);StartPosition=FormStartPosition.CenterScreen;
        ClientSize=new Size(770,690);MinimumSize=new Size(750,660);Font=new Font("Microsoft JhengHei UI",10);
        var panel=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=3,RowCount=14,Padding=new Padding(12),AutoScroll=true};
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,170));panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));panel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,95));
        local.Text=settings.LocalPath;provider.DropDownStyle=ComboBoxStyle.DropDownList;provider.Items.AddRange(new object[]{"本機","Google Drive","GitHub"});provider.SelectedItem=settings.Provider;
        driveId.Text=settings.GoogleFileId;googleId.Text=settings.GoogleClientId;googleSecret.UseSystemPasswordChar=true;
        githubId.Text=settings.GitHubClientId;owner.Text=settings.GitHubOwner;repo.Text=settings.GitHubRepo;branch.Text=settings.GitHubBranch;remotePath.Text=settings.GitHubPath;
        var browse=new Button{Text="瀏覽…",Dock=DockStyle.Fill};browse.Click+=(s,e)=>{using(var dialog=new OpenFileDialog{Title="選擇 liu.box 檔案",Filter="文字或 box 檔案|*.box;*.txt|所有檔案|*.*",CheckFileExists=true})if(dialog.ShowDialog()==DialogResult.OK)local.Text=dialog.FileName;};
        AddRow(panel,0,"本機編輯檔案",local,browse);AddRow(panel,1,"來源",provider,null);
        AddRow(panel,2,"Google Drive 檔案 ID／連結",driveId,null);AddRow(panel,3,"Google OAuth Client ID",googleId,null);
        AddRow(panel,4,"Google Client Secret",googleSecret,null);
        var parseLink=new Button{Text="解析連結",Dock=DockStyle.Fill};parseLink.Click+=(s,e)=>{try{ParseGithubLink();}catch(Exception ex){ShowError(ex);}};
        AddRow(panel,5,"GitHub OAuth Client ID",githubId,null);AddRow(panel,6,"GitHub 檔案連結（可選）",githubLink,parseLink);AddRow(panel,7,"GitHub 帳號／組織",owner,null);
        AddRow(panel,8,"GitHub 儲存庫",repo,null);AddRow(panel,9,"GitHub 分支",branch,null);AddRow(panel,10,"GitHub 檔案路徑",remotePath,null);
        var note=new Label{Text="雲端設定需使用自己的 OAuth 用戶端。Google 授權可存取 Drive；GitHub repo 授權可存取儲存庫。登入憑證以目前 Windows 帳號加密保存。",AutoSize=true,MaximumSize=new Size(720,0),Margin=new Padding(0,10,0,8)};
        panel.Controls.Add(note,0,11);panel.SetColumnSpan(note,3);
        var buttons=new FlowLayoutPanel{AutoSize=true,Dock=DockStyle.Fill,WrapContents=true};
        var save=new Button{Text="儲存設定",AutoSize=true};save.Click+=(s,e)=>{try{SaveSettings();result.Text="設定已儲存。";}catch(Exception ex){ShowError(ex);}};buttons.Controls.Add(save);
        var open=new Button{Text="編輯本機檔案",AutoSize=true};open.Click+=(s,e)=>{try{SaveSettings();if(!File.Exists(settings.LocalPath))throw new FileNotFoundException("本機檔案不存在，請先選擇檔案或從雲端下載。");Process.Start("notepad.exe","\""+settings.LocalPath+"\"");}catch(Exception ex){ShowError(ex);}};buttons.Controls.Add(open);
        var download=new Button{Text="從雲端下載",AutoSize=true};download.Click+=(s,e)=>StartDownload();buttons.Controls.Add(download);
        var upload=new Button{Text="同步到雲端",AutoSize=true};upload.Click+=(s,e)=>StartUpload();buttons.Controls.Add(upload);
        var logout=new Button{Text="清除登入",AutoSize=true};logout.Click+=(s,e)=>{try{SaveSettings();if(provider.Text=="Google Drive")BoxCloud.ForgetSecret(directory,"google",settings.GoogleClientId);else if(provider.Text=="GitHub")BoxCloud.ForgetSecret(directory,"github",settings.GitHubClientId);result.Text="已清除選定來源的登入資料。";}catch(Exception ex){ShowError(ex);}};buttons.Controls.Add(logout);
        cancel.Text="取消登入等待";cancel.AutoSize=true;cancel.Enabled=false;cancel.Click+=(s,e)=>{if(cancellation!=null)cancellation.Cancel();};buttons.Controls.Add(cancel);
        panel.Controls.Add(buttons,0,12);panel.SetColumnSpan(buttons,3);result.AutoSize=true;result.MaximumSize=new Size(720,0);result.Margin=new Padding(0,10,0,0);panel.Controls.Add(result,0,13);panel.SetColumnSpan(result,3);
        Controls.Add(panel);FormClosing+=(s,e)=>{if(busy){e.Cancel=true;if(cancellation!=null)cancellation.Cancel();result.Text="正在取消登入等待，請稍候。";}};
    }
    static void AddRow(TableLayoutPanel panel,int row,string label,Control input,Control button)
    {
        panel.RowStyles.Add(new RowStyle(SizeType.Absolute,39));panel.Controls.Add(new Label{Text=label,AutoSize=true,Anchor=AnchorStyles.Left},0,row);input.Dock=DockStyle.Fill;panel.Controls.Add(input,1,row);if(button!=null)panel.Controls.Add(button,2,row);
    }
    static string DriveId(string value)
    {
        value=value.Trim();if(!value.StartsWith("https://",StringComparison.OrdinalIgnoreCase))return value;
        Uri uri;if(!Uri.TryCreate(value,UriKind.Absolute,out uri) || (uri.Host!="drive.google.com" && uri.Host!="docs.google.com"))throw new InvalidOperationException("請填入 Google Drive 檔案 ID 或 drive.google.com 檔案連結。");
        var m=Regex.Match(uri.AbsolutePath,@"/file/d/([^/]+)");if(m.Success)return m.Groups[1].Value;
        string id=System.Web.HttpUtility.ParseQueryString(uri.Query)["id"];if(!string.IsNullOrEmpty(id))return id;
        throw new InvalidOperationException("無法從連結取得 Google Drive 檔案 ID。");
    }
    void ParseGithubLink()
    {
        Uri uri;if(!Uri.TryCreate(githubLink.Text.Trim(),UriKind.Absolute,out uri) || uri.Scheme!="https" || uri.Host!="github.com")throw new InvalidOperationException("請輸入 github.com 的檔案連結。");
        var parts=uri.AbsolutePath.Trim('/').Split('/');if(parts.Length<5 || parts[2]!="blob")throw new InvalidOperationException("請使用 GitHub 檔案頁面的 blob 連結。");
        owner.Text=Uri.UnescapeDataString(parts[0]);repo.Text=Uri.UnescapeDataString(parts[1]);branch.Text=Uri.UnescapeDataString(parts[3]);
        remotePath.Text=string.Join("/",parts.Skip(4).Select(Uri.UnescapeDataString));
        result.Text="已解析連結；若分支名稱含斜線，請手動確認分支及檔案路徑。";
    }
    void SaveSettings()
    {
        string target=local.Text.Trim();if(!Path.IsPathRooted(target))throw new InvalidOperationException("請指定完整的本機檔案路徑。");
        settings.LocalPath=Path.GetFullPath(target);settings.Provider=provider.Text;
        settings.GoogleFileId=DriveId(driveId.Text);settings.GoogleClientId=googleId.Text.Trim();settings.GitHubClientId=githubId.Text.Trim();
        settings.GitHubOwner=owner.Text.Trim();settings.GitHubRepo=repo.Text.Trim();settings.GitHubBranch=branch.Text.Trim();settings.GitHubPath=remotePath.Text.Trim();
        if(googleSecret.Text.Length>0)
        {
            if(settings.GoogleClientId.Length==0)throw new InvalidOperationException("儲存 Google 密鑰前，請先填寫 Client ID。");
            BoxCloud.WriteSecret(directory,"google-client",settings.GoogleClientId,googleSecret.Text);googleSecret.Clear();
        }
        settings.Save(directory);applied(settings);
    }
    string GetToken(bool allowPublicRead)
    {
        if(settings.Provider=="GitHub" && allowPublicRead && string.IsNullOrWhiteSpace(settings.GitHubClientId))return "";
        if(settings.Provider=="GitHub")return BoxCloud.GitHubToken(directory,settings.GitHubClientId,(code,url)=>Invoke((Action)(()=>{
            Process.Start(new ProcessStartInfo(url){UseShellExecute=true});
            MessageBox.Show(this,"請在 GitHub 登入頁面輸入代碼：\n\n"+code+"\n\n完成後回到 LiuX。","GitHub 登入",MessageBoxButtons.OK,MessageBoxIcon.Information);
        })),cancellation.Token);
        if(settings.Provider=="Google Drive")
        {
            string secret=BoxCloud.ReadSecret(directory,"google-client",settings.GoogleClientId);
            return BoxCloud.GoogleToken(directory,settings.GoogleClientId,secret,url=>Invoke((Action)(()=>Process.Start(new ProcessStartInfo(url){UseShellExecute=true}))),cancellation.Token);
        }
        throw new InvalidOperationException("請先選擇 Google Drive 或 GitHub。");
    }
    string Target(){return settings.Provider=="Google Drive"?"Google Drive 檔案 "+settings.GoogleFileId:"GitHub "+settings.GitHubOwner+"/"+settings.GitHubRepo+"，分支 "+settings.GitHubBranch+"，檔案 "+settings.GitHubPath;}
    void StartDownload()
    {
        try
        {
            SaveSettings();if(settings.Provider=="本機")throw new InvalidOperationException("請選擇雲端來源。");
            string before=File.Exists(settings.LocalPath)?BoxCloud.Hash(File.ReadAllBytes(settings.LocalPath)):"";
            if(before.Length>0 && MessageBox.Show(this,"下載會取代本機檔案：\n"+settings.LocalPath+"\n\n來源："+Target()+"\n原檔會備份。要繼續嗎？","下載確認",MessageBoxButtons.YesNo,MessageBoxIcon.Question)!=DialogResult.Yes)return;
            Run(()=>{
                string token=GetToken(true);cancellation.Token.ThrowIfCancellationRequested();var remote=BoxCloud.Download(settings,token);cancellation.Token.ThrowIfCancellationRequested();
                string now=File.Exists(settings.LocalPath)?BoxCloud.Hash(File.ReadAllBytes(settings.LocalPath)):"";
                if(now!=before)throw new IOException("下載期間本機檔案已變更，未覆蓋；請重新操作。");
                string parent=Path.GetDirectoryName(settings.LocalPath);if(!Directory.Exists(parent))throw new DirectoryNotFoundException("本機檔案資料夾不存在。");
                string temp=settings.LocalPath+"."+Guid.NewGuid().ToString("N")+".tmp";
                try {File.WriteAllBytes(temp,remote.Content);if(File.Exists(settings.LocalPath))File.Replace(temp,settings.LocalPath,settings.LocalPath+".backup-"+DateTime.Now.ToString("yyyyMMdd-HHmmss"));else File.Move(temp,settings.LocalPath);} finally {if(File.Exists(temp))File.Delete(temp);}
                settings.SyncedIdentity=settings.Identity();settings.SyncedRevision=remote.Revision;settings.SyncedLocalHash=BoxCloud.Hash(remote.Content);settings.Save(directory);
                return "下載完成，本機檔案可直接編輯。";
            });
        }catch(Exception ex){ShowError(ex);}
    }
    void StartUpload()
    {
        try
        {
            SaveSettings();if(settings.Provider=="本機")throw new InvalidOperationException("請選擇雲端來源。");
            if(settings.SyncedIdentity!=settings.Identity() || string.IsNullOrEmpty(settings.SyncedRevision))throw new InvalidOperationException("請先從此雲端來源下載，建立同步基準後再上傳。");
            if(!File.Exists(settings.LocalPath))throw new FileNotFoundException("本機檔案不存在。");
            if(MessageBox.Show(this,"將本機檔案內容上傳並取代雲端檔案：\n"+Target()+"\n\nGitHub 公開儲存庫的內容與修改紀錄會公開。確定同步？","同步到雲端",MessageBoxButtons.YesNo,MessageBoxIcon.Warning)!=DialogResult.Yes)return;
            Run(()=>{string token=GetToken(false);cancellation.Token.ThrowIfCancellationRequested();byte[] bytes=File.ReadAllBytes(settings.LocalPath);string revision=BoxCloud.Upload(settings,token,bytes,settings.SyncedRevision);if(string.IsNullOrEmpty(revision))throw new IOException("上傳後無法取得版本，請重新下載確認。");settings.SyncedRevision=revision;settings.SyncedLocalHash=BoxCloud.Hash(bytes);settings.Save(directory);return "已同步到雲端。";});
        }catch(Exception ex){ShowError(ex);}
    }
    void Run(Func<string> action)
    {
        busy=true;cancellation=new CancellationTokenSource();SetEnabled(Controls,false);cancel.Enabled=true;result.Text="處理中，登入時請在瀏覽器完成授權……";
        var thread=new Thread(()=>{try{string message=action();BeginInvoke((Action)(()=>{SetEnabled(Controls,true);cancel.Enabled=false;busy=false;cancellation.Dispose();cancellation=null;result.Text=message;}));}catch(Exception ex){BeginInvoke((Action)(()=>{SetEnabled(Controls,true);cancel.Enabled=false;busy=false;cancellation.Dispose();cancellation=null;ShowError(ex);}));}});
        thread.IsBackground=true;thread.Start();
    }
    void SetEnabled(Control.ControlCollection controls,bool value){foreach(Control control in controls){if(control==cancel)continue;if(control.HasChildren)SetEnabled(control.Controls,value);else if(control is Button || control is TextBox || control is ComboBox)control.Enabled=value;}}
    void ShowError(Exception ex){result.Text=ex.Message;MessageBox.Show(this,ex.Message,"liu.box",MessageBoxButtons.OK,MessageBoxIcon.Warning);}
}
