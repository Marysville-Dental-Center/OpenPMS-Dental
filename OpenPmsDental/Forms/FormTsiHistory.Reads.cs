// READS-RECALLS, section 8 (docs/port-notes/READS-RECALLS.md): the messages to the collection agency, read through the OpenPMS API: the server filters, and a row's message comes when it is chosen. Off in this
// build, where the database is read.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.PatientLists;
using OpenPmsDentalBusiness.Api.PatientsArea;

namespace OpenPmsDental {
	public partial class FormTsiHistory {
		///<summary>Null: read from the database.</summary>
		private ApiListWindow<TransworldHistoryData>? _apiListWindow;
		private TransworldHistoryData? _transworldHistoryData;
		private readonly Dictionary<long,string> _dictMessages=new Dictionary<long,string>();

		///<summary>False: not read this way.</summary>
		private bool Reads_Open() {
			if(!TransworldHistoryReads.IsOn()) {
				return false;
			}
			_listPatNumsFam=new List<long>();
			_listTsiTransLogs=new List<TsiTransLog>();
			_apiListWindow=new ApiListWindow<TransworldHistoryData>(gridMain,LayoutManager,"Messages to the collection agency",(x,y) => new TransworldHistoryData(y),Reads_Draw,Reads_Clear,
				x => _listTsiTransLogs[(int)gridMain.ListGridRows[x].Tag].TsiTransLogNum);
			datePicker.SetDateTimeFrom(DateTime.Today.AddDays(-1));
			datePicker.SetDateTimeTo(DateTime.Today);
			if(FormOpenDental.PatNumCur>0) {
				ChooseFamily(FormOpenDental.PatNumCur);
			}
			FillGrid();
			return true;
		}

		private bool Reads_Ask() {
			if(_apiListWindow==null) {
				return false;
			}
			ValidateChildren(ValidationConstraints.Enabled|ValidationConstraints.Visible|ValidationConstraints.Selectable);
			if(!datePicker.IsValid()) {
				MsgBox.Show(this,"Please fix data entry errors first.");
				_apiListWindow.Forget();
				Reads_Clear();
				return true;
			}
			_apiListWindow.Ask(TransworldHistoryReads.Ask(datePicker.GetDateTimeFrom(),GetDateEnd(),GetClinicNumsShown(),_listPatNumsFam.FirstOrDefault(),
				comboClientIDs.IsAllSelected ? new List<string>() : comboClientIDs.GetListSelected<string>(),
				comboTransTypes.IsAllSelected ? new List<TsiTransType>() : comboTransTypes.GetListSelected<TsiTransType>(),
				comboAcctStatuses.IsAllSelected ? new List<string>() : comboAcctStatuses.GetListSelected<string>()));
			return true;
		}

		private bool Reads_Forget() {
			_dictMessages.Clear();
			_apiListWindow?.Forget();
			return _apiListWindow!=null;
		}

		private void Reads_Draw(TransworldHistoryData transworldHistoryData) {
			_transworldHistoryData=transworldHistoryData;
			_listTsiTransLogs=transworldHistoryData.ListTsiTransLogs;
			AddClientIDsNoLongerUsed(transworldHistoryData.ListClientIds);
			DrawGrid(Enumerable.Range(0,_listTsiTransLogs.Count).ToList());
		}

		private void Reads_Clear() {
			gridMain.BeginUpdate();
			gridMain.ListGridRows.Clear();
			gridMain.EndUpdate();
			_listTsiTransLogs=new List<TsiTransLog>();
			ClearSelected();
		}

		///<summary>The server finds the family by one of its patients; the name is only for the box.</summary>
		private bool Reads_ChooseFamily(long patNum) {
			if(_apiListWindow==null) {
				return false;
			}
			List<Patient> listPatients=new List<Patient>();
			if(!ApiListWindow.TryRead(this,() => listPatients=NamesOfPatients.Get(new[] { patNum }))) {
				return true;//the family chosen before stays
			}
			textPatient.Text=listPatients.Count==0 ? "" : listPatients[0].GetNameLF();
			_listPatNumsFam=new List<long> { patNum };
			return true;
		}

		///<summary>Empty, having said why, when there is no answer.</summary>
		private string Reads_GetMessage(TsiTransLog tsiTransLog) {
			if(_dictMessages.TryGetValue(tsiTransLog.TsiTransLogNum,out string? message)) {
				return message;
			}
			if(!ApiListWindow.TryRead(this,() => message=TransworldHistoryReads.GetMessage(tsiTransLog))) {
				return "";
			}
			_dictMessages[tsiTransLog.TsiTransLogNum]=message!;
			return message!;
		}
	}
}
