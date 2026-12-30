// READS-DEPOSITS, part 2 (docs/port-notes/READS-DEPOSITS.md, section 9): the ERAs that were posted automatically read through the OpenPMS API (getEraAutoProcessedReport), with their sums, and the
// claims of the one that is chosen (getEraEdit with Sums). Off in this build, where the database is read. The grids are filled by the same code either way.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using CodeBase;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.ClaimsArea;
using Etrans835Attach=OpenPmsDentalBusiness.Etrans835Attach;

namespace OpenPmsDental {
	public partial class FormRpEraAutoProcessed {
		///<summary>Null: read from the database.</summary>
		private ReadsPagedGrid<EraListQuestion,EraListRows>? _readsPagedGrid;
		private ApiScreen<EraQuestion,EraRead>? _apiScreenClaims;
		private ReadsNotice? _readsNoticeClaims;
		///<summary>The payment that somebody chose of a message with several, for the ERA that is selected. Else "".</summary>
		private string _transactionSetChosen="";

		private void Reads_Ask(EraListFilter eraListFilter) {
			_readsPagedGrid??=new ReadsPagedGrid<EraListQuestion,EraListRows>(this,gridEras,LayoutManager,"ERAs Automatically Processed",Lan.g(this,"The ERAs cannot be shown now."),
				(x,y) => new EraListRows(x,y),x => DrawGridEras(x.Data),x => ((EraRowData)gridEras.ListGridRows[x].Tag).EtransForRow.EtransNum);
			_readsPagedGrid.Ask(EraListQuestion.Of(eraListFilter,isReport:true));
		}

		///<summary>etransNum: 0 when none is selected.</summary>
		private void Reads_AskClaims(long etransNum) {
			if(etransNum==0) {
				_apiScreenClaims?.Leave();
				return;
			}
			if(_apiScreenClaims==null) {
				_readsNoticeClaims=new ReadsNotice(this,gridClaims,LayoutManager,Lan.g(this,"The claims of the ERA cannot be shown now."));
				_apiScreenClaims=new ApiScreen<EraQuestion,EraRead>(new ApiScreenSurroundings { ActionInvoke=_readsNoticeClaims.Invoke },"ERAs Automatically Processed, claims",
					(question,jsonObject) => new EraRead(question,jsonObject),Reads_DrawClaims,_readsNoticeClaims.Tell);
				FormClosed+=(sender,e) => {
					_apiScreenClaims.Dispose();
					_readsNoticeClaims.Dispose();
				};
			}
			_transactionSetChosen="";
			_apiScreenClaims.Ask(new EraQuestion(etransNum,hasSums:true),isAnew:true);
		}

		private List<string> GetKeysClaims() {
			return gridClaims.ListGridRows.Select(x => ((ClaimRowData)x.Tag).Hx835_Claim_.ClpSegmentIndex.ToString(CultureInfo.InvariantCulture)).ToList();
		}

		private void Reads_DrawClaims(EraRead eraRead) {
			if(IsDisposed) {
				return;
			}
			if(eraRead.X835==null) {
				_readsNoticeClaims!.Invoke(() => Reads_Choose(eraRead));
				return;
			}
			butSelectEob.Visible=_transactionSetChosen!="";
			GridPlace gridPlace=new GridPlace(gridClaims,GetKeysClaims());
			gridClaims.BeginUpdate();
			gridClaims.ListGridRows.Clear();
			AddRowsClaims(eraRead.X835,new List<Hx835_ShortClaim>(),new List<Hx835_ShortClaimProc>(),new List<Etrans835Attach>(),new List<Hx835_ShortClaimProc>());
			gridClaims.EndUpdate();
			gridPlace.Restore(gridClaims,GetKeysClaims());
			FillGridClaimProcedureAdjustments(gridClaims.SelectedTag<ClaimRowData>());
		}

		///<summary>The message has several payments and the record does not say which it is.</summary>
		private void Reads_Choose(EraRead eraRead) {
			if(IsDisposed || !eraRead.Question.Equals(_apiScreenClaims!.Question)) {
				return;//another ERA was selected meanwhile
			}
			using FormEtrans835PickEob formEtrans835PickEob=new FormEtrans835PickEob(eraRead.ListChoices.Select(x => x.TransactionSet).ToList(),"",eraRead.Etrans,doOpenEtrans835:false);
			formEtrans835PickEob.ShowDialog();
			if(string.IsNullOrEmpty(formEtrans835PickEob.TransSetIdSelected)) {
				_eraRowDataSelected=null;
				_apiScreenClaims.Leave();
				return;
			}
			_transactionSetChosen=formEtrans835PickEob.TransSetIdSelected;
			_apiScreenClaims.Ask(new EraQuestion(eraRead.Question.EtransNum,_transactionSetChosen,hasSums:true));
		}
	}
}
