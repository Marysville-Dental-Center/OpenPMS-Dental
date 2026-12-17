// CLAIMS-MOVE-4 (docs/specs/claims-move-program.md, section 3): a question the OpenPMS API asks back while it writes the claims area (409
// question: the program's own prompt, such as a $0 procedure on a claim), shown to staff as the program showed it: OK and Cancel, Yes and No,
// or Yes, No and Cancel as a message box, any other choices as a list. Cancel stops the write; nothing is sent.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using PayPlan=OpenPmsDentalBusiness.PayPlan;

namespace OpenPmsDental {
	public static class ClaimsApiQuestionL {
		///<summary>Asks the question; returns the chosen choice's value, or null when staff cancel.</summary>
		public static string? Ask(ApiQuestion apiQuestion) {
			if(ClaimsNextInsurance.IsNextInsuranceQuestion(apiQuestion)) {
				return AskNextInsurance(apiQuestion);
			}
			if(apiQuestion.Code==ClaimsPaymentRouted.CodeInsurancePaymentPlan) {
				return AskInsurancePaymentPlan(apiQuestion);
			}
			switch(ApiClaims.GetQuestionButtons(apiQuestion)) {
				case ApiQuestionButtons.OkCancel:
					return MessageBox.Show(apiQuestion.Text,"",MessageBoxButtons.OKCancel)==DialogResult.OK ? ApiClaims.GetChoiceValue(apiQuestion,"OK") : null;
				case ApiQuestionButtons.YesNo:
					return ApiClaims.GetChoiceValue(apiQuestion,MessageBox.Show(apiQuestion.Text,"",MessageBoxButtons.YesNo)==DialogResult.Yes ? "Yes" : "No");
				case ApiQuestionButtons.YesNoCancel:
					DialogResult dialogResult=MessageBox.Show(apiQuestion.Text,"",MessageBoxButtons.YesNoCancel);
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
