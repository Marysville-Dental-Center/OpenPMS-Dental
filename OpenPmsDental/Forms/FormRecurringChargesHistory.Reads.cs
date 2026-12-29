// READS-ACCOUNTPAY (docs/port-notes/READS-ACCOUNTPAY.md): the Recurring Charges History read through the OpenPMS API (listRecurringChargeHistory), in all its pages. Off in this build, where the database is read.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Ledger;
using RecurringCharge=OpenPmsDentalBusiness.RecurringCharge;

namespace OpenPmsDental {
	public partial class FormRecurringChargesHistory {
		///<summary>Null: read from the database.</summary>
		private ApiListWindow<RecurringChargeHistoryData>? _apiListWindow;

		///<summary>For the days and clinics chosen, also when they were asked for before. False: not read this way.</summary>
		private bool Reads_Ask() {
			if(!RecurringChargeReads.IsOn()) {
				return false;
			}
			_apiListWindow??=new ApiListWindow<RecurringChargeHistoryData>(gridMain,LayoutManager,"Recurring Charges History",(x,y) => new RecurringChargeHistoryData(y),Reads_Draw,Reads_Clear,
				x => ((RecurringCharge)gridMain.ListGridRows[x].Tag).RecurringChargeNum);
			_apiListWindow.Forget();
			_apiListWindow.Ask(RecurringChargeReads.Ask(datePicker.GetDateTimeFrom(),datePicker.GetDateTimeTo(),PrefC.HasClinicsEnabled ? comboClinics.ListClinicNumsToShow : null));
			return true;
		}

		private void Reads_Draw(RecurringChargeHistoryData recurringChargeHistoryData) {
			_listRecurringCharges=recurringChargeHistoryData.ListRecurringCharges;
			DrawGrid();
		}

		private void Reads_Clear() {
			_listRecurringCharges=new System.Collections.Generic.List<RecurringCharge>();
			DrawGrid();
		}

		///<summary>Null for a patient who is gone.</summary>
		private string? GetPatientName(long patNum) {
			return _apiListWindow==null ? _listPatients.Find(x => x.PatNum==patNum)?.GetNameLF() : _apiListWindow.Shown?.GetPatientName(patNum);
		}
	}
}
