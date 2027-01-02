// MA-ROUTE-PROC (docs/specs/api-procedures.md, 5.1): a question the OpenPMS API asks back while it saves procedures, shown as the program asked it: an auto
// code's suggestion in its own window, every other one as Yes and No in the program's words.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Procs;

namespace OpenPmsDental {
	public static class ProceduresQuestionL {
		///<summary>Asks for a save of patient's procedures. funcGetProcedure: the procedure an auto code's question is about, by its place in the request (from 0; 0
		///for a save of one). The answer's value, or null when the user goes back: for a code the practice requires that was not taken, too.</summary>
		public static Func<ApiQuestion,string?> For(Patient patient,Func<int,Procedure> funcGetProcedure) {
			return apiQuestion => {
				if(apiQuestion.Code==ProcedureCalls.CodeNoteMerge) {
					return null;//the window shows Procedure Note Merge itself
				}
				if(apiQuestion.Code==OpenPmsDentalBusiness.Api.Ledger.EnteredAgain.CodeEnteredAgain) {
					return ClaimsApiQuestionL.AskLabels(apiQuestion);//as Payment asks it
				}
				if(apiQuestion.Code!=ProcedureCalls.CodeAutoCode || apiQuestion.CodeNum==0) {
					return MessageBox.Show(apiQuestion.Text,"",MessageBoxButtons.YesNo,MessageBoxIcon.None,
						QuestionDefaults.IsNo(apiQuestion.Code) ? MessageBoxDefaultButton.Button2 : MessageBoxDefaultButton.Button1)==DialogResult.Yes ? ProcedureCalls.Yes : ProcedureCalls.No;
				}
				Procedure procedure=funcGetProcedure(Math.Max(apiQuestion.Entry,0));
				FrmAutoCodeLessIntrusive frmAutoCodeLessIntrusive=new FrmAutoCodeLessIntrusive(patient,procedure.Copy(),ProcedureCodes.GetProcCode(procedure.CodeNum),
					apiQuestion.CodeNum,null,null,null,null,null);
				if(frmAutoCodeLessIntrusive.ShowDialog()) {
					return ProcedureCalls.Yes;
				}
				return PrefC.GetBool(PrefName.ProcEditRequireAutoCodes) ? null : ProcedureCalls.No;
			};
		}

		///<summary>Runs a save. A refusal of the OpenPMS API is shown and false is returned: the caller stays open. row, when given with the row as it was loaded, gets its
		///values back, since it is often the list's own object.</summary>
		public static bool TrySave(IWin32Window? owner,Action actionSave,TableBase? row=null,TableBase? rowOld=null) {
			try {
				actionSave();
				return true;
			}
			catch(ApiException ex) {
				if(row!=null && rowOld!=null) {
					foreach(FieldInfo fieldInfo in row.GetType().GetFields(BindingFlags.Public|BindingFlags.Instance)) {
						fieldInfo.SetValue(row,fieldInfo.GetValue(rowOld));
					}
				}
				ShowRefusal(owner,ex);
				return false;
			}
		}

		///<summary>After a save of procedure codes or code groups. The API signals the other computers itself: this computer's lists alone are read again. Else
		///DataValid.SetInvalid, as before.</summary>
		public static void SetInvalid(params InvalidType[] arrayInvalidTypes) {
			if(ProceduresArea.IsOn()) {
				DataValid.SetInvalidNoSignal(arrayInvalidTypes);
				return;
			}
			DataValid.SetInvalid(arrayInvalidTypes);
		}

		///<summary>The codes of an import the API did not take.</summary>
		public static void ShowCodesRefused(IReadOnlyList<string> listRefused) {
			if(listRefused.Count==0) {
				return;
			}
			using MsgBoxCopyPaste msgBoxCopyPaste=new MsgBoxCopyPaste(Lan.g("FormProcCodes","These codes were not imported:")+"\r\n"+string.Join("\r\n",listRefused));
			msgBoxCopyPaste.ShowDialog();
		}

		///<summary>Shows a refusal; nothing for a save the user stopped.</summary>
		public static void ShowRefusal(IWin32Window? owner,ApiException apiException) {
			string text=ProcedureCalls.GetUserText(apiException);
			if(text!="" && !LogOffL.IsToldLater(text)) {
				MessageBox.Show(owner,text);
			}
		}
	}
}
