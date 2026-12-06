// What was typed or clicked as a number, made into the SIP address the softphone calls; and the caller's number and name read from an
// incoming call's address (docs/specs/crm.md, section 4.1.3).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Globalization;
using System.Text;

namespace OpenPmsDentalBusiness.Softphone {
	///<summary>Turns a phone number into the digits to dial and those into a SIP address on the phone system.</summary>
	public static class DialString {
		///<summary>The most digits a number may have.</summary>
		public const int MaxDigits=32;

		///<summary>The digits to dial for text: 0-9, * and # kept, a + kept only as the first character, the usual punctuation of a phone number
		///(space, -, ., (, ), /) dropped. Null when anything else is in it or nothing is left. 911 is a number like any other (owner: emergency
		///calling is the phone system's).</summary>
		public static string? Normalize(string? text) {
			if(string.IsNullOrWhiteSpace(text)) {
				return null;
			}
			StringBuilder stringBuilder=new StringBuilder();
			foreach(char c in text.Trim()) {
				if(c>='0' && c<='9' || c=='*' || c=='#') {
					stringBuilder.Append(c);
				}
				else if(c=='+' && stringBuilder.Length==0) {
					stringBuilder.Append(c);
				}
				else if(c==' ' || c=='-' || c=='.' || c=='(' || c==')' || c=='/' || c==' ') {
					continue;
				}
				else {
					return null;
				}
				if(stringBuilder.Length>MaxDigits+1) {
					return null;
				}
			}
			string digits=stringBuilder.ToString();
			if(digits.Length==0 || digits=="+") {
				return null;
			}
			return digits;
		}

		///<summary>The SIP address for digits (from Normalize) on the phone system: sip:digits@server:port, with ;transport=tcp or ;transport=tls
		///for those transports. An IPv6 address is put in brackets.</summary>
		public static string ToUri(string digits,string server,int port,SipTransportKind transport) {
			string host=server.Contains(":") && !server.StartsWith("[",StringComparison.Ordinal) ? "["+server+"]" : server;
			string uri="sip:"+digits+"@"+host+":"+port.ToString(CultureInfo.InvariantCulture);
			if(transport==SipTransportKind.Tcp) {
				uri+=";transport=tcp";
			}
			else if(transport==SipTransportKind.Tls) {
				uri+=";transport=tls";
			}
			return uri;
		}
	}

	///<summary>The caller's number and display name from the remote address of an incoming call, e.g. "Jane Doe" &lt;sip:5550123@pbx&gt;. The
	///address comes from the network: the number keeps 0-9, +, * and #; the name keeps printable characters; both are cut to 64 characters.</summary>
	public static class CallerId {
		public const int MaxLength=64;

		public static void Parse(string? remoteAddress,out string number,out string displayName) {
			number="";
			displayName="";
			if(string.IsNullOrEmpty(remoteAddress)) {
				return;
			}
			string text=remoteAddress.Length>512 ? remoteAddress.Substring(0,512) : remoteAddress;
			int idxAngle=text.IndexOf('<');
			string uri=text;
			if(idxAngle>=0) {
				string namePart=text.Substring(0,idxAngle).Trim();
				if(namePart.StartsWith("\"",StringComparison.Ordinal)) {
					int idxEnd=namePart.IndexOf('"',1);
					namePart=idxEnd>0 ? namePart.Substring(1,idxEnd-1) : namePart.Substring(1);
				}
				displayName=CleanName(namePart);
				int idxClose=text.IndexOf('>',idxAngle+1);
				uri=idxClose>idxAngle ? text.Substring(idxAngle+1,idxClose-idxAngle-1) : text.Substring(idxAngle+1);
			}
			string user=GetUserPart(uri.Trim());
			number=CleanNumber(user);
		}

		///<summary>The user part of sip:user@host, sips:user@host or tel:number; "" when there is none.</summary>
		private static string GetUserPart(string uri) {
			string rest;
			if(uri.StartsWith("sips:",StringComparison.OrdinalIgnoreCase)) {
				rest=uri.Substring(5);
			}
			else if(uri.StartsWith("sip:",StringComparison.OrdinalIgnoreCase)) {
				rest=uri.Substring(4);
			}
			else if(uri.StartsWith("tel:",StringComparison.OrdinalIgnoreCase)) {
				rest=uri.Substring(4);
				int idxParam=rest.IndexOf(';');
				return idxParam>=0 ? rest.Substring(0,idxParam) : rest;
			}
			else {
				return "";
			}
			int idxAt=rest.IndexOf('@');
			if(idxAt<0) {
				return "";
			}
			string user=rest.Substring(0,idxAt);
			int idxSemicolon=user.IndexOf(';');
			return idxSemicolon>=0 ? user.Substring(0,idxSemicolon) : user;
		}

		private static string CleanNumber(string user) {
			StringBuilder stringBuilder=new StringBuilder();
			foreach(char c in user) {
				if(c>='0' && c<='9' || c=='*' || c=='#' || c=='+' && stringBuilder.Length==0) {
					stringBuilder.Append(c);
				}
				else if(c=='-' || c=='.' || c=='(' || c==')' || c==' ') {
					continue;
				}
				else {
					return "";//not a phone number (a name or an extension word): shown as no number
				}
				if(stringBuilder.Length>=MaxLength) {
					break;
				}
			}
			return stringBuilder.ToString();
		}

		private static string CleanName(string name) {
			StringBuilder stringBuilder=new StringBuilder();
			foreach(char c in name) {
				if(char.IsControl(c) || char.GetUnicodeCategory(c)==UnicodeCategory.Format || char.IsSurrogate(c)) {
					continue;
				}
				stringBuilder.Append(c);
				if(stringBuilder.Length>=MaxLength) {
					break;
				}
			}
			return stringBuilder.ToString().Trim();
		}
	}
}
