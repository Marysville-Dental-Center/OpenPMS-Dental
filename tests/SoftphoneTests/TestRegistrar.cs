// A minimal SIP registrar for the softphone's tests (docs/specs/crm.md, section 4.1.7): UDP on 127.0.0.1, REGISTER only, digest MD5
// (RFC 2617 without qop) for one fictional account, the bindings it holds per contact. No phone system is needed.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading;

namespace OpenPmsDentalBusiness.Softphone.Tests {
	public sealed class TestRegistrar:IDisposable {
		public const string Realm="opms-test";
		private readonly UdpClient _udpClient;
		private readonly Thread _thread;
		///<summary>The accounts it knows: user name to password (one SIP device per workstation, or one shared).</summary>
		private readonly Dictionary<string,string> _dictAccounts=new Dictionary<string,string>(StringComparer.Ordinal);
		private readonly object _lock=new object();
		private readonly Dictionary<string,DateTime> _dictBindings=new Dictionary<string,DateTime>(StringComparer.Ordinal);
		private readonly List<string> _listRequests=new List<string>();
		private volatile bool _isStopped;
		private readonly string _nonce=Guid.NewGuid().ToString("N");

		///<summary>False: the registrar receives and never answers (a phone system that does not answer).</summary>
		public bool IsAnswering { get; set; }=true;

		public TestRegistrar(string user,string password):this(new[] { (user,password) }) {
		}

		public TestRegistrar((string user,string password)[] arrayAccounts) {
			foreach((string user,string password) in arrayAccounts) {
				_dictAccounts[user]=password;
			}
			_udpClient=new UdpClient(new IPEndPoint(IPAddress.Loopback,0));
			_thread=new Thread(Run) { IsBackground=true,Name="TestRegistrar" };
			_thread.Start();
		}

		public int Port => ((IPEndPoint)_udpClient.Client.LocalEndPoint!).Port;

		///<summary>The contacts registered now.</summary>
		public List<string> GetBindings() {
			lock(_lock) {
				return _dictBindings.Where(x => x.Value>DateTime.UtcNow).Select(x => x.Key).ToList();
			}
		}

		///<summary>The contacts registered now for user (the user part of the contact, as PJSIP writes it).</summary>
		public List<string> GetBindings(string user) {
			return GetBindings().Where(x => x.StartsWith("sip:"+user+"@",StringComparison.Ordinal)).ToList();
		}

		///<summary>Every request received, whole (the tests search them for the password).</summary>
		public List<string> GetRequests() {
			lock(_lock) {
				return _listRequests.ToList();
			}
		}

		public void Dispose() {
			_isStopped=true;
			_udpClient.Dispose();
			_thread.Join(2000);
		}

		private void Run() {
			while(!_isStopped) {
				IPEndPoint remote=new IPEndPoint(IPAddress.Any,0);
				byte[] arrayData;
				try {
					arrayData=_udpClient.Receive(ref remote);
				}
				catch(SocketException) {
					if(_isStopped) {
						return;
					}
					continue;//an ICMP port unreachable from an earlier answer
				}
				catch(ObjectDisposedException) {
					return;
				}
				string text=Encoding.UTF8.GetString(arrayData);
				lock(_lock) {
					_listRequests.Add(text);
				}
				if(!IsAnswering || !text.StartsWith("REGISTER ",StringComparison.Ordinal)) {
					continue;
				}
				string response=Answer(text);
				byte[] arrayResponse=Encoding.UTF8.GetBytes(response);
				try {
					_udpClient.Send(arrayResponse,arrayResponse.Length,remote);
				}
				catch(SocketException) {
				}
				catch(ObjectDisposedException) {
					return;
				}
			}
		}

