// READS-TP (docs/port-notes/READS-TP.md, 2.1): Edit Treatment Plan of a saved plan, opened with one answer of the OpenPMS API.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Windows.Forms;
using CodeBase;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.TreatPlansArea;

namespace OpenPmsDental {
	public partial class FormTreatPlanEdit {
		private static bool IsReadThroughApi => ApiRouting.IsReadInThisBuild(ApiArea.TreatmentPlans);
		///<summary>Null until it is there, and for good while the program reads the database.</summary>
		private TreatPlanEditData? _treatPlanEditData;

		private void Reads_Open() {
			long treatPlanNum=_treatPlan.TreatPlanNum;
			ApiWindowRead.Open(this,LayoutManager,() => TreatPlanEditData.Read(treatPlanNum),Reads_Fill,Reads_Refused);
		}

		private void Reads_Fill(TreatPlanEditData treatPlanEditData) {
			_treatPlanEditData=treatPlanEditData;
			_treatPlan=treatPlanEditData.TreatPlan;
			Fill();
		}

		private void Reads_Refused(ApiException apiException) {
			if(apiException.Status==404) {
				MsgBox.Show(this,"This treatment plan was deleted by someone else.");
			}
			else {
				MessageBox.Show(this,Lan.g(this,"The treatment plan cannot be opened now.")+"\r\n"+TreatPlanCalls.GetUserText(apiException));
			}
			DialogResult=DialogResult.Cancel;
		}

		private void Reads_FillDocument(ApiTreatPlanDocument? document) {
			if(document==null) {
				textDocument.Text="("+Lan.g(this,"Missing Document")+")";
				butDocumentView.Enabled=false;
				return;
			}
			textDocument.Text=document.Description;
			if(document.IsFileThere==false) {//null: it could not be told, and View says it then
				textDocument.Text+=" ("+Lan.g(this,"Unreachable File")+")";
				butDocumentView.Enabled=false;
			}
		}
	}
}
