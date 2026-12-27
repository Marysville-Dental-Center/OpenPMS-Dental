// OS-VENDOR (docs/specs/od-service-jobs-api.md, section 5): the program's way to the OpenPMS API's program links (Podium, CareCredit, PaySimple,
// Transworld). A call runs off the UI thread behind a progress window; a refusal, the API down, no API address or the program link not served is
// told to the user, and the caller gets nothing back. There is no other way to these vendors (the program's own calls are gone).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.ProgramLinks;

namespace OpenPmsDental {
	public static class ProgramLinksL {
		public const string MessageNoAddress="This computer has no OpenPMS API address (the connection settings tool, OpenPMS API), and the program "
			+"link's outside calls go through the OpenPMS API.";

		///<summary>A client for this sign-in's session, or null when this computer has no OpenPMS API address.</summary>
		public static ProgramLinksClient? CreateClient() {
			if(ApiConnection.GetAddress()==null) {
				return null;
			}
			return new ProgramLinksClient(ApiConnection.GetSession,ApiConnection.GetCapabilities);
		}

		///<summary>Runs func off the UI thread behind a progress window and returns true with its result; or tells the user why it could not be done
		///(action names it: "Sending the credentials") and returns false. With isQuiet, nothing is shown and the reason is returned in error.</summary>
		public static bool TryRun<T>(string waitMessage,string action,Func<ProgramLinksClient,T> func,out T result,out string error,bool isQuiet=false,Action<ApiException>? actionFailed=null)
		{
			result=default!;
			error="";
			ProgramLinksClient? programLinksClient=CreateClient();
			if(programLinksClient==null) {
				error=MessageNoAddress;
			}
			else {
				T resultRun=default!;
				ProgressWin progressWin=new ProgressWin();
				progressWin.ShowCancelButton=false;
				progressWin.StartingMessage=waitMessage;
				progressWin.ActionMain=() => {
					resultRun=func(programLinksClient);
				};
				try {
					progressWin.ShowDialog();
					result=resultRun;
					return true;
				}
				catch(ProgramLinkNotServedException ex) {
					error=ex.Message;
				}
				catch(ApiException ex) {
					ApiLog.Write(action+": "+ex.ToLogLine());
					error=ProgramLinkRules.GetRefusalText(ex,action);
					actionFailed?.Invoke(ex);
				}
			}
			if(!isQuiet) {
				MsgBox.Show(error);
			}
			return false;
		}

		///<summary>Reads the program link as the API serves it on a worker thread, for a setup window's credential states and status line. Never
		///throws: the link, or null with the reason ("" when it was read).</summary>
		public static System.Threading.Tasks.Task<(SystemProgramLink? link,string error)> ReadLinkAsync(ProgramLinkPart programLinkPart,long programNum) {
			ProgramLinksClient? programLinksClient=CreateClient();
			if(programLinksClient==null) {
				return System.Threading.Tasks.Task.FromResult<(SystemProgramLink?,string)>((null,MessageNoAddress));
			}
			return System.Threading.Tasks.Task.Run<(SystemProgramLink?,string)>(() => {
				try {
					return (programLinksClient.GetLink(programLinkPart,programNum),"");
				}
				catch(ProgramLinkNotServedException ex) {
					return (null,ex.Message);
				}
				catch(ApiException ex) {
					ApiLog.Write("Reading the program link "+programLinkPart.Feature+": "+ex.ToLogLine());
					return (null,ProgramLinkRules.GetRefusalText(ex,"Reading the program link"));
				}
			});
		}

		///<summary>TryRun for an action with no answer to use.</summary>
		public static bool TryRun(string waitMessage,string action,Action<ProgramLinksClient> action2,bool isQuiet=false) {
			return TryRun<bool>(waitMessage,action,x => { action2(x); return true; },out _,out _,isQuiet);
		}
	}
}
