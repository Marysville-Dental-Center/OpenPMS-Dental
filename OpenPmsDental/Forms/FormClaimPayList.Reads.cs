// READS-INSPAY (docs/port-notes/READS-INSPAY.md): the list of insurance payments read through the OpenPMS API (listInsurancePayments). Off in this build, where the database is read.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Linq;
using CodeBase;
using OpenPmsDentalBusiness.Api.ClaimsArea;

namespace OpenPmsDental {
	public partial class FormClaimPayList {
		///<summary>Null: read from the database.</summary>
		private ReadsPagedGrid<InsurancePaymentListQuestion,InsurancePaymentListData>? _readsPagedGrid;

		///<summary>False: not read this way.</summary>
		private bool Reads_Ask(DateTime dateFrom,DateTime dateTo,long payGroup) {
			if(!InsurancePaymentReads.IsOn()) {
				return false;
			}
			_readsPagedGrid??=new ReadsPagedGrid<InsurancePaymentListQuestion,InsurancePaymentListData>(this,gridMain,LayoutManager,"Insurance payments",
				Lan.g(this,"The insurance payments cannot be shown now."),(x,y) => new InsurancePaymentListData(x,y),insurancePaymentListData => {
					_listClaimPayments=insurancePaymentListData.ListPayments.Select(x => x.claimPayment).ToList();
					DrawGrid(insurancePaymentListData.ListPayments.Select(x => x.hasEob).ToList());
				},x => _listClaimPayments[x].ClaimPaymentNum);
			//One clinic, or all that the user may see: the API knows which those are.
			_readsPagedGrid.Ask(new InsurancePaymentListQuestion(dateFrom,dateTo,Math.Max(0,comboClinic.ClinicNumSelected),payGroup));
			return true;
		}
	}
}
