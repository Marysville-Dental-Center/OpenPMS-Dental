// CLAIMS-MOVE-4 (docs/specs/claims-move-program.md, section 3): a question the OpenPMS API asks back while it writes the claims area (409
// question: the program's own prompt, such as a $0 procedure on a claim), shown to staff as the program showed it: OK and Cancel, Yes and No,
// or Yes, No and Cancel as a message box, any other choices as a list. Cancel stops the write; nothing is sent.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using PayPlan=OpenPmsDentalBusiness.PayPlan;

namespace OpenPmsDental {
	public static class ClaimsApiQuestionL {
		///<summary>CLAIMS-MOVE-13 (S16): sendClaims' question for a claim with ICD-9 codes (ClaimL's prompt; Yes or No).</summary>
		public const string CodeIcd9Codes="icd9_codes";
		///<summary>CLAIMS-MOVE-13 (e404dcf): the overpaid procedures' Warn (ClaimL.AreAllCreditsGreaterThanProcFees; Yes or No).</summary>
		public const string CodeOverpaidProcedures="overpaid_procedures";

		///<summary>Tests only: answers in place of the message box: its text, its buttons, their labels when they are the question's own (Yes, No), and its default button.</summary>
		public static Func<string,MessageBoxButtons,string[]?,MessageBoxDefaultButton,DialogResult>? FuncShowOverride { get; set; }

		private static DialogResult Show(ApiQuestion apiQuestion,MessageBoxButtons messageBoxButtons) {
			bool isDefaultNo=ApiClaims.IsQuestionDefaultNo(apiQuestion);
			MessageBoxDefaultButton messageBoxDefaultButton=isDefaultNo ? MessageBoxDefaultButton.Button2 : MessageBoxDefaultButton.Button1;
			if(FuncShowOverride!=null) {
				return FuncShowOverride(apiQuestion.Text,messageBoxButtons,null,messageBoxDefaultButton);
			}
			return MessageBox.Show(apiQuestion.Text,"",messageBoxButtons,MessageBoxIcon.None,messageBoxDefaultButton);
		}

		///<summary>MAY-BE-WITH-PAYER: a warning with the API's own words on the two buttons and No as the default. Its Yes, or null: then nothing is sent, and no answer goes to the API.
		///</summary>
		private static string? AskMayBeWithPayer(ApiQuestion apiQuestion) {
			string? labelYes=apiQuestion.Choices.FirstOrDefault(x => x.value==ApiClaims.ChoiceYes).label;
			string? labelNo=apiQuestion.Choices.FirstOrDefault(x => x.value!=ApiClaims.ChoiceYes).label;
			if(labelYes==null || labelNo==null) {
				return null;//no way to say yes, or none to say no: nothing is sent
			}
			string[] arrayLabels={ labelYes,labelNo };
			DialogResult dialogResult=FuncShowOverride!=null ? FuncShowOverride(apiQuestion.Text,MessageBoxButtons.YesNo,arrayLabels,MessageBoxDefaultButton.Button2)
				: UiMessageBox.ShowLabels(null,apiQuestion.Text,"",MessageBoxButtons.YesNo,arrayLabels,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2);
			return dialogResult==DialogResult.Yes ? ApiClaims.ChoiceYes : null;
		}

		///<summary>A question of the program's own whose choices are its buttons, with Cancel beside them, which is the default: nothing is decided by pressing Enter. Null for Cancel.</summary>
		public static string? AskLabels(ApiQuestion apiQuestion) {
			string[] arrayLabels={ apiQuestion.Choices[0].label,apiQuestion.Choices[1].label,Lan.g("FormUiMessageBox","Cancel") };
			DialogResult dialogResult=FuncShowOverride!=null ? FuncShowOverride(apiQuestion.Text,MessageBoxButtons.YesNoCancel,arrayLabels,MessageBoxDefaultButton.Button3)
				: UiMessageBox.ShowLabels(null,apiQuestion.Text,"",MessageBoxButtons.YesNoCancel,arrayLabels,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button3);
			return dialogResult==DialogResult.Yes ? apiQuestion.Choices[0].value : dialogResult==DialogResult.No ? apiQuestion.Choices[1].value : null;
		}

