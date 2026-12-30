// READS-DEPOSITS, part 2 (docs/port-notes/READS-DEPOSITS.md, section 5): the list of ERAs read through the OpenPMS API (getEraList), which makes missing summaries itself. Off in this build, where
// the database is read. The grid is filled by the same code either way.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;
using CodeBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.ClaimsArea;

namespace OpenPmsDental {
	public partial class FormEtrans835s {
		///<summary>Null: read from the database.</summary>
		private ReadsPagedGrid<EraListQuestion,EraListRows>? _readsPagedGrid;
		private List<Etrans> _listEtranssShown=new List<Etrans>();
		///<summary>The window opens with the next question, or with the one that has no answer yet.</summary>
		private bool _isOpening;
		private EraListQuestion? _eraListQuestionOpening;

		///<summary>The question that the filters make. listX835Statuses, showStatusAndClinics: as for the database.</summary>
		private EraListQuestion Reads_MakeQuestion(bool showStatusAndClinics,List<X835Status> listX835Statuses,List<long>? listSelectedClinicNums,string carrierName,string checkTraceNum,string amountMin,
			string amountMax,string controlId,bool doShowAutomatableCarriersOnly)
		{
			decimal? ToLimit(string text) => text=="" || PIn.Decimal(text)<0 ? (decimal?)null : PIn.Decimal(text);
			return EraListQuestion.Of(new EraListFilter { DateFrom=_dateFrom,DateTo=_dateTo,ListStatuses=listX835Statuses,CarrierName=carrierName,TransRefNum=checkTraceNum,AmountFrom=ToLimit(amountMin),
				AmountTo=ToLimit(amountMax),ControlId=controlId,IsAutomatableOnly=doShowAutomatableCarriersOnly,
				ListClinicNums=PrefC.HasClinicsEnabled && showStatusAndClinics && !comboClinics.IsAllSelected ? listSelectedClinicNums : null },isReport:false);
		}

		private void Reads_Ask(EraListQuestion eraListQuestion) {
			_readsPagedGrid??=new ReadsPagedGrid<EraListQuestion,EraListRows>(this,gridMain,LayoutManager,"ERAs",Lan.g(this,"The ERAs cannot be shown now."),(x,y) => new EraListRows(x,y),
				eraListRows => {
					_isOpening=false;
					if(_eraListQuestionOpening!=null) {
						_eraListQuestionOpening.IsOpening=false;
						_eraListQuestionOpening=null;
					}
					_listEtranssShown=eraListRows.Data.ListEtrans;
					DrawGrid(eraListRows.Data,PrefC.GetBool(PrefName.EraShowStatusAndClinic));
				},x => _listEtranssShown[x].EtransNum);
			if(_isOpening) {
				eraListQuestion.IsOpening=true;
				_eraListQuestionOpening=eraListQuestion;
			}
			_readsPagedGrid.Ask(eraListQuestion);
		}
	}
}
