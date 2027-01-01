// MA-ROUTE-2 (docs/specs/api-setup-lists-2.md, section 7): what the setup windows share once their lists are saved through the OpenPMS API: a refusal shown
// with the window left open and its row as it is stored, and this computer's lists refreshed without a signal of the program's own.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.SetupLists;

namespace OpenPmsDental {
	public static class SetupListsL {
		private static readonly MethodInfo _methodInfoClone=typeof(object).GetMethod("MemberwiseClone",BindingFlags.NonPublic|BindingFlags.Instance)!;

		///<summary>Tests only: takes the text of a refusal instead of the message box.</summary>
		public static Action<string>? ActionShowOverride { get; set; }
		///<summary>Tests only: answers a question instead of the message box.</summary>
		public static Func<string,bool>? FuncAskOverride { get; set; }
		///<summary>Tests only: types what a save needs again (the text above, and the labels) instead of the window; null is Cancel.</summary>
		public static Func<string,IReadOnlyList<string>,IReadOnlyList<string>?>? FuncTypeAgainOverride { get; set; }
		private const string REASON_STORED_HOST_KEY="stored_host_key";
		private const string REASON_USERS_TYPE_AGAIN="users_type_again";

		///<summary>Runs a save. A refusal of the OpenPMS API is shown and false is returned: the caller stays open. row, when given with the row as it was
		///loaded, gets its values back, since it is often the list's own object: nothing unsaved is shown as saved. Without the API nothing here changes
		///what a save does.</summary>
		public static bool TrySave(Action actionSave,TableBase? row=null,TableBase? rowOld=null) {
			try {
				actionSave();
				return true;
			}
			catch(ApiException ex) {
				if(row!=null && rowOld!=null) {
					Restore(row,rowOld);
				}
				if(!(ex is ApiConfirmDeclinedException)) {//the user answered No, and knows
					ShowRefusal(ex);
				}
				return false;
			}
		}

		///<summary>Runs a read that staff wait for: through the API (isByApi) under the progress window, else at once. False, having said why, when there is no answer, or when it was cancelled; the caller takes the
		///result only when this is true, for after a Cancel the read may still be at work.</summary>
		public static bool TryRead(bool isByApi,Action actionRead) {
			if(!isByApi) {
				actionRead();
				return true;
			}
			ApiException? apiException=null;
			ProgressWin progressWin=new ProgressWin();
			progressWin.ActionMain=() => {
				try {
					actionRead();
				}
				catch(ApiException ex) {
					apiException=ex;
				}
			};
			progressWin.ShowDialog();
			if(apiException!=null) {
				ShowRefusal(apiException);
			}
			return apiException==null && !progressWin.IsCancelled;
		}

		///<summary>Runs the writes of a program link's setup window as one save of that link (ProgramLinkSave.Run). Refused, the refusal is shown, program is as
		///it was, and false is returned: the window stays open and Save can be pressed again.</summary>
		public static bool TrySaveProgramLink(Program program,Action actionWrites) {
			return TrySaveProgramLink(program,actionWrites,out _);
		}

		///<summary>isLoggedByApi: the API wrote the lines of this window in the security log with the save; the window writes them itself otherwise. True as well when nothing was
		///changed: then nothing is sent, and there is no line.</summary>
		public static bool TrySaveProgramLink(Program program,Action actionWrites,out bool isLoggedByApi) {
			bool isByApi=false;
			bool isSaved=TrySave(() => isByApi=ProgramLinkSave.Run(program,actionWrites,Confirm,AskSecrets),program,Copy(program));
			isLoggedByApi=isByApi;
			return isSaved;
		}

		///<summary>The same for writes of a link of which the window has the number alone.</summary>
		public static bool TrySaveProgramLink(long programNum,Action actionWrites) {
			return TrySave(() => ProgramLinkSave.Run(programNum,actionWrites,Confirm,AskSecrets));
		}

		#region Typed again
		///<summary>Asks for each password that a save needs again because the address of its server is changed (SecretsAgain.Save), in one window. Null: Cancel.</summary>
		public static IReadOnlyList<string>? AskSecrets(IReadOnlyList<SecretNeeded> listNeeded) {
			bool hasClinics=listNeeded.Any(x => x.ClinicNum!=0);
			string getLabel(SecretNeeded secretNeeded) {
				string name=secretNeeded.Name=="SftpPassword" ? Lans.g("SetupListsL","SFTP password") : secretNeeded.Name;//the name of a member; any other is a setting's own, for staff
				if(!hasClinics) {
					return name;
				}
				return name+" ("+(secretNeeded.ClinicNum==0 ? Lans.g("SetupListsL","practice") : Clinics.GetAbbr(secretNeeded.ClinicNum))+")";
			}
			return TypeAgain(Lans.g("SetupListsL","The address of a server is changed. The stored password is not sent to another server by itself: please type it again. It may be the same one."),
				listNeeded.Select(x => (getLabel(x),true)).ToList());
		}

