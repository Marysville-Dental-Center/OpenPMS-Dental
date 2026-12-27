// A relay between the program and the local test database that counts what a network would make the program wait for. Every time the program
// sends something after the server's last answer is one round trip (a turn); messages sent together count once. Each command is kept with its
// text, its round trips and the bytes both ways. LatencyMs adds a network's round trip to every turn and to each new connection.
// Only 127.0.0.1 on both sides, without TLS (the program connects to this computer without it), and only the local test server.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;

namespace PerfTests {
	///<summary>One command the program sent, or the opening of a connection.</summary>
	public class WireCommand {
		///<summary>Connect (TCP and log-on), Reset, Query, Ping, UseDb, Quit or the command's number.</summary>
		public string Kind;
		public string Sql="";
		public int ConnectionId;
		public long TicksStart;
		public long TicksEnd;
		public int Turns;
		public long BytesSent;
		public long BytesReceived;

		public double Ms {
			get { return TicksEnd==0 ? 0 : (TicksEnd-TicksStart)*1000.0/Stopwatch.Frequency; }
		}
	}

	public sealed class WireProxy:IDisposable {
		private readonly TcpListener _tcpListener;
		private readonly object _lock=new object();
		private readonly List<WireCommand> _listCommands=new List<WireCommand>();
		private readonly List<TcpClient> _listClients=new List<TcpClient>();
		private int _countConnections;
		///<summary>Connections open now, and the most at one time since the last ResetPeak.</summary>
		private int _countOpen;
		private int _countOpenPeak;
		private volatile bool _isStopped;
		private long _ticksLast;
		///<summary>The round trip added to each turn, in ms.</summary>
		public double LatencyMs;
		///<summary>When the server answers a command whose text holds this, the connection breaks in place of the answer: the server did the work, the program does not
		///know. Null: never.</summary>
		public volatile string BreakAnswerTo;

		public WireProxy() {
			_tcpListener=new TcpListener(IPAddress.Loopback,0);
			_tcpListener.Start();
			Thread thread=new Thread(Accept) { IsBackground=true,Name="WireProxy" };
			thread.Start();
		}

		public int Port {
			get { return ((IPEndPoint)_tcpListener.LocalEndpoint).Port; }
		}

		public int CountCommands {
			get {
				lock(_lock) {
					return _listCommands.Count;
				}
			}
		}

		public (int open,int peak) ResetPeak() {
			lock(_lock) {
				(int open,int peak)=(_countOpen,_countOpenPeak);
				_countOpenPeak=_countOpen;
				return (open,peak);
			}
		}

		private void CountOpen(int change) {
			lock(_lock) {
				_countOpen+=change;
				_countOpenPeak=Math.Max(_countOpenPeak,_countOpen);
			}
		}

		public List<WireCommand> GetFrom(int index) {
			lock(_lock) {
				return _listCommands.Skip(index).ToList();
			}
		}

		///<summary>Milliseconds since anything last passed.</summary>
		public double MsQuiet {
			get { return (Stopwatch.GetTimestamp()-Interlocked.Read(ref _ticksLast))*1000.0/Stopwatch.Frequency; }
		}

		public void Dispose() {
			_isStopped=true;
			_tcpListener.Stop();
			lock(_lock) {
				_listClients.ForEach(x => x.Dispose());
			}
		}

		private void Accept() {
			while(!_isStopped) {
				TcpClient tcpClient;
				try {
					tcpClient=_tcpListener.AcceptTcpClient();
				}
				catch(Exception ex) when(ex is SocketException || ex is ObjectDisposedException || ex is InvalidOperationException) {
					return;//stopped
				}
				long ticksStart=Stopwatch.GetTimestamp();
				TcpClient tcpClientServer=new TcpClient();
				tcpClientServer.Connect(IPAddress.Loopback,3306);
				tcpClient.NoDelay=true;
				tcpClientServer.NoDelay=true;
				Connection connection=new Connection(this,tcpClient.GetStream(),tcpClientServer.GetStream(),Interlocked.Increment(ref _countConnections),ticksStart);
				lock(_lock) {
					_listClients.Add(tcpClient);
					_listClients.Add(tcpClientServer);
				}
				new Thread(() => connection.PumpUp()) { IsBackground=true,Name="WireProxy up" }.Start();
				new Thread(() => connection.PumpDown()) { IsBackground=true,Name="WireProxy down" }.Start();
			}
		}

		private void Add(WireCommand wireCommand) {
			lock(_lock) {
				_listCommands.Add(wireCommand);
			}
		}

		///<summary>Waits exactly: sleeps while more than 2 ms are left, then spins.</summary>
		private static void WaitUntil(long ticksEnd) {
			while(true) {
				double msLeft=(ticksEnd-Stopwatch.GetTimestamp())*1000.0/Stopwatch.Frequency;
				if(msLeft<=0) {
					return;
				}
				if(msLeft>17) {
					Thread.Sleep((int)msLeft-16);
				}
				else {
					Thread.SpinWait(50);
				}
			}
		}

		private class Connection {
			private readonly WireProxy _wireProxy;
			private readonly NetworkStream _streamProgram;
			private readonly NetworkStream _streamServer;
			private readonly int _id;
			private readonly object _lockState=new object();
			private WireCommand _wireCommand;
			///<summary>True once the server sent something since the program last did: the next message of the program is a new turn.</summary>
			private bool _hasServerSpoken=true;
			private readonly MemoryStream _memoryStream=new MemoryStream();
			private bool _isLoggedOn;

