// READS-CLINICAL (docs/port-notes/READS-CLINICAL.md, section 2): the window of one prescription filled from one answer of the OpenPMS API. It is asked once: what somebody else saves while the window is open is found
// by its save.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Clinical;
using Procedure=OpenPmsDentalBusiness.Procedure;
using RxPat=OpenPmsDentalBusiness.RxPat;
using Sheet=OpenPmsDentalBusiness.Sheet;

namespace OpenPmsDental {
	public partial class FormRxEdit {
		///<summary>Null: read from the database, or a new prescription for which nothing has to be read.</summary>
		private CoveredWindowReads<RxPatEditQuestion,RxPatEditData>? _windowReads;
		///<summary>What the window was filled from. Null: from the database.</summary>
		private RxPatEditData? _rxPatEditData;

		///<summary>A stored prescription for the window to open: by its number alone when the window reads it itself. Null: it does not exist any more.</summary>
		public static RxPat? GetToOpen(long rxNum,long patNum) {
			return ApiRouting.IsReadInThisBuild(ApiArea.Clinical) ? new RxPat { RxNum=rxNum,PatNum=patNum } : RxPats.GetRx(rxNum);
		}

		///<summary>False: not read this way. Else the rest of Load is done when the answer is there.</summary>
		private bool Reads_Open() {
			if(!ApiRouting.IsReadInThisBuild(ApiArea.Clinical) || (IsNew && !PrefC.GetBool(PrefName.RxHasProc))) {//of a new one only the procedures are read
				return false;
			}
			_windowReads=new CoveredWindowReads<RxPatEditQuestion,RxPatEditData>(this,PanelClient,LayoutManager,"Edit Rx",new CoveredWindowTexts(Lan.g(this,"Loading..."),
				Lan.g(this,"The prescription cannot be shown now."),Lan.g(this,"Open PMS keeps trying. The prescription shows here as soon as there is an answer."),Lan.g(this,"The prescription has been deleted.")),
				(x,y) => new RxPatEditData(x,y),Reads_Fill,_ => { }) { IsAskedOnce=true };
			_windowReads.Ask(new RxPatEditQuestion(IsNew ? 0 : _rxPat.RxNum,_patient.PatNum));
			return true;
		}

		private void Reads_Fill(RxPatEditData rxPatEditData) {
			_rxPatEditData=rxPatEditData;
			_rxPat=rxPatEditData.RxPat??_rxPat;
			LoadRx();
		}

		///<summary>That the prescription was printed on; null for none. Through the API it has only its number, until the user views it.</summary>
		private Sheet? GetSheet() {
			if(_rxPatEditData==null) {
				return Sheets.GetRx(_rxPat.PatNum,_rxPat.RxNum);
			}
			return _rxPatEditData.SheetNum==0 ? null : new Sheet { SheetNum=_rxPatEditData.SheetNum,PatNum=_rxPat.PatNum };
		}

		private List<Procedure> GetProcedures(DateTime dateRx) {
			return _rxPatEditData!=null ? _rxPatEditData.ListProcedures : RxPatEditData.GetProceduresDirect(_rxPat,dateRx);
		}

		private bool IsInProcess(Procedure procedure) {
			return _rxPatEditData?.ProcNumsInProcess.Contains(procedure.ProcNum)??ProcMultiVisits.IsProcInProcess(procedure.ProcNum);
		}
	}
}