		///<summary>One window with text and a box for each label; every one must be filled. Null: Cancel.</summary>
		public static IReadOnlyList<string>? TypeAgain(string text,IReadOnlyList<(string label,bool isPassword)> listAsked) {
			if(FuncTypeAgainOverride!=null) {
				return FuncTypeAgainOverride(text,listAsked.Select(x => x.label).ToList());
			}
			List<string> listTyped=listAsked.Select(x => "").ToList();
			while(true) {
				InputBox inputBox=new InputBox(MakeTypeAgainParams(text,listAsked,listTyped));
				inputBox.SetTitle(Lans.g("SetupListsL","Type Again"));
				inputBox.ShowDialog();
				if(!inputBox.IsDialogOK) {
					return null;
				}
				listTyped=inputBox.ListControls.Select(x => x is WpfControls.UI.TextPassword textPassword ? textPassword.Text : ((WpfControls.UI.TextBox)x).Text).ToList();
				if(listTyped.All(x => x!="")) {
					return listTyped;
				}
				MsgBox.Show("SetupListsL","Please fill in every box.");
			}
		}

		public static List<InputBoxParam> MakeTypeAgainParams(string text,IReadOnlyList<(string label,bool isPassword)> listAsked,IReadOnlyList<string> listTyped) {
			return listAsked.Select((x,i) => new InputBoxParam { InputBoxType_=InputBoxType.TextBox,IsPassswordCharStar=x.isPassword,Text=listTyped[i],LabelText=(i==0 ? text+"\r\n\r\n" : "")+x.label }).ToList();
		}
		#endregion Typed again

		///<summary>A question the API asks before it saves a program link. True for Yes.</summary>
		private static bool Confirm(ApiException apiException) {
			string text=apiException.UserDetail!="" ? apiException.UserDetail : apiException.Message;
			if(apiException.ConfirmReason==REASON_STORED_HOST_KEY) {
				text=Lans.g("SetupListsL","The OpenPMS API will send this practice's files to the server at this address. A key of that server is stored already, but no administrator has accepted it yet:")
					+"\r\n\r\n"+text+"\r\n\r\n"
					+Lans.g("SetupListsL","Before you go on, the person who looks after the connection compares this fingerprint, character by character, with the one that the company who runs the server "
					+"gives them. Ask that company by telephone, at a number the practice has from its contract, or look on the company's own website; an e-mail is not enough.")+"\r\n\r\n"
					+Lans.g("SetupListsL","Are the two fingerprints the same? With No nothing is saved. If they are different, an administrator removes the stored key in SSH Host Keys.");
			}
			else if(apiException.ConfirmReason==REASON_USERS_TYPE_AGAIN) {
				text=Lans.g("SetupListsL","The address of the server is changed. The passwords that users have stored for it are not sent to another server: they are removed, and each user types theirs again in User "
					+"Settings, beside the program's button.")+"\r\n\r\n"+Lans.g("SetupListsL","Users with a stored password:")+" "+apiException.CountUsers+"\r\n\r\n"
					+Lans.g("SetupListsL","Save the new address and remove these passwords?");
			}
			return FuncAskOverride!=null ? FuncAskOverride(text) : MsgBox.Show(MsgBoxButtons.YesNo,text);
		}

		public static void ShowRefusal(ApiException apiException) {
			Tell(GetText(apiException));
		}

		///<summary>text: translated.</summary>
		public static void Tell(string text) {
			if(LogOffL.IsToldLater(text)) {
				return;
			}
			if(ActionShowOverride!=null) {
				ActionShowOverride(text);
				return;
			}
			MsgBox.Show(text);
		}

		///<summary>The API's words for staff: its sentence, and what it says of each field when that says more.</summary>
		public static string GetText(ApiException apiException) {
			List<string> listTexts=new List<string> { apiException.Message };
			//a word alone ("required") says nothing without the field
			listTexts.AddRange(apiException.FieldErrors.Where(x => !string.IsNullOrWhiteSpace(x.Message)).Select(x => x.Message.Trim().Contains(' ') || x.Field=="" ? x.Message : x.Field+": "+x.Message));
			if(apiException is ApiInUseException apiInUseException && apiInUseException.UsedBy.Count>0) {//Named on the screen alone, by the API's names for staff.
				listTexts.Add(SetupListsApi.GetNames(apiInUseException,6).TrimEnd());
			}
			return string.Join("\r\n",listTexts.Distinct(StringComparer.Ordinal));
		}

		///<summary>A copy of the row as it is now, for TrySave and for the business method's old row.</summary>
		public static T Copy<T>(T row) where T:TableBase {
			return (T)_methodInfoClone.Invoke(row,null)!;
		}

		private static void Restore(TableBase row,TableBase rowOld) {
			row.TakeColumnsNotKnown(rowOld);
			foreach(FieldInfo fieldInfo in TableColumns.GetFields(row.GetType())) {
				fieldInfo.SetValue(row,fieldInfo.GetValue(rowOld));
			}
		}

		///<summary>After a save of a setup list. Saved through the API, which signals the other computers itself: this computer's lists alone are read
		///again. Else DataValid.SetInvalid, as before.</summary>
		public static void SetInvalid(params InvalidType[] arrayInvalidTypes) {
			if(SetupListsApi.IsOn()) {
				DataValid.SetInvalidNoSignal(arrayInvalidTypes);
				return;
			}
			DataValid.SetInvalid(arrayInvalidTypes);
		}
	}
}
