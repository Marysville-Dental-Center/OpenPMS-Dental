// SPEED and READS-G, piece G9 (docs/specs/api-reads.md, section 15.1): a network's round trip between two programs of this computer, for ApiLatencyTests and
// ReadBudgetTests. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Runtime.CompilerServices;
using System.Threading;

namespace OpenPmsApi.Tests {
	///<summary>Passes bytes both ways between a client and a server of this computer (the fake API, MariaDB), counts the round trips (what the client sends after the server's last
	///answer) and adds LatencyMs to each and to each new connection.</summary>
	internal sealed class LatencyRelay:IDisposable {
		private readonly TcpListener _tcpListener=new TcpListener(IPAddress.Loopback,0);
		private readonly int _portServer;
		private readonly object _lock=new object();
		private readonly List<TcpClient> _listTcpClients=new List<TcpClient>();
		private volatile bool _isStopped;
		public double LatencyMs;
		public int Turns;
		public int Connections;
		public int Port => ((IPEndPoint)_tcpListener.LocalEndpoint).Port;

		public LatencyRelay(int portServer) {
			_portServer=portServer;
			_tcpListener.Start();
			new Thread(Accept) { IsBackground=true,Name="LatencyRelay" }.Start();
		}

		private void Accept() {
			while(!_isStopped) {
				TcpClient tcpClient;
				try {
					tcpClient=_tcpListener.AcceptTcpClient();
				}
				catch(Exception ex) when(ex is SocketException || ex is InvalidOperationException) {
					return;//stopped
				}
				Interlocked.Increment(ref Connections);
				Wait();
				TcpClient tcpClientServer=new TcpClient { NoDelay=true };
				tcpClient.NoDelay=true;
				tcpClientServer.Connect(IPAddress.Loopback,_portServer);
				lock(_lock) {
					_listTcpClients.Add(tcpClient);
					_listTcpClients.Add(tcpClientServer);
				}
				StrongBox<bool> hasAnswered=new StrongBox<bool>(true);
				new Thread(() => Copy(tcpClient,tcpClientServer,() => {
					if(hasAnswered.Value) {
						hasAnswered.Value=false;
						Interlocked.Increment(ref Turns);
						Wait();
					}
				})) { IsBackground=true }.Start();
				new Thread(() => Copy(tcpClientServer,tcpClient,() => hasAnswered.Value=true)) { IsBackground=true }.Start();
			}
		}

		private void Wait() {
			if(LatencyMs<=0) {
				return;
			}
			long ticksEnd=Stopwatch.GetTimestamp()+(long)(LatencyMs*Stopwatch.Frequency/1000);
			while(Stopwatch.GetTimestamp()<ticksEnd) {//Sleep is no finer than some milliseconds
				Thread.SpinWait(50);
			}
		}

		private static void Copy(TcpClient tcpClientFrom,TcpClient tcpClientTo,Action actionBefore) {
			byte[] arrayBuffer=new byte[65536];
			try {
				NetworkStream networkStreamFrom=tcpClientFrom.GetStream();
				NetworkStream networkStreamTo=tcpClientTo.GetStream();
				int count;
				while((count=networkStreamFrom.Read(arrayBuffer,0,arrayBuffer.Length))>0) {
					actionBefore();
					networkStreamTo.Write(arrayBuffer,0,count);
				}
			}
			catch(Exception ex) when(ex is IOException || ex is ObjectDisposedException || ex is InvalidOperationException) {
				Trace.WriteLine("The relay's connection ended: "+ex.GetType().Name);
			}
			tcpClientTo.Close();
		}

		public void Dispose() {
			_isStopped=true;
			_tcpListener.Stop();
			lock(_lock) {
				_listTcpClients.ForEach(x => x.Close());
			}
		}
	}
}
