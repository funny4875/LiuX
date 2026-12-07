using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using System.Diagnostics;

internal sealed class BoxRemoteFile
{
    public byte[] Content;
    public string Revision;
    public string Name;
}

internal static class BoxCloud
{
    static readonly JavaScriptSerializer Json=new JavaScriptSerializer{MaxJsonLength=32*1024*1024};
    internal static Func<string,string,string,byte[],string,byte[]> TestTransport;
    static string E(string s){return Uri.EscapeDataString(s??"");}
    static string Form(Dictionary<string,string> fields){var items=new List<string>();foreach(var pair in fields)items.Add(E(pair.Key)+"="+E(pair.Value));return string.Join("&",items);}
    static Dictionary<string,object> Parse(byte[] bytes){return Json.Deserialize<Dictionary<string,object>>(Encoding.UTF8.GetString(bytes));}
    static string Field(Dictionary<string,object> data,string key){object value;return data.TryGetValue(key,out value)?Convert.ToString(value):"";}
    static byte[] Request(string method,string url,string token,byte[] body,string contentType)
    {
        if(TestTransport!=null)return TestTransport(method,url,token,body,contentType);
        ServicePointManager.SecurityProtocol|=SecurityProtocolType.Tls12;
        var uri=new Uri(url);if(uri.Scheme!="https")throw new InvalidOperationException("雲端連線必須使用 HTTPS。");
        var request=(HttpWebRequest)WebRequest.Create(uri);request.Method=method;request.Timeout=30000;request.ReadWriteTimeout=30000;
        request.AllowAutoRedirect=false;request.UserAgent="LiuX-box-sync";request.Accept="application/json";
        if(!string.IsNullOrEmpty(token))request.Headers[HttpRequestHeader.Authorization]="Bearer "+token;
        if(body!=null){request.ContentType=contentType;request.ContentLength=body.Length;using(var stream=request.GetRequestStream())stream.Write(body,0,body.Length);}
        try { using(var response=(HttpWebResponse)request.GetResponse())using(var stream=response.GetResponseStream())using(var output=new MemoryStream())
            {stream.CopyTo(output);if(output.Length>16*1024*1024)throw new InvalidDataException("雲端檔案超過 16 MB。");return output.ToArray();} }
        catch(WebException ex){var response=ex.Response as HttpWebResponse;if(response!=null)throw new IOException("雲端連線失敗（HTTP "+(int)response.StatusCode+"）。請確認檔案、授權及網路。",ex);throw new IOException("雲端連線失敗，請確認網路。",ex);}
    }
    static Dictionary<string,object> PostForm(string url,Dictionary<string,string> values)
    {return Parse(Request("POST",url,null,Encoding.UTF8.GetBytes(Form(values)),"application/x-www-form-urlencoded"));}
    public static string Hash(byte[] bytes){using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-","").ToLowerInvariant();}
    static string SecretPath(string directory,string provider,string clientId){return Path.Combine(directory,provider+"-"+Hash(Encoding.UTF8.GetBytes(clientId)).Substring(0,16)+".dpapi");}
    public static string ReadSecret(string directory,string provider,string clientId)
    {
        string path=SecretPath(directory,provider,clientId);if(!File.Exists(path))return "";
        return Encoding.UTF8.GetString(ProtectedData.Unprotect(File.ReadAllBytes(path),null,DataProtectionScope.CurrentUser));
    }
    public static void WriteSecret(string directory,string provider,string clientId,string value)
    {
        Directory.CreateDirectory(directory);File.WriteAllBytes(SecretPath(directory,provider,clientId),ProtectedData.Protect(Encoding.UTF8.GetBytes(value),null,DataProtectionScope.CurrentUser));
    }
    public static void ForgetSecret(string directory,string provider,string clientId){string path=SecretPath(directory,provider,clientId);if(File.Exists(path))File.Delete(path);}

    public static string GitHubToken(string directory,string clientId,Action<string,string> showCode,CancellationToken cancellation)
    {
        if(string.IsNullOrWhiteSpace(clientId))throw new InvalidOperationException("請先填入 GitHub OAuth App 的 Client ID，並啟用 Device Flow。");
        string token=ReadSecret(directory,"github",clientId);if(token.Length>0)return token;
        var initial=PostForm("https://github.com/login/device/code",new Dictionary<string,string>{{"client_id",clientId},{"scope","repo"}});
        string device=Field(initial,"device_code"),code=Field(initial,"user_code"),url=Field(initial,"verification_uri");
        if(device.Length==0 || code.Length==0 || url!="https://github.com/login/device")throw new InvalidOperationException("無法取得 GitHub 登入代碼，請確認 Client ID 與 Device Flow 設定。");
        int interval=Math.Max(5,Convert.ToInt32(initial["interval"]));int expires=Convert.ToInt32(initial["expires_in"]);
        showCode(code,url);
        var watch=Stopwatch.StartNew();
        while(watch.Elapsed.TotalSeconds<expires)
        {
            if(cancellation.WaitHandle.WaitOne(interval*1000))throw new OperationCanceledException("使用者取消登入。");
            var response=PostForm("https://github.com/login/oauth/access_token",new Dictionary<string,string>{{"client_id",clientId},{"device_code",device},{"grant_type","urn:ietf:params:oauth:grant-type:device_code"}});
            token=Field(response,"access_token");if(token.Length>0){WriteSecret(directory,"github",clientId,token);return token;}
            string error=Field(response,"error");if(error=="slow_down"){interval+=5;continue;}if(error!="authorization_pending")throw new InvalidOperationException("GitHub 授權未完成（"+error+"）。");
        }
        throw new TimeoutException("GitHub 登入代碼已逾時，請重新授權。");
    }

    public static string GoogleToken(string directory,string clientId,string clientSecret,Action<string> openBrowser,CancellationToken cancellation)
    {
        if(string.IsNullOrWhiteSpace(clientId) || string.IsNullOrWhiteSpace(clientSecret))throw new InvalidOperationException("請提供 Google 桌面 OAuth 用戶端 ID 和用戶端密鑰。");
        string refresh=ReadSecret(directory,"google",clientId);
        if(refresh.Length>0)
        {
            var result=PostForm("https://oauth2.googleapis.com/token",new Dictionary<string,string>{{"client_id",clientId},{"client_secret",clientSecret},{"refresh_token",refresh},{"grant_type","refresh_token"}});
            string existing=Field(result,"access_token");if(existing.Length>0)return existing;
        }
        byte[] random=new byte[32],stateBytes=new byte[24];using(var rng=RandomNumberGenerator.Create()){rng.GetBytes(random);rng.GetBytes(stateBytes);}
        string verifier=B64(random),state=B64(stateBytes),challenge;using(var sha=SHA256.Create())challenge=B64(sha.ComputeHash(Encoding.ASCII.GetBytes(verifier)));
        var listener=new TcpListener(IPAddress.Loopback,0);listener.Start();listener.Server.ReceiveTimeout=180000;
        try
        {
            string redirect="http://127.0.0.1:"+((IPEndPoint)listener.LocalEndpoint).Port+"/";
            string url="https://accounts.google.com/o/oauth2/v2/auth?"+Form(new Dictionary<string,string>{{"client_id",clientId},{"redirect_uri",redirect},{"response_type","code"},{"scope","https://www.googleapis.com/auth/drive"},{"access_type","offline"},{"prompt","consent"},{"state",state},{"code_challenge",challenge},{"code_challenge_method","S256"}});
            openBrowser(url);
            var async=listener.BeginAcceptTcpClient(null,null);int signal=WaitHandle.WaitAny(new[]{async.AsyncWaitHandle,cancellation.WaitHandle},TimeSpan.FromMinutes(3));
            if(signal==1)throw new OperationCanceledException("使用者取消登入。");if(signal==WaitHandle.WaitTimeout)throw new TimeoutException("Google 登入逾時，請重新授權。");
            using(var client=listener.EndAcceptTcpClient(async))using(var stream=client.GetStream())
            {
                client.ReceiveTimeout=5000;var reader=new StreamReader(stream,Encoding.ASCII);string first=reader.ReadLine();
                if(string.IsNullOrEmpty(first))throw new InvalidDataException("Google 登入回應無效。");
                string[] pieces=first.Split(' ');if(pieces.Length<2 || pieces[0]!="GET")throw new InvalidDataException("Google 登入回應無效。");
                var callback=new Uri(redirect.TrimEnd('/')+pieces[1]);var query=System.Web.HttpUtility.ParseQueryString(callback.Query);
                byte[] reply=Encoding.UTF8.GetBytes("<!doctype html><meta charset='utf-8'><p>登入回應已收到，請回到 LiuX。</p>");
                byte[] headers=Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nContent-Type: text/html; charset=utf-8\r\nContent-Length: "+reply.Length+"\r\nConnection: close\r\n\r\n");stream.Write(headers,0,headers.Length);stream.Write(reply,0,reply.Length);
                if(query["state"]!=state || string.IsNullOrEmpty(query["code"]))throw new InvalidOperationException("Google 登入未完成或驗證狀態不符。");
                var result=PostForm("https://oauth2.googleapis.com/token",new Dictionary<string,string>{{"client_id",clientId},{"client_secret",clientSecret},{"code",query["code"]},{"code_verifier",verifier},{"redirect_uri",redirect},{"grant_type","authorization_code"}});
                refresh=Field(result,"refresh_token");string token=Field(result,"access_token");if(token.Length==0)throw new InvalidOperationException("Google 授權未取得存取權。");
                if(refresh.Length>0)WriteSecret(directory,"google",clientId,refresh);return token;
            }
        }
        finally{listener.Stop();}
    }
    static string B64(byte[] bytes){return Convert.ToBase64String(bytes).TrimEnd('=').Replace('+','-').Replace('/','_');}

    static string GitUrl(BoxSettings s)
    {
        if(string.IsNullOrWhiteSpace(s.GitHubOwner)||string.IsNullOrWhiteSpace(s.GitHubRepo)||string.IsNullOrWhiteSpace(s.GitHubBranch)||string.IsNullOrWhiteSpace(s.GitHubPath))throw new InvalidOperationException("請填寫 GitHub 帳號、儲存庫、分支及檔案路徑。");
        var segments=s.GitHubPath.Trim('/').Split('/');for(int i=0;i<segments.Length;i++){if(segments[i]==""||segments[i]=="."||segments[i]=="..")throw new InvalidOperationException("GitHub 檔案路徑無效。");segments[i]=E(segments[i]);}
        return "https://api.github.com/repos/"+E(s.GitHubOwner)+"/"+E(s.GitHubRepo)+"/contents/"+string.Join("/",segments);
    }
    public static BoxRemoteFile Download(BoxSettings s,string token)
    {
        if(s.Provider=="GitHub")
        {
            var d=Parse(Request("GET",GitUrl(s)+"?ref="+E(s.GitHubBranch),token,null,null));
            if(Field(d,"type")!="file" || Field(d,"encoding")!="base64")throw new InvalidDataException("GitHub 來源不是可讀取的單一檔案，或檔案過大。");
            string revision=Field(d,"sha");if(revision.Length==0)throw new InvalidDataException("GitHub 沒有回傳檔案版本。");
            return new BoxRemoteFile{Content=Convert.FromBase64String(Field(d,"content")),Revision=revision,Name=Field(d,"name")};
        }
        if(s.Provider=="Google Drive")
        {
            if(string.IsNullOrWhiteSpace(s.GoogleFileId))throw new InvalidOperationException("請填入 Google Drive 檔案 ID。");
            string id=E(s.GoogleFileId);var metadata=Parse(Request("GET","https://www.googleapis.com/drive/v3/files/"+id+"?fields=id,name,version,mimeType&supportsAllDrives=true",token,null,null));
            if(Field(metadata,"mimeType").StartsWith("application/vnd.google-apps."))throw new InvalidDataException("請選擇一般檔案，Google 文件格式不支援直接編輯。");
            var bytes=Request("GET","https://www.googleapis.com/drive/v3/files/"+id+"?alt=media&supportsAllDrives=true",token,null,null);
            var after=Parse(Request("GET","https://www.googleapis.com/drive/v3/files/"+id+"?fields=version&supportsAllDrives=true",token,null,null));
            if(Field(after,"version").Length==0)throw new InvalidDataException("Google Drive 沒有回傳檔案版本。");
            if(Field(metadata,"version")!=Field(after,"version"))throw new IOException("下載時雲端檔案已變更，請重試。");
            return new BoxRemoteFile{Content=bytes,Revision=Field(after,"version"),Name=Field(metadata,"name")};
        }
        throw new InvalidOperationException("請選擇雲端來源。");
    }
    public static string Upload(BoxSettings s,string token,byte[] content,string expectedRevision)
    {
        var current=Download(s,token);
        if(string.IsNullOrEmpty(expectedRevision) || current.Revision!=expectedRevision)throw new IOException("雲端檔案已變更，為避免覆蓋，請先比較並重新下載。");
        if(s.Provider=="GitHub")
        {
            string payload=Json.Serialize(new Dictionary<string,object>{{"message","Update liu.box"},{"content",Convert.ToBase64String(content)},{"sha",expectedRevision},{"branch",s.GitHubBranch}});
            var result=Parse(Request("PUT",GitUrl(s),token,Encoding.UTF8.GetBytes(payload),"application/json"));
            var item=result["content"] as Dictionary<string,object>;if(item==null)throw new InvalidDataException("GitHub 未回傳新版資訊。");return Field(item,"sha");
        }
        if(s.Provider=="Google Drive")
        {
            var result=Parse(Request("PATCH","https://www.googleapis.com/upload/drive/v3/files/"+E(s.GoogleFileId)+"?uploadType=media&fields=version&supportsAllDrives=true",token,content,"application/octet-stream"));
            return Field(result,"version");
        }
        throw new InvalidOperationException("請選擇雲端來源。");
    }
}