		///<summary>Asks the question; returns the chosen choice's value, or null when staff cancel.</summary>
		public static string? Ask(ApiQuestion apiQuestion) {
			if(apiQuestion.Code==ApiClaims.CodeMayBeWithPayer) {
				return AskMayBeWithPayer(apiQuestion);
			}
			if(apiQuestion.Code==OpenPmsDentalBusiness.Api.Ledger.EnteredAgain.CodeEnteredAgain) {
				return AskLabels(apiQuestion);
			}
			if(apiQuestion.Code==ClaimsPaymentRouted.CodeEraSupplemental && apiQuestion.Choices.Count==3) {//the same payment, an additional one, or Cancel
				return AskLabels(apiQuestion);
			}
			if(ClaimsNextInsurance.IsNextInsuranceQuestion(apiQuestion)) {
				return AskNextInsurance(apiQuestion);
			}
			if(apiQuestion.Code==ClaimsPaymentRouted.CodeInsurancePaymentPlan) {
				return AskInsurancePaymentPlan(apiQuestion);
			}
			if(apiQuestion.Code==CodeIcd9Codes) {//CLAIMS-MOVE-13 (S16): in the program's words, as ClaimL asks it
				string msgText=Lan.g("ContrAccount","There are ICD-9 codes attached to a procedure.  Would you like to send the claim without the ICD-9 codes? ");
				return ApiClaims.GetChoiceValue(apiQuestion,MessageBox.Show(msgText,"",MessageBoxButtons.YesNo)==DialogResult.Yes ? "Yes" : "No");
			}
			if(apiQuestion.Code==CodeOverpaidProcedures) {//CLAIMS-MOVE-13: as ClaimL asks it, OK and Cancel under its title (the API's list of procedures);
				//Cancel stops the save as the program's Cancel does: nothing is sent.
				if(MessageBox.Show(apiQuestion.Text,Lan.g("FormClaimPayTotal","Overpaid Procedure Warning"),MessageBoxButtons.OKCancel)!=DialogResult.OK) {
					return null;
				}
				return ApiClaims.GetChoiceValue(apiQuestion,"Yes");
			}
			switch(ApiClaims.GetQuestionButtons(apiQuestion)) {
				case ApiQuestionButtons.OkCancel:
					return Show(apiQuestion,MessageBoxButtons.OKCancel)==DialogResult.OK ? ApiClaims.GetChoiceValue(apiQuestion,"OK") : null;
				case ApiQuestionButtons.YesNo:
					return ApiClaims.GetChoiceValue(apiQuestion,Show(apiQuestion,MessageBoxButtons.YesNo)==DialogResult.Yes ? "Yes" : "No");
				case ApiQuestionButtons.YesNoCancel:
					DialogResult dialogResult=Show(apiQuestion,MessageBoxButtons.YesNoCancel);
					if(dialogResult==DialogResult.Cancel) {
						return null;
					}
					return ApiClaims.GetChoiceValue(apiQuestion,dialogResult==DialogResult.Yes ? "Yes" : "No");
			}
			InputBoxParam inputBoxParam=new InputBoxParam();
			inputBoxParam.InputBoxType_=InputBoxType.ComboSelect;
			inputBoxParam.LabelText=apiQuestion.Text;
			inputBoxParam.ListSelections=apiQuestion.Choices.Select(x => x.label).ToList();
			InputBox inputBox=new InputBox(inputBoxParam);
			inputBox.Text=Lan.g("ClaimL","Question");
			inputBox.ShowDialog();
			if(inputBox.IsDialogCancel || inputBox.SelectedIndex<0 || inputBox.SelectedIndex>=apiQuestion.Choices.Count) {
				return null;
			}
			return apiQuestion.Choices[inputBox.SelectedIndex].value;
		}

