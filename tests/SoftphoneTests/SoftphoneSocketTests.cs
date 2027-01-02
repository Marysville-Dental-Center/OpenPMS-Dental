// The sockets of the softphone (opms_sip.dll) during a call: bound to an address, it listens on no other one, neither for SIP nor for a call's audio.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace OpenPmsDentalBusiness.Softphone.Tests {
	using Task=System.Threading.Tasks.Task;

	[TestClass]
	public class SoftphoneSocketTests {
		private const int AF_INET=2;
		private const int UDP_TABLE_OWNER_PID=1;
		private const int TCP_TABLE_OWNER_PID_LISTENER=3;

		[DllImport("iphlpapi.dll")]
		private static extern int GetExtendedUdpTable(IntPtr table,ref int size,bool isSorted,int family,int tableClass,int reserved);

		[DllImport("iphlpapi.dll")]
		private static extern int GetExtendedTcpTable(IntPtr table,ref int size,bool isSorted,int family,int tableClass,int reserved);

		private delegate int TableReader(IntPtr table,ref int size);

		[TestMethod]
		[DataRow(SipTransportKind.Udp)]
		[DataRow(SipTransportKind.Tcp)]
		public async Task ACall_ListensOnlyOnTheAddressItIsBoundTo(SipTransportKind sipTransportKind) {
			using LiveSoftphone a=LiveSoftphone.Create("a");
			using LiveSoftphone b=LiveSoftphone.Create("b");
			List<string> listBefore=GetOtherListeners();
			await a.StartAsync(MakeOptions("alice",sipTransportKind));
			await b.StartAsync(MakeOptions("bob",sipTransportKind));
			SoftphoneCall call=await a.Engine.CallAsync("sip:bob@127.0.0.1:"+b.Engine.LocalPort+(sipTransportKind==SipTransportKind.Tcp ? ";transport=tcp" : ""),"5550101");
			SoftphoneCall incoming=await b.WaitForIncomingAsync();
			await b.Engine.AnswerAsync(incoming.CallId);
			await LiveSoftphone.WaitUntil(() => a.Call?.Status==SoftphoneCallStatus.Connected && b.Call?.Status==SoftphoneCallStatus.Connected,"connected");
			CollectionAssert.AreEqual(new List<string>(),GetOtherListeners().Except(listBefore).ToList(),"Windows' firewall asks about such a one, and others on the network reach it.");
			await a.Engine.HangupAsync(call.CallId);
			await LiveSoftphone.WaitUntil(() => a.Engine.Calls.Count==0 && b.Engine.Calls.Count==0,"both ended");
		}

		private static SoftphoneEngineOptions MakeOptions(string user,SipTransportKind sipTransportKind) {
			return new SoftphoneEngineOptions { Server="127.0.0.1",Port=5060,Transport=sipTransportKind,UserName=user,Password="",IsRegister=false,
				BindAddress="127.0.0.1",IsNullAudio=true,SrtpMode=SipSrtpMode.Off,IsSecureSignaling=false };
		}

		///<summary>This process's listeners on any address but this computer's own (127.x): "UDP 0.0.0.0:4000".</summary>
		private static List<string> GetOtherListeners() {
			List<string> listListeners=new List<string>();
			//MIB_UDPROW_OWNER_PID: address, port, process. MIB_TCPROW_OWNER_PID: state, address, port, remote address, remote port, process.
			listListeners.AddRange(Read("UDP",12,0,4,8,(IntPtr table,ref int size) => GetExtendedUdpTable(table,ref size,false,AF_INET,UDP_TABLE_OWNER_PID,0)));
			listListeners.AddRange(Read("TCP",24,4,8,20,(IntPtr table,ref int size) => GetExtendedTcpTable(table,ref size,false,AF_INET,TCP_TABLE_OWNER_PID_LISTENER,0)));
			return listListeners;
		}

		private static List<string> Read(string name,int sizeRow,int offsetAddress,int offsetPort,int offsetProcess,TableReader tableReader) {
			int size=0;
			tableReader(IntPtr.Zero,ref size);
			for(int i=0;i<5;i++) {
				size+=4096;//others open sockets meanwhile
				IntPtr table=Marshal.AllocHGlobal(size);
				try {
					if(tableReader(table,ref size)!=0) {
						continue;
					}
					List<string> listListeners=new List<string>();
					int count=Marshal.ReadInt32(table);
					for(int row=0;row<count;row++) {
						int offset=4+row*sizeRow;
						if(Marshal.ReadInt32(table,offset+offsetProcess)!=Environment.ProcessId) {
							continue;
						}
						IPAddress ipAddress=new IPAddress((long)(uint)Marshal.ReadInt32(table,offset+offsetAddress));
						if(!IPAddress.IsLoopback(ipAddress)) {
							listListeners.Add(name+" "+ipAddress+":"+(ushort)IPAddress.NetworkToHostOrder(Marshal.ReadInt16(table,offset+offsetPort)));
						}
					}
					return listListeners;
				}
				finally {
					Marshal.FreeHGlobal(table);
				}
			}
			throw new InvalidOperationException("Windows does not list the "+name+" listeners.");
		}
	}
}