		private string Answer(string request) {
			string[] arrayLines=request.Split(new[] { "\r\n" },StringSplitOptions.None);
			string requestUri=arrayLines[0].Split(' ')[1];
			List<string> listVia=arrayLines.Where(x => x.StartsWith("Via:",StringComparison.OrdinalIgnoreCase)).ToList();
			string from=Header(arrayLines,"From");
			string to=Header(arrayLines,"To");
			string callId=Header(arrayLines,"Call-ID");
			string cseq=Header(arrayLines,"CSeq");
			string contact=Header(arrayLines,"Contact");
			string expiresHeader=Header(arrayLines,"Expires");
			string authorization=Header(arrayLines,"Authorization");
			StringBuilder stringBuilder=new StringBuilder();
			if(authorization=="") {
				stringBuilder.Append("SIP/2.0 401 Unauthorized\r\n");
				AppendCommon(stringBuilder,listVia,from,to+";tag=reg1",callId,cseq);
				stringBuilder.Append("WWW-Authenticate: Digest realm=\""+Realm+"\", nonce=\""+_nonce+"\", algorithm=MD5\r\n");
				stringBuilder.Append("Content-Length: 0\r\n\r\n");
				return stringBuilder.ToString();
			}
			Dictionary<string,string> dictAuth=ParseDigest(authorization);
			dictAuth.TryGetValue("username",out string? user);
			if(user==null || !_dictAccounts.TryGetValue(user,out string? password)) {
				password=Guid.NewGuid().ToString("N");//an unknown user matches nothing
			}
			string ha1=Md5((user??"")+":"+Realm+":"+password);
			string ha2=Md5("REGISTER:"+(dictAuth.TryGetValue("uri",out string? uri) ? uri : requestUri));
			string expected=Md5(ha1+":"+_nonce+":"+ha2);
			bool isUserOk=user!=null && _dictAccounts.ContainsKey(user);
			bool isResponseOk=dictAuth.TryGetValue("response",out string? responseValue) && string.Equals(responseValue,expected,StringComparison.OrdinalIgnoreCase);
			if(!isUserOk || !isResponseOk) {
				stringBuilder.Append("SIP/2.0 403 Forbidden\r\n");
				AppendCommon(stringBuilder,listVia,from,to+";tag=reg1",callId,cseq);
				stringBuilder.Append("Content-Length: 0\r\n\r\n");
				return stringBuilder.ToString();
			}
			int expires=3600;
			int idxExpires=contact.IndexOf(";expires=",StringComparison.OrdinalIgnoreCase);
			if(idxExpires>=0) {
				string value=new string(contact.Substring(idxExpires+9).TakeWhile(char.IsDigit).ToArray());
				int.TryParse(value,NumberStyles.None,CultureInfo.InvariantCulture,out expires);
			}
			else if(expiresHeader!="") {
				int.TryParse(expiresHeader,NumberStyles.None,CultureInfo.InvariantCulture,out expires);
			}
			string contactUri=contact;
			int idxLt=contact.IndexOf('<');
			int idxGt=contact.IndexOf('>');
			if(idxLt>=0 && idxGt>idxLt) {
				contactUri=contact.Substring(idxLt+1,idxGt-idxLt-1);
			}
			lock(_lock) {
				if(contact=="*" || expires==0) {
					_dictBindings.Remove(contactUri);
				}
				else if(contactUri!="") {
					_dictBindings[contactUri]=DateTime.UtcNow.AddSeconds(Math.Min(expires,3600));
				}
			}
			stringBuilder.Append("SIP/2.0 200 OK\r\n");
			AppendCommon(stringBuilder,listVia,from,to+";tag=reg1",callId,cseq);
			if(expires>0 && contactUri!="") {
				stringBuilder.Append("Contact: <"+contactUri+">;expires="+expires.ToString(CultureInfo.InvariantCulture)+"\r\n");
			}
			stringBuilder.Append("Content-Length: 0\r\n\r\n");
			return stringBuilder.ToString();
		}

		private static void AppendCommon(StringBuilder stringBuilder,List<string> listVia,string from,string to,string callId,string cseq) {
			foreach(string via in listVia) {
				stringBuilder.Append(via+"\r\n");
			}
			stringBuilder.Append("From: "+from+"\r\n");
			stringBuilder.Append("To: "+to+"\r\n");
			stringBuilder.Append("Call-ID: "+callId+"\r\n");
			stringBuilder.Append("CSeq: "+cseq+"\r\n");
		}

		private static string Header(string[] arrayLines,string name) {
			string? line=arrayLines.FirstOrDefault(x => x.StartsWith(name+":",StringComparison.OrdinalIgnoreCase));
			return line==null ? "" : line.Substring(name.Length+1).Trim();
		}

		private static Dictionary<string,string> ParseDigest(string authorization) {
			Dictionary<string,string> dict=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
			string text=authorization.StartsWith("Digest ",StringComparison.OrdinalIgnoreCase) ? authorization.Substring(7) : authorization;
			foreach(string part in text.Split(',')) {
				int idx=part.IndexOf('=');
				if(idx<0) {
					continue;
				}
				dict[part.Substring(0,idx).Trim()]=part.Substring(idx+1).Trim().Trim('"');
			}
			return dict;
		}

		private static string Md5(string text) {
#pragma warning disable CA5351 // SIP digest authentication is MD5 (RFC 2617); a test registrar only.
			using MD5 md5=MD5.Create();
			byte[] arrayHash=md5.ComputeHash(Encoding.UTF8.GetBytes(text));
#pragma warning restore CA5351
			return string.Concat(arrayHash.Select(x => x.ToString("x2",CultureInfo.InvariantCulture)));
		}
	}
}