		///<summary>CLAIMS-MOVE G18 and G23: more than one insurance payment plan can take the payment (insurance_payment_plan): the program's
		///FormPayPlanSelect on the plans offered; its Cancel goes on with none, as the program's does.</summary>
		public static string? AskInsurancePaymentPlan(ApiQuestion apiQuestion) {
			List<PayPlan> listPayPlans=ClaimsPaymentRouted.GetPayPlanNums(apiQuestion).Select(x => PayPlans.GetOne(x)).Where(x => x!=null).ToList();
			long payPlanNumSelected=0;
			using FormPayPlanSelect formPayPlanSelect=new FormPayPlanSelect(listPayPlans);
			formPayPlanSelect.ShowDialog();
			if(formPayPlanSelect.DialogResult==DialogResult.OK) {
				payPlanNumSelected=formPayPlanSelect.PayPlanNumSelected;
			}
			return ClaimsPaymentRouted.GetPayPlanAnswer(apiQuestion,payPlanNumSelected);
		}

		///<summary>CLAIMS-MOVE-5 follow-up (G15): the next insurance question (next_insurance_claims; primary_claims after a medical claim) asked as
		///ClaimL.PromptForPrimaryOrSecondaryClaim asks it: the program's title, words and radio buttons, for the choices the API offers (Do nothing
		///only when the practice does not force the status). Cancel answers as the program's Cancel does (ClaimsNextInsurance.GetCancelAnswer): the
		///send or print it came with still goes on.</summary>
		public static string AskNextInsurance(ApiQuestion apiQuestion) {
			bool isPromptForSecondaryClaim=apiQuestion.Code==ClaimsNextInsurance.CodeNextInsuranceClaims;
			string msg=(apiQuestion.Text!="" ? apiQuestion.Text : Lan.g("ContrAccount",ClaimReceiveRelated.GetMessage(isPromptForSecondaryClaim)));
			msg+="\r\n";
			msg+=Lan.g("ContrAccount","Would you like to:");
			List<(string text,string value)> listOptions=new List<(string,string)> {
				(Lan.g("ContrAccount","Change the claim status to 'Waiting to send'"),ClaimsNextInsurance.ChoiceWaitingToSend),
				(Lan.g("ContrAccount",ClaimReceiveRelated.GetSendText(isPromptForSecondaryClaim)),ClaimsNextInsurance.ChoiceSend),
				(Lan.g("ContrAccount",ClaimReceiveRelated.GetPrintText(isPromptForSecondaryClaim)),ClaimsNextInsurance.ChoicePrint),
				(Lan.g("ContrAccount","Do nothing"),ClaimsNextInsurance.ChoiceDoNothing),
			};
			listOptions.RemoveAll(x => !apiQuestion.Choices.Any(y => y.value==x.value));
			if(listOptions.Count==0) {
				return ClaimsNextInsurance.GetCancelAnswer(apiQuestion);
			}
			List<InputBoxParam> listInputBoxParams=new List<InputBoxParam>();
			for(int i=0;i<listOptions.Count;i++) {
				InputBoxParam inputBoxParam=new InputBoxParam();
				inputBoxParam.InputBoxType_=InputBoxType.RadioButton;
				if(i==0) {
					inputBoxParam.LabelText=msg;
				}
				inputBoxParam.Text=listOptions[i].text;
				listInputBoxParams.Add(inputBoxParam);
			}
			InputBox inputBox=new InputBox(listInputBoxParams);
			inputBox.SetTitle(Lan.g("ContrAccount",ClaimReceiveRelated.GetTitle(isPromptForSecondaryClaim)));
			inputBox.ShowDialog();
			if(inputBox.IsDialogCancel) {
				return ClaimsNextInsurance.GetCancelAnswer(apiQuestion);
			}
			for(int i=0;i<listOptions.Count;i++) {
				if(inputBox.RadioButtonResult==listOptions[i].text) {
					return listOptions[i].value;
				}
			}
			return ClaimsNextInsurance.GetCancelAnswer(apiQuestion);
		}
	}
}