			internal Connection(WireProxy wireProxy,NetworkStream streamProgram,NetworkStream streamServer,int id,long ticksStart) {
				_wireProxy=wireProxy;
				_streamProgram=streamProgram;
				_streamServer=streamServer;
				_id=id;
				//The TCP connection itself is one round trip before the server's greeting.
				_wireCommand=new WireCommand { Kind="Connect",ConnectionId=id,TicksStart=ticksStart,Turns=1 };
				_wireProxy.Add(_wireCommand);
				_wireProxy.CountOpen(1);
			}

			internal void PumpUp() {
				if(_wireProxy.LatencyMs>0) {
					WaitUntil(Stopwatch.GetTimestamp()+(long)(_wireProxy.LatencyMs*Stopwatch.Frequency/1000));
				}
				byte[] arrayBuffer=new byte[65536];
				try {
					while(true) {
						int count=_streamProgram.Read(arrayBuffer,0,arrayBuffer.Length);
						if(count<=0) {
							break;
						}
						long ticks=Stopwatch.GetTimestamp();
						Interlocked.Exchange(ref _wireProxy._ticksLast,ticks);
						bool isTurn;
						lock(_lockState) {
							isTurn=_hasServerSpoken;
							_hasServerSpoken=false;
							Parse(arrayBuffer,count,isTurn,ticks);
						}
						if(isTurn && _wireProxy.LatencyMs>0) {
							WaitUntil(ticks+(long)(_wireProxy.LatencyMs*Stopwatch.Frequency/1000));
						}
						_streamServer.Write(arrayBuffer,0,count);
					}
				}
				catch(Exception ex) when(ex is IOException || ex is ObjectDisposedException) {
					//One side closed.
				}
				Close();
			}

			internal void PumpDown() {
				byte[] arrayBuffer=new byte[262144];
				try {
					while(true) {
						int count=_streamServer.Read(arrayBuffer,0,arrayBuffer.Length);
						if(count<=0) {
							break;
						}
						string breakAnswerTo=_wireProxy.BreakAnswerTo;
						lock(_lockState) {
							if(breakAnswerTo!=null && _wireCommand.Sql.Contains(breakAnswerTo,StringComparison.Ordinal)) {
								break;
							}
							_hasServerSpoken=true;
							_wireCommand.BytesReceived+=count;
							_wireCommand.TicksEnd=Stopwatch.GetTimestamp();
							Interlocked.Exchange(ref _wireProxy._ticksLast,_wireCommand.TicksEnd);
						}
						_streamProgram.Write(arrayBuffer,0,count);
					}
				}
				catch(Exception ex) when(ex is IOException || ex is ObjectDisposedException) {
					//One side closed.
				}
				Close();
			}

			private int _isClosed;

			private void Close() {//both pumps end here
				if(Interlocked.Exchange(ref _isClosed,1)==0) {
					_wireProxy.CountOpen(-1);
				}
				_streamProgram.Dispose();
				_streamServer.Dispose();
			}

			///<summary>Reads the whole packets that came: 3 bytes length, 1 byte number (0 starts a command), the content. The turn belongs to the
			///first command of what was sent together.</summary>
			private void Parse(byte[] arrayBuffer,int count,bool isTurn,long ticks) {
				bool isTurnGiven=!isTurn;
				_memoryStream.Write(arrayBuffer,0,count);
				byte[] arrayAll=_memoryStream.GetBuffer();
				int length=(int)_memoryStream.Length;
				int position=0;
				while(length-position>=4) {
					int size=arrayAll[position]|arrayAll[position+1]<<8|arrayAll[position+2]<<16;
					if(length-position<4+size) {
						break;
					}
					bool isCommand=arrayAll[position+3]==0 && _isLoggedOn && size>0;
					if(isCommand) {
						int number=arrayAll[position+4];
						_wireCommand=new WireCommand { ConnectionId=_id,TicksStart=ticks,Kind=GetKind(number) };
						if(number==3 || number==22 || number==2) {
							_wireCommand.Sql=Encoding.UTF8.GetString(arrayAll,position+5,size-1);
						}
						_wireProxy.Add(_wireCommand);
					}
					if(!isTurnGiven && _wireCommand.Kind!="Quit") {//nobody waits for an answer to Quit
						_wireCommand.Turns++;
						isTurnGiven=true;
					}
					_wireCommand.BytesSent+=4+size;
					if(!_isLoggedOn) {
						_isLoggedOn=true;//the answer to the greeting; what follows until the first command (number 0) belongs to the log-on
					}
					position+=4+size;
				}
				if(!isTurnGiven && _wireCommand.Kind!="Quit") {//a part of a larger packet
					_wireCommand.Turns++;
				}
				byte[] arrayRest=new byte[length-position];
				Array.Copy(arrayAll,position,arrayRest,0,arrayRest.Length);
				_memoryStream.SetLength(0);
				_memoryStream.Write(arrayRest,0,arrayRest.Length);
			}

			private static string GetKind(int number) {
				switch(number) {
					case 1: return "Quit";
					case 2: return "UseDb";
					case 3: return "Query";
					case 14: return "Ping";
					case 31: return "Reset";
					default: return "Command"+number;
				}
			}
		}
	}
}
