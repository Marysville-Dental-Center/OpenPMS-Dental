// CLAIMS-MOVE-4 (docs/specs/claims-move-program.md, section 3): a question the OpenPMS API asks back while it writes the claims area (409
// question: the program's own prompt, such as a $0 procedure on a claim), shown to staff as the program showed it: OK and Cancel, Yes and No,
// or Yes, No and Cancel as a message box, any other choices as a list. Cancel stops the write; nothing is sent.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Linq;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;

namespace OpenPmsDental {
	public static class ClaimsApiQuestionL {
		///<summary>Asks the question; returns the chosen choice's value, or null when staff cancel.</summary>
		public static string? Ask(ApiQuestion apiQuestion) {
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
	}
}
