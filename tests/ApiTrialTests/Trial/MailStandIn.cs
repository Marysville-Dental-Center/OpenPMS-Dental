// A mail server for a run without the service's kit, where both sides are the program itself (ScratchPair): it takes, refuses and breaks off as the kit's does (TrialMail), and has the same
// kind of messages to read. On this computer only, without TLS.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace ApiTrialTests {
	public sealed class MailStandIn:IDisposable {
		private static readonly Encoding _encoding=Encoding.Latin1;//each byte as it is
		private static readonly string[] _arrayMessages=new[] {
			"From: Ann Example <ann@example.com>\r\nTo: office@example.com\r\nSubject: A question\r\nDate: Mon, 02 Mar 2026 09:00:00 -0800\r\nMessage-ID: <1@example.com>\r\nMIME-Version: 1.0\r\n"
				+"Content-Type: text/plain; charset=utf-8\r\n\r\nMay I come at nine?\r\n",
			"From: ben@example.com\r\nTo: office@example.com\r\nSubject: In colours\r\nDate: Mon, 02 Mar 2026 09:05:00 -0800\r\nMessage-ID: <2@example.com>\r\nMIME-Version: 1.0\r\n"
				+"Content-Type: text/html; charset=utf-8\r\n\r\n<html><body><p>Thank <b>you</b>.</p></body></html>\r\n",
		};
		private readonly TcpListener _tcpListenerSmtp=new TcpListener(IPAddress.Loopback,0);
		private readonly TcpListener _tcpListenerPop3=new TcpListener(IPAddress.Loopback,0);
		private readonly object _lock=new object();
		private int _count;
		public string Folder { get; }=Directory.CreateTempSubdirectory("opms-api-trial-mail-").FullName;
		public int PortSmtp { get; }
		public int PortPop3 { get; }

		public MailStandIn() {
			PortSmtp=Start(_tcpListenerSmtp,ServeSmtp);
			PortPop3=Start(_tcpListenerPop3,ServePop3);
		}

		public void Dispose() {
			_tcpListenerSmtp.Stop();
			_tcpListenerPop3.Stop();
			lock(_lock) {//nobody is writing
				Directory.Delete(Folder,recursive:true);
			}
		}

		private static int Start(TcpListener tcpListener,Action<StreamReader,StreamWriter> actionServe) {
			tcpListener.Start();
			_=Task.Run(async () => {
				while(true) {
					TcpClient tcpClient;
					try {
						tcpClient=await tcpListener.AcceptTcpClientAsync().ConfigureAwait(false);
					}
					catch(Exception ex) when(ex is ObjectDisposedException || ex is SocketException || ex is InvalidOperationException) {
						return;//stopped
					}
					new Thread(() => Serve(tcpClient,actionServe)) { IsBackground=true }.Start();
				}
			});
			return ((IPEndPoint)tcpListener.LocalEndpoint).Port;
		}

		private static void Serve(TcpClient tcpClient,Action<StreamReader,StreamWriter> actionServe) {
			using(tcpClient) {
				try {
					using NetworkStream networkStream=tcpClient.GetStream();
					using StreamReader streamReader=new StreamReader(networkStream,_encoding);
					using StreamWriter streamWriter=new StreamWriter(networkStream,_encoding) { NewLine="\r\n",AutoFlush=true };
					actionServe(streamReader,streamWriter);
				}
				catch(IOException) {
					//The other side has gone: that ends this connection and nothing else.
				}
			}
		}

		private void ServeSmtp(StreamReader streamReader,StreamWriter streamWriter) {
			string from="";
			List<string> listTo=new List<string>();
			streamWriter.WriteLine("220 localhost ready");
			while(streamReader.ReadLine() is string line) {
				string command=line.ToUpperInvariant();
				if(command.StartsWith("EHLO",StringComparison.Ordinal)) {
					streamWriter.WriteLine("250-localhost");
					streamWriter.WriteLine("250 8BITMIME");
				}
				else if(command.StartsWith("MAIL FROM:",StringComparison.Ordinal)) {
					from=GetAddress(line);
					listTo.Clear();
					streamWriter.WriteLine("250 Sender taken");
				}
				else if(command.StartsWith("RCPT TO:",StringComparison.Ordinal)) {
					string to=GetAddress(line);
					if(to.StartsWith("taken",StringComparison.OrdinalIgnoreCase) || to.StartsWith("doubt",StringComparison.OrdinalIgnoreCase)) {
						listTo.Add(to);
						streamWriter.WriteLine("250 Recipient taken");
					}
					else {
						Write(null,from,new[] { to },"refused");
						streamWriter.WriteLine("550 No such recipient here");
					}
				}
				else if(command=="DATA") {
					if(listTo.Count==0) {
						streamWriter.WriteLine("503 No recipient");
						continue;
					}
					streamWriter.WriteLine("354 Go on");
					StringBuilder stringBuilder=new StringBuilder();
					while(streamReader.ReadLine() is string lineOfText && lineOfText!=".") {
						stringBuilder.Append(lineOfText.StartsWith(".",StringComparison.Ordinal) ? lineOfText.Substring(1) : lineOfText).Append("\r\n");
					}
					bool isInDoubt=listTo.Any(x => x.StartsWith("doubt",StringComparison.OrdinalIgnoreCase));
					Write(stringBuilder.ToString(),from,listTo,isInDoubt ? "in doubt" : "taken");
					if(isInDoubt) {
						return;//the connection ends without an answer
					}
					streamWriter.WriteLine("250 Taken");
				}
				else if(command=="QUIT") {
					streamWriter.WriteLine("221 Bye");
					return;
				}
				else {
					streamWriter.WriteLine(command=="RSET" || command=="NOOP" || command.StartsWith("HELO",StringComparison.Ordinal) ? "250 localhost" : "502 Not known here");
				}
			}
		}

		private static string GetAddress(string line) {
			int start=line.IndexOf('<');
			int end=line.IndexOf('>');
			return start<0 || end<start ? "" : line.Substring(start+1,end-start-1);
		}

		private void Write(string? message,string from,IEnumerable<string> to,string outcome) {
			lock(_lock) {
				if(!Directory.Exists(Folder)) {
					return;//the run is over
				}
				string path=Path.Combine(Folder,(++_count).ToString("0000",CultureInfo.InvariantCulture));
				if(message!=null) {
					File.WriteAllText(path+".eml",message,_encoding);
				}
				File.WriteAllText(path+".json",JsonSerializer.Serialize(new { from,to=to.ToArray(),outcome }));
			}
		}

		///<summary>Any password but "wrong" is right. Nothing is deleted: who reads twice sees them twice.</summary>
		private static void ServePop3(StreamReader streamReader,StreamWriter streamWriter) {
			streamWriter.WriteLine("+OK ready");
			while(streamReader.ReadLine() is string line) {
				string[] arrayParts=line.Split(' ');
				int index=arrayParts.Length>1 && int.TryParse(arrayParts[1],NumberStyles.None,CultureInfo.InvariantCulture,out int number) && number>=1 && number<=_arrayMessages.Length ? number-1 : -1;
				switch(arrayParts[0].ToUpperInvariant()) {
					case "PASS":
						streamWriter.WriteLine(arrayParts.ElementAtOrDefault(1)=="wrong" ? "-ERR Not this password" : "+OK");
						break;
					case "CAPA":
						WriteLines(streamWriter,new[] { "USER","UIDL","TOP" });
						break;
					case "STAT":
						streamWriter.WriteLine("+OK "+_arrayMessages.Length+" "+_arrayMessages.Sum(x => x.Length));
						break;
					case "LIST" when arrayParts.Length==1:
						WriteLines(streamWriter,_arrayMessages.Select((x,i) => (i+1)+" "+x.Length));
						break;
					case "LIST" when index>=0:
						streamWriter.WriteLine("+OK "+(index+1)+" "+_arrayMessages[index].Length);
						break;
					case "UIDL" when arrayParts.Length==1:
						WriteLines(streamWriter,_arrayMessages.Select((x,i) => (i+1)+" trial-"+(i+1)));
						break;
					case "UIDL" when index>=0:
						streamWriter.WriteLine("+OK "+(index+1)+" trial-"+(index+1));
						break;
					case "RETR" when index>=0:
						WriteLines(streamWriter,_arrayMessages[index].TrimEnd('\r','\n').Split("\r\n"));
						break;
					case "TOP" when index>=0:
						WriteLines(streamWriter,_arrayMessages[index].Substring(0,_arrayMessages[index].IndexOf("\r\n\r\n",StringComparison.Ordinal)).Split("\r\n").Append(""));
						break;
					case "QUIT":
						streamWriter.WriteLine("+OK Bye");
						return;
					default:
						streamWriter.WriteLine(new[] { "USER","NOOP","RSET" }.Contains(arrayParts[0].ToUpperInvariant()) ? "+OK" : "-ERR Not known here");
						break;
				}
			}
		}

		private static void WriteLines(StreamWriter streamWriter,IEnumerable<string> lines) {
			streamWriter.WriteLine("+OK");
			foreach(string line in lines) {
				streamWriter.WriteLine(line.StartsWith(".",StringComparison.Ordinal) ? "."+line : line);
			}
			streamWriter.WriteLine(".");
		}
	}
}
