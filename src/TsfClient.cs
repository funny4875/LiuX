using System;
using System.Collections.Concurrent;
using System.IO;
using System.IO.Pipes;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

// All IPC happens off the keyboard-hook thread, preserving input responsiveness.
internal sealed class TsfClient : IDisposable
{
    sealed class Request
    {
        public int ProcessId;
        public int Session;
        public string Command;
        public string Text;
        public Action<bool> Completion;
        public Action Send;
    }
    readonly BlockingCollection<Request> queue=new BlockingCollection<Request>(128);
    readonly Thread worker;
    readonly Action<int,string> onError;
    readonly JavaScriptSerializer serializer=new JavaScriptSerializer();
    int failedSession=-1;

    public TsfClient(Action<int,string> reportError)
    {
        onError=reportError;
        worker=new Thread(Run){IsBackground=true,Name="TSF composition transport"};
        worker.Start();
    }
    public bool Enqueue(int processId,int session,string command,string text,Action<bool> completion=null)
    {
        if(processId<=0)return false;
        if(!queue.TryAdd(new Request{ProcessId=processId,Session=session,Command=command,Text=text,Completion=completion}))
        {
            onError(session,"組字連線忙碌，請重試");
            return false;
        }
        return true;
    }
    public bool EnqueueSend(Action send)
    {
        return queue.TryAdd(new Request{Send=send});
    }
    void Run()
    {
        foreach(Request request in queue.GetConsumingEnumerable())
        {
            if(request.Send!=null)
            {
                try{request.Send();}catch(Exception){}
                continue;
            }
            if(request.Session==failedSession && request.Command!="compose_cancel")
            {if(request.Completion!=null)request.Completion(false);continue;}
            try
            {
                using(var pipe=new NamedPipeClientStream(".","liux_tsf_"+request.ProcessId,PipeDirection.InOut,PipeOptions.Asynchronous))
                {
                    pipe.Connect(500);
                    pipe.ReadMode=PipeTransmissionMode.Message;
                    var data=Encoding.UTF8.GetBytes(serializer.Serialize(new {cmd=request.Command,text=request.Text}));
                    pipe.Write(data,0,data.Length);
                    pipe.Flush();
                    var reply=new byte[4096];
                    var read=pipe.ReadAsync(reply,0,reply.Length);
                    if(!read.Wait(6500))throw new TimeoutException("文字服務未回應");
                    int count=read.Result;
                    if(count==0 || !pipe.IsMessageComplete)throw new IOException("文字服務回應不完整");
                    string response=Encoding.UTF8.GetString(reply,0,count).Trim();
                    var result=serializer.DeserializeObject(response) as System.Collections.Generic.Dictionary<string,object>;
                    if(result==null || !result.ContainsKey("ok") || !(result["ok"] is bool) || !(bool)result["ok"])
                        throw new IOException("目標程式未接受組字 "+response);
                }
                if(request.Completion!=null)request.Completion(true);
            }
            catch(Exception)
            {
                if(request.Completion!=null)request.Completion(false);
                if(request.Command!="compose_cancel" && failedSession!=request.Session)
                {
                    failedSession=request.Session;
                    onError(request.Session,"文字服務暫時無法連接，請重試");
                }
            }
        }
    }
    public void Dispose()
    {
        queue.CompleteAdding();
        if(worker.Join(1000))queue.Dispose();
    }
}

