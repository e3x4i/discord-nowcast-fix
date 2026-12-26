using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Pipes;
using System.Text;
using System.Web.Script.Serialization;

namespace Nowcast
{
    internal sealed class BadgeRpc : IDisposable
    {
        readonly NamedPipeClientStream pipe;
        readonly JavaScriptSerializer json=new JavaScriptSerializer {MaxJsonLength=1048576};
        internal bool Alive {get{return pipe.IsConnected;}}
        internal BadgeRpc(BadgeGame game,int pid,string pipeName=null)
        {
            if(pipeName!=null) {pipe=new NamedPipeClientStream(".",pipeName,PipeDirection.InOut,PipeOptions.Asynchronous);pipe.Connect(1000);}
            else {
                for(int i=0;i<10;i++) {
                    var candidate=new NamedPipeClientStream(".","discord-ipc-"+i,PipeDirection.InOut,PipeOptions.Asynchronous);
                    try{candidate.Connect(200);pipe=candidate;break;}catch{candidate.Dispose();}
                }
                if(pipe==null)throw new IOException("Нет подключения к Discord RPC.");
            }
            try {
                Send(0,new {v=1,client_id=game.Id});var ready=Read();
                if(!ready.ContainsKey("evt")||Convert.ToString(ready["evt"])!="READY")throw new IOException("Discord RPC не подтвердил подключение.");
                Send(1,new {cmd="SET_ACTIVITY",args=new {pid=pid,activity=new {type=0,name=game.Name,instance=false,timestamps=new {start=DateTimeOffset.UtcNow.ToUnixTimeSeconds()}}},nonce=Guid.NewGuid().ToString()});
                var result=Read();if(result.ContainsKey("evt")&&Convert.ToString(result["evt"])=="ERROR")throw new IOException("Discord отклонил RPC этой игры.");
            }catch{pipe.Dispose();throw;}
        }
        void Send(int op,object body) {
            var payload=Encoding.UTF8.GetBytes(json.Serialize(body));var packet=new byte[payload.Length+8];
            BitConverter.GetBytes(op).CopyTo(packet,0);BitConverter.GetBytes(payload.Length).CopyTo(packet,4);payload.CopyTo(packet,8);pipe.Write(packet,0,packet.Length);pipe.Flush();
        }
        byte[] Bytes(int count) {
            var bytes=new byte[count];int offset=0;
            while(offset<count){var read=pipe.ReadAsync(bytes,offset,count-offset);if(!read.Wait(3000))throw new IOException("Discord RPC не отвечает.");if(read.Result==0)throw new EndOfStreamException();offset+=read.Result;}
            return bytes;
        }
        Dictionary<string,object> Read() {
            for(int i=0;i<8;i++) {
                var header=Bytes(8);int op=BitConverter.ToInt32(header,0),length=BitConverter.ToInt32(header,4);
                if(length<0||length>1048576)throw new InvalidDataException("Некорректный ответ Discord RPC.");
                var data=json.Deserialize<Dictionary<string,object>>(Encoding.UTF8.GetString(Bytes(length)));
                if(op==3){Send(4,data);continue;}if(op==2)throw new IOException("Discord RPC закрыл соединение.");
                if(op!=1)throw new InvalidDataException("Некорректный ответ Discord RPC.");return data;
            }
            throw new IOException("Discord RPC не отвечает.");
        }
        public void Dispose(){pipe.Dispose();}
    }
}
