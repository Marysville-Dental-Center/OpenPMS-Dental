// READS-EHR, part 6 (docs/port-notes/READS-EHR.md): the list of Medical Labs read through the OpenPMS API: asked for in the background, in all its pages. Off in this build, where the database answers; the rows are drawn
// by the same code either way.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.Clinical;

namespace OpenPmsDental {
	public partial class FormMedLabs {
		private ApiListWindow<List<MedLabOrderShown>>? _apiList;

		private static bool IsReadThroughApi => MedLabReads.IsOn();

		///<param name="clinicNum">As the window's choices have it: -1 for all of the user's.</param>
		private void Reads_Ask(DateTime dateFrom,DateTime dateTo,long clinicNum) {
			_apiList??=new ApiListWindow<List<MedLabOrderShown>>(gridMain,LayoutManager,"Medical Labs",(x,y) => MedLabReads.ReadOrders(y),ShowOrders,() => ShowOrders(new List<MedLabOrderShown>()),
				x => ((MedLabOrderShown)gridMain.ListGridRows[x].Tag).MedLabNum);
			_apiList.Ask(MedLabReads.AskOrders(_patientSelected?.PatNum??0,checkIncludeNoPat.Checked,checkOnlyNoPat.Checked,dateFrom,dateTo,PrefC.HasClinicsEnabled && clinicNum!=-1 ? clinicNum : (long?)null));
		}

		///<summary>Around the lab's window, which can move, change or delete it: the rows stay where they are meanwhile. Null when the database is read.</summary>
		private IDisposable? Reads_BeginSaves() {
			return _apiList?.Saves(isSeveral:true);
		}

		///<summary>For Refresh, and after the lab's window: the list is read in any case, though the same is asked.</summary>
		private void FillGridAgain() {
			_apiList?.Forget();
			FillGrid();
		}

		///<summary>For the question before the old messages are read again: how many labs have no patient. Null, having said why, when nobody knows.</summary>
		private string? GetTextWithoutPatient() {
			if(!IsReadThroughApi) {
				return Lan.g(this,"Number of MedLabs not associated with a patient")+": "+MedLabs.GetCountForPatient(0);
			}
			int count=0;
			return ApiListWindow.TryRead(this,() => count=MedLabReads.CountWithoutPatient()) ? Lan.g(this,"Number of specimens not associated with a patient")+": "+count : null;
		}

		///<summary>From the database.</summary>
		private List<MedLabOrderShown> GetOrders(DateTime dateFrom,DateTime dateTo,List<Clinic> listClinics) {
			List<MedLab> listMedLabs=MedLabs.GetOrdersForPatient(_patientSelected,checkIncludeNoPat.Checked,checkOnlyNoPat.Checked,dateFrom,dateTo,listClinics);
			List<Clinic> listClinicsLabAcct=_listClinicsUser.FindAll(x => !string.IsNullOrEmpty(x.MedLabAccountNum));//only here: the API names each order's clinic itself, and its list of clinics is without these numbers
			List<Patient> listPatients=Patients.GetLimForPats(listMedLabs.Select(x => x.PatNum).Where(x => x>0).Distinct().ToList());
			return listMedLabs.Select(x => new MedLabOrderShown { MedLabNum=x.MedLabNum,PatNum=x.PatNum,DateTimeReported=x.DateTimeReported,DateTimeEntered=x.DateTimeEntered,
				//whether the test or any of the most recent results for the test is marked as preliminary
				Status=x.IsPreliminaryResult ? MedLabs.GetStatusDescript(ResultStatus.P) : x.IsStatusMissing ? "" : MedLabs.GetStatusDescript(x.ResultStatus),
				PatientName=listPatients.Find(y => y.PatNum==x.PatNum)?.GetNameFLnoPref()??"",ProvNum=x.ProvNum,SpecimenID=x.SpecimenID,SpecimenIDFiller=x.SpecimenIDFiller,Tests=x.ObsTestDescript,
				Clinic=listClinicsLabAcct.Find(y => y.MedLabAccountNum==x.PatAccountNum)?.Description??"" }).ToList();
		}
	}
}
