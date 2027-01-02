// SCRIBE-8b (docs/specs/scribe-orders-documents-visits.md, section 3; docs/specs/ui-organization.md): the patient's answer on recording their visits, beside
// Save at the foot of Medical, on every tab: agreed or declined, when, and who asked; and Record a New Answer. The OpenPMS API keeps the answers, so the
// line comes once it answered, and Medical does not wait for it. There while the practice records visits and the user may dictate, the permission the
// API asks for both.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Drawing;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.Speech;

namespace OpenPmsDental {
	public partial class FormMedical {
		private Label? _labelVisitConsent;
		private UI.Button? _butVisitConsent;
		private VisitConsentWindowOptions? _visitConsentWindowOptions;
		///<summary>At the end of Load.</summary>
		private void VisitConsent_Load() {
			DictationHost? dictationHost=FuncDictationHost();
			if(dictationHost==null || !dictationHost.AreVisitsOn) {
				return;
			}
			const int widthButton=140;
			int leftButton=butDictate!.Right+8;//Dictate (SCRIBE-6) is there whenever this is: it needs dictation on, and the same permission
			_butVisitConsent=new UI.Button { Name="butVisitConsent",Text=Lan.g(this,"Record a New Answer"),Anchor=AnchorStyles.Bottom | AnchorStyles.Left,Visible=false,
				Bounds=new Rectangle(leftButton,butSave.Top,widthButton,butSave.Height) };
			_butVisitConsent.Click+=(sender,e) => AskVisitConsent(dictationHost);
			int left=_butVisitConsent.Right+8;
			_labelVisitConsent=new Label { Name="labelVisitConsent",Text=VisitTexts.ConsentLine+"reading the answer",TextAlign=ContentAlignment.MiddleLeft,
				Anchor=AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right,Bounds=new Rectangle(left,butSave.Top,(butRulesNow??butSave).Left-8-left,butSave.Height) };
			LayoutManager.Add(_butVisitConsent,butSave.Parent);
			LayoutManager.Add(_labelVisitConsent,butSave.Parent);
			ReadVisitConsent(dictationHost);
		}

		private void ReadVisitConsent(DictationHost dictationHost) {
			dictationHost.ReadVisitConsent(_patient.PatNum,(line,visitConsentWindowOptions) => {
				if(IsDisposed || Disposing) {
					return;
				}
				_visitConsentWindowOptions=visitConsentWindowOptions;
				_labelVisitConsent!.Text=line;
				_butVisitConsent!.Visible=visitConsentWindowOptions!=null;
			});
		}

		private void AskVisitConsent(DictationHost dictationHost) {
			if(!Security.IsAuthorized(EnumPermType.SpeechDictate) || _visitConsentWindowOptions==null) {
				return;
			}
			FrmVisitConsent frmVisitConsent=new FrmVisitConsent(_visitConsentWindowOptions);
			bool isSaved=frmVisitConsent.ShowDialog();
			if(isSaved) {
				ReadVisitConsent(dictationHost);
			}
			if(!frmVisitConsent.IsSaving) {
				return;
			}
			//Closed while the answer was on its way: the old one is not shown as if nothing had been saved.
			_labelVisitConsent!.Text=VisitTexts.ConsentLine+VisitTexts.ConsentSaving;
			_butVisitConsent!.Visible=false;
			frmVisitConsent.SavedLate+=problem => {
				if(IsDisposed || Disposing) {
					return;
				}
				if(problem=="") {
					ReadVisitConsent(dictationHost);
					return;
				}
				_labelVisitConsent.Text=VisitTexts.ConsentLine+VisitTexts.ConsentNotSaved;
				_butVisitConsent.Visible=true;
			};
		}
	}
}
