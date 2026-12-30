// READS-L1 (docs/port-notes/READS-L1.md, "What the program does when the server makes these calls"): a click on a telephone number while the OpenPMS API asks DentalTek to dial it. The window goes on at
// once; what went wrong is said when it is known.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Concurrent;
using CodeBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.SetupLists;
using Task=System.Threading.Tasks.Task;

namespace OpenPmsDental {
	public static class PhoneCallL {
		///<summary>Tests only: in place of the message.</summary>
		public static Action<string>? ActionMessageOverride;
		///<summary>The numbers that are being dialled: a second click on one, while nothing shows yet, is no second call.</summary>
		private static readonly ConcurrentDictionary<string,bool> _dictDialing=new ConcurrentDictionary<string,bool>();

		///<summary>Whether a number is being dialled or its message is still shown. For tests, which wait for the end.</summary>
		public static bool IsDialing => !_dictDialing.IsEmpty;

		///<summary>Dials, once. From a window's thread, which isn't kept waiting; the message comes on that thread. funcDialHere: dials from this computer with a token ("": as the Windows user) and says what
		///went wrong, "" for nothing. Never throws.</summary>
		public static async Task CallAsync(Program program,string phoneNumber,Func<string,string> funcDialHere) {
			if(!_dictDialing.TryAdd(phoneNumber,true)) {
				return;
			}
			try {
				string message;
				try {
					message=await Task.Run(() => Call(program,phoneNumber,funcDialHere));
				}
				catch(Exception ex) {
					FailureLog.Write("A call through program link "+program.ProgramNum+" ended with an error",ex);
					message=GetTextUnknown();
				}
				if(message=="") {
					return;
				}
				if(ActionMessageOverride!=null) {
					ActionMessageOverride(message);
					return;
				}
				MsgBox.Show(message);
			}
			finally {
				_dictDialing.TryRemove(phoneNumber,out _);
			}
		}

		private static string Call(Program program,string phoneNumber,Func<string,string> funcDialHere) {
			switch(PhoneCallCalls.Call(program.ProgramNum,phoneNumber,Guid.NewGuid().ToString("N"),out string text)) {
				case PhoneCallOutcome.Placed:
					return "";
				case PhoneCallOutcome.Refused:
					return Lans.g("DentalTek","Unable to place phone call.");
				case PhoneCallOutcome.NotSent:
					return Lans.g("DentalTek","Unable to place phone call.")+"\r\n"+text;
				case PhoneCallOutcome.ByWindowsUser:
					return funcDialHere("");
				case PhoneCallOutcome.ByLocalToken:
					return funcDialHere("premise");
				default:
					return GetTextUnknown();
			}
		}

		private static string GetTextUnknown() {
			return Lans.g("DentalTek","No clear answer came, so a phone may have rung already. Dial again only if none did.");
		}
	}
}
