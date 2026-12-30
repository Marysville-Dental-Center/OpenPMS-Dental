// READS-TP (docs/port-notes/READS-TP.md, 2.4): what is printed, e-mailed or signed is read once more, in one answer: the plan as it is stored now with its signatures, its rows as they are signed, and the tooth chart.
// The practice's own fields of a sheet are still filled from the database (SheetFiller), until fillSheet.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.TreatPlansArea;

namespace OpenPmsDental {
	public partial class ControlTreat {
		///<summary>Of the plan that was last printed, e-mailed or signed. Null while the module is read from the database.</summary>
		private TreatPlanModuleData? _treatPlanPaper;

		///<summary>First in a handler that puts the selected plan on paper: the plan in the list is then the one that is stored now. False, after saying why, when it cannot be done.</summary>
		private bool TryReadPaper() {
			_treatPlanPaper=null;
			if(!IsReadThroughApi) {
				return true;
			}
			int index=gridPlans.SelectedIndices[0];
			TreatPlan treatPlan=_listTreatPlans[index];
			bool isSaved=treatPlan.TPStatus==TreatPlanStatus.Saved;
			long patNum=PatientCur.PatNum;
			ApiException? apiException=null;
			Cursor=Cursors.WaitCursor;
			try {
				//Only with Signatures or ToothChart has the answer every row of the plan, also one of a patient who is gone: the signature is of all of them.
				_treatPlanPaper=TreatPlanModuleData.Read(new TreatPlanModuleQuestion(patNum,dateTimeTP.Value,treatPlan.TreatPlanNum,
					isSaved ? TreatPlanModuleParts.SavedRows|TreatPlanModuleParts.Signatures|TreatPlanModuleParts.ToothChart : TreatPlanModuleParts.ToothChart));
			}
			catch(ApiException ex) {
				apiException=ex;
			}
			finally {
				Cursor=Cursors.Default;
			}
			if(apiException!=null) {
				if(apiException.Status!=404) {
					MessageBox.Show(this,TreatPlanCalls.GetUserText(apiException));
					return false;
				}
				MsgBox.Show(this,"This treatment plan was deleted by someone else.");
				ModuleSelected(patNum);
				return false;
			}
			if(isSaved) {//a current one is printed with the rows as they are shown
				_listTreatPlans[index]=_treatPlanPaper!.ModuleData.ListTreatPlans.Find(x => x.TreatPlanNum==treatPlan.TreatPlanNum)!;
				_listTreatPlans[index].ListProcTPs=treatPlan.ListProcTPs;
			}
			return true;
		}

		///<summary>Null while the module is read from the database, and when the last paper was another patient's.</summary>
		private ToothChartFacts? GetToothChartOfPaper() {
			return _treatPlanPaper?.Question.PatNum==PatientCur.PatNum ? _treatPlanPaper.ToothChart : null;
		}

		///<summary>The rows of a saved plan, as they are stored now.</summary>
		private List<ProcTP> GetRowsForPaper(TreatPlan treatPlan) {
			return _treatPlanPaper==null ? ProcTPs.RefreshForTP(treatPlan.TreatPlanNum) : _treatPlanPaper.ModuleData.ListProcTPs.FindAll(x => x.TreatPlanNum==treatPlan.TreatPlanNum);
		}

		///<summary>Whether the stored copy of the plan has its file.</summary>
		private bool IsCopyThere(TreatPlan treatPlan) {
			return _treatPlanPaper==null ? Documents.DocExists(treatPlan.DocNum) : _treatPlanPaper.IsFileThere(treatPlan.TreatPlanNum);
		}
	}
}
