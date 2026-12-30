// READS-L1 (docs/port-notes/READS-L1.md, "Credentials of program links"): what a bridge does to get the password of the program that it starts, when the OpenPMS API did not tell it with the settings.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.SetupLists;

namespace OpenPmsDental {
	public static class ProgramLinkCredentialsL {
		///<summary>Tests only: in place of the call behind its progress window, and of the message. While it is set, ShowForCard and ShowForRun ask without the progress window too.</summary>
		public static Func<Program,long,ProgramLinkCredentials>? FuncShowOverride;
		public static Action<string>? ActionMessageOverride;

		///<summary>Asks for the link's credentials behind a progress window. Null when there are none: the user was told why, and the other program is not started. The caller uses them at once and keeps
		///them nowhere.</summary>
		public static ProgramLinkCredentials? Show(Program program,long clinicNum) {
			return Show(program,() => FuncShowOverride!=null ? FuncShowOverride(program,clinicNum) : ProgramLinkCredentialCalls.Show(program.ProgramNum,clinicNum),null,out _);
		}

		///<summary>As Show, for one start of X-Charge with a saved card: with the card's token (CardToken). Null with isNotHeld: X-Charge doesn't hold the card, which is not told.</summary>
		public static ProgramLinkCredentials? ShowForCard(Program program,long clinicNum,long creditCardNum,out bool isNotHeld) {
			return Show(program,() => ProgramLinkCredentialCalls.Show(program.ProgramNum,clinicNum,creditCardNum:creditCardNum),ProgramLinkCredentialCalls.IsCardNotHeld,out isNotHeld);
		}

		///<summary>As Show, for a card transaction that was started and that this computer sends.</summary>
		public static ProgramLinkCredentials? ShowForRun(Program program,long clinicNum,long cardTransactionNum) {
			return Show(program,() => ProgramLinkCredentialCalls.Show(program.ProgramNum,clinicNum,cardTransactionNum:cardTransactionNum),null,out _);
		}

		///<summary>funcIsExpected: a refusal that the caller goes by, and nobody is told; null for none.</summary>
		private static ProgramLinkCredentials? Show(Program program,Func<ProgramLinkCredentials> funcShow,Func<ApiException,bool>? funcIsExpected,out bool isExpected) {
			ProgramLinkCredentials? programLinkCredentials=null;
			ApiException? apiException=null;
			isExpected=false;
			void Ask() {
				try {
					programLinkCredentials=funcShow();
				}
				catch(ApiException ex) {//caught here: ProgressWin throws the inner exception in its place
					apiException=ex;
				}
			}
			if(FuncShowOverride!=null) {
				Ask();
			}
			else {
				ProgressWin progressWin=new ProgressWin();
				progressWin.ShowCancelButton=false;//seconds at most
				progressWin.StartingMessage=Lans.g("ProgramLinks","Asking for the password of")+" "+program.ProgDesc+"...";
				progressWin.ActionMain=Ask;
				progressWin.ShowDialog();
			}
			if(apiException==null) {
				return programLinkCredentials;
			}
			if(funcIsExpected?.Invoke(apiException)==true) {
				isExpected=true;
				return null;
			}
			ApiLog.Write("READS-L1: the credentials of program link "+program.ProgramNum+" were not answered: "+apiException.ToLogLine());
			string message=program.ProgDesc+" "+Lans.g("ProgramLinks","was not started:")+" "+SetupListRefusal.GetText(apiException);
			if(ActionMessageOverride!=null) {
				ActionMessageOverride(message);
			}
			else {
				MsgBox.Show(message);
			}
			return null;
		}

		///<summary>A token for the address of a link that starts without one too: "" when there is none, which is logged only, since the other program then asks for its own sign-in.</summary>
		public static string GetTokenOrNone(Program program) {
			string token="";
			void Ask() {
				try {
					token=ProgramLinkCredentialCalls.GetToken(program.ProgramNum);
				}
				catch(ApiException ex) {
					ApiLog.Write("READS-L1: no token for program link "+program.ProgramNum+": "+ex.ToLogLine());
				}
			}
			if(FuncShowOverride!=null) {//tests: without the progress window
				Ask();
				return token;
			}
			ProgressWin progressWin=new ProgressWin();
			progressWin.ShowCancelButton=false;//seconds at most
			progressWin.StartingMessage=Lans.g("ProgramLinks","Signing in at")+" "+program.ProgDesc+"...";
			progressWin.ActionMain=Ask;
			progressWin.ShowDialog();
			return token;
		}

		///<summary>The password of a link that has one for the practice, as it is stored here or, when it was not told, as the API answers it. Null: the user was told why there is none.</summary>
		public static string? GetPassword(Program program,string propertyDesc) {
			return Get(program,propertyDesc,x => x.Password);
		}

		///<summary>As GetPassword, for a link that has a key.</summary>
		public static string? GetApiKey(Program program,string propertyDesc) {
			return Get(program,propertyDesc,x => x.ApiKey);
		}

		private static string? Get(Program program,string propertyDesc,Func<ProgramLinkCredentials,string?> funcGet) {
			if(!ProgramLinkCredentialCalls.IsNotTold(program.ProgramNum,propertyDesc,0)) {
				return CodeBase.Secrets.TryDecrypt(ProgramProperties.GetPropVal(program.ProgramNum,propertyDesc))??"";
			}
			ProgramLinkCredentials? programLinkCredentials=Show(program,Clinics.ClinicNum);
			return programLinkCredentials==null ? null : funcGet(programLinkCredentials)??"";
		}
	}
}
