// READS-TP (docs/port-notes/READS-TP.md, 2.3): Edit Treatment Plan of an active, an inactive or a new plan, opened with one answer of the OpenPMS API, and saved after the same question once more.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Linq;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.TreatPlansArea;

namespace OpenPmsDental {
	public partial class FormTreatPlanCurEdit {
		///<summary>Only with the area's saves: a save that writes the database works with rows that the answer does not have.</summary>
		private static bool IsReadThroughApi => ApiRouting.IsReadInThisBuild(ApiArea.TreatmentPlans) && TreatPlanCalls.IsOn();
		///<summary>Null until it is there, and for good while the program reads the database.</summary>
		private TreatPlanCurEditData? _treatPlanCurEditData;

		private void Reads_Open() {
			long patNum=TreatPlanCur.PatNum;
			long treatPlanNum=TreatPlanCur.TreatPlanNum;
			ApiWindowRead.Open(this,LayoutManager,() => TreatPlanCurEditData.Read(patNum,treatPlanNum),Reads_Fill,Reads_Refused);
		}

		private void Reads_Fill(TreatPlanCurEditData treatPlanCurEditData) {
			_treatPlanCurEditData=treatPlanCurEditData;
			if(treatPlanCurEditData.TreatPlan==null) {
				TreatPlanCur.TPType=treatPlanCurEditData.HasDiscountPlan ? TreatPlanType.Discount : TreatPlanType.Insurance;
			}
			else {
				TreatPlanCur=treatPlanCurEditData.TreatPlan;
				_treatPlanOld=TreatPlanCur.Copy();
			}
			_treatPlanUnassigned=new TreatPlan { TreatPlanNum=treatPlanCurEditData.TreatPlanNumUnassigned };//only its number counts
			_listTreatPlanAttachesAll=treatPlanCurEditData.ListTreatPlanAttaches;
			_listProceduresAll=treatPlanCurEditData.ListProcedures;
			_listAppointments=treatPlanCurEditData.ListAppointments;
			Fill();
		}

		private void Reads_Refused(ApiException apiException) {
			if(apiException.Status==404) {
				MsgBox.Show(this,"This treatment plan no longer exists.");
			}
			else {
				MessageBox.Show(this,Lan.g(this,"The treatment plan cannot be opened now.")+"\r\n"+TreatPlanCalls.GetUserText(apiException));
			}
			DialogResult=DialogResult.Cancel;
		}

		///<summary>With the L of a lingual Class V as L5, and a facial one as B5 or F5.</summary>
		private string GetSurfShown(Procedure procedure) {
			return _treatPlanCurEditData==null ? ProcLingualClassVs.SurfToDisplay(procedure)
				: Tooth.SurfTidyFromDbToDisplay(ProcLingualClassVs.MarkSurf(procedure,_treatPlanCurEditData.HashSetLingualClassV),procedure.ToothNum);
		}

		///<summary>The plan's own text and what is planned by now are of one answer, so the save reads nothing itself. Throws ApiException.</summary>
		private void Reads_Save() {
			TreatPlanCurEditData treatPlanCurEditData=TreatPlanCurEditData.Read(TreatPlanCur.PatNum,_treatPlanOld?.TreatPlanNum??0,isReread:true);
			TreatPlanSaves.SaveCurrent(TreatPlanCur,_treatPlanOld,_makeActive,
				TreatPlanSaves.GetProceduresToSave(_listProcedures,treatPlanCurEditData.ListProcedures,TreatPlanCur.TPStatus==TreatPlanStatus.Active),
				treatPlanCurEditData.TreatPlan==null ? ((TreatPlan,string)?)null : (treatPlanCurEditData.TreatPlan,treatPlanCurEditData.ETag));
		}
	}
}
