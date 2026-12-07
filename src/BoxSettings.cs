using System;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;

// Configuration contains no passwords or file contents.
internal sealed class BoxSettings
{
    public string LocalPath {get;set;}
    public string Provider {get;set;}
    public string GoogleFileId {get;set;}
    public string GoogleClientId {get;set;}
    public string GitHubClientId {get;set;}
    public string GitHubOwner {get;set;}
    public string GitHubRepo {get;set;}
    public string GitHubBranch {get;set;}
    public string GitHubPath {get;set;}
    public string SyncedIdentity {get;set;}
    public string SyncedRevision {get;set;}
    public string SyncedLocalHash {get;set;}
    public BoxSettings Copy(){return new JavaScriptSerializer().Deserialize<BoxSettings>(new JavaScriptSerializer().Serialize(this));}
    public string Identity()
    {
        if(Provider=="Google Drive")return "drive:"+(GoogleFileId??"");
        if(Provider=="GitHub")return "github:"+(GitHubOwner??"")+"/"+(GitHubRepo??"")+":"+(GitHubBranch??"")+":"+(GitHubPath??"");
        return "local";
    }
    public static BoxSettings Load(string directory,string defaultPath)
    {
        string path=Path.Combine(directory,"box-settings.json");
        var settings=File.Exists(path)?new JavaScriptSerializer().Deserialize<BoxSettings>(File.ReadAllText(path,Encoding.UTF8)):new BoxSettings();
        if(settings==null)throw new InvalidDataException("liu.box 設定檔無法讀取。");
        if(string.IsNullOrWhiteSpace(settings.LocalPath))settings.LocalPath=defaultPath;
        if(string.IsNullOrWhiteSpace(settings.Provider))settings.Provider="本機";
        return settings;
    }
    public void Save(string directory)
    {
        Directory.CreateDirectory(directory);string path=Path.Combine(directory,"box-settings.json"), temp=path+".tmp";
        File.WriteAllText(temp,new JavaScriptSerializer().Serialize(this),new UTF8Encoding(false));
        if(File.Exists(path))File.Replace(temp,path,null);else File.Move(temp,path);
    }
}
