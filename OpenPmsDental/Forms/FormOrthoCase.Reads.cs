// READS-ORTHO, part 2 (docs/port-notes/READS-ORTHO.md): Edit Ortho Case read through the OpenPMS API: one answer when it opens, nothing for a new case, and once more just before it is saved. The payment
// plan is asked for when its button is used. With the area off, the database answers; the window fills itself by the same code either way.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Procs;
using OpenPmsDentalBusiness.Api.Rows;
using PayPlan=OpenPmsDentalBusiness.PayPlan;

namespace OpenPmsDental {
	public partial class FormOrthoCase {
		///<summary>The case as it was read. Null for a new one, and when the database is read.</summary>
		private OrthoCaseEditData? _orthoCaseEditData;
		///<summary>With _orthoCaseEditData: saves the case beside what others changed in it.</summary>
		private OrthoCaseSaver? _orthoCaseSaver;

		///<summary>For a new case read through the API: the Account knows it, so nothing is asked.</summary>
		public bool HasSecondaryInsuranceNew { get; set; }

		private static bool IsReadThroughApi => OrthoCaseReads.IsOn();

		///<summary>Fills what the window shows of a stored case. False, having said why, when there is no answer or the case is gone.</summary>
		private bool Reads_TryFill(out bool hasSecondaryInsurance) {
			hasSecondaryInsurance=false;
			OrthoCaseEditData? orthoCaseEditData=null;
			if(!ApiListWindow.TryRead(this,() => orthoCaseEditData=OrthoCaseReads.Get(_orthoCase.OrthoCaseNum))) {
				return false;
			}
			if(orthoCaseEditData==null) {
				MsgBox.Show(this,"This ortho case was deleted.");
				return false;
			}
			hasSecondaryInsurance=orthoCaseEditData.HasSecondaryInsurance;
			_orthoCaseEditData=orthoCaseEditData;
			_orthoCase=orthoCaseEditData.OrthoCase.Copy();
			_orthoSchedule=orthoCaseEditData.OrthoSchedule.Copy();
			if(!_orthoCase.IsTransfer) {
				OrthoCaseProcedure? orthoCaseProcedureBanding=orthoCaseEditData.GetFirst(OrthoProcType.Banding);
				_orthoProcLinkBanding=orthoCaseProcedureBanding?.Link;
				_procedureBanding=orthoCaseProcedureBanding?.Procedure;
			}
			OrthoCaseProcedure? orthoCaseProcedureDebond=orthoCaseEditData.GetFirst(OrthoProcType.Debond);
			_orthoProcLinkDebond=orthoCaseProcedureDebond?.Link;
			_procedureDebond=orthoCaseProcedureDebond?.Procedure;
			List<OrthoCaseProcedure> listVisits=orthoCaseEditData.Procedures.Where(x => x.Link.ProcLinkType==OrthoProcType.Visit).ToList();
			_listOrthoProcLinksVisit=listVisits.Select(x => x.Link).ToList();
			_listProceduresVisit=listVisits.Select(x => x.Procedure).ToList();
			_orthoPlanLinkPatPayPlan=orthoCaseEditData.PayPlanNum==0 ? null
				: new OrthoPlanLink { OrthoCaseNum=_orthoCase.OrthoCaseNum,LinkType=OrthoPlanLinkType.PatPayPlan,FKey=orthoCaseEditData.PayPlanNum,IsActive=_orthoCase.IsActive };
			return true;
		}

		///<summary>payPlan is null when the plan is gone. False, having said why, when nobody knows: it is then not taken for a plan that was deleted.</summary>
		private bool TryGetPayPlan(long payPlanNum,out PayPlan? payPlan) {
			if(!IsReadThroughApi) {
				payPlan=PayPlans.GetOne(payPlanNum);
				return true;
			}
			PayPlan? payPlanRead=null;
			bool isRead=ApiListWindow.TryRead(this,() => payPlanRead=ApiRows.Get<PayPlan>(payPlanNum));
			payPlan=payPlanRead;
			return isRead;
		}

		///<summary>Deletes the case with all that belongs to it. Throws ApplicationException, as OrthoCases.Delete.</summary>
		private void DeleteCase() {
			if(!IsReadThroughApi) {
				OrthoCases.Delete(_orthoCase.OrthoCaseNum,_orthoSchedule,_orthoPlanLinkSchedule,OrthoProcLinks.GetManyByOrthoCase(_orthoCase.OrthoCaseNum),_orthoPlanLinkPatPayPlan);
				return;
			}
			try {
				ProceduresArea.IsRouted();//throws when the API cannot be used
				OrthoCasesApi.Delete(_orthoCase.OrthoCaseNum,_orthoCaseSaver?.RowETag??"");
			}
			catch(ApiException ex) {
				throw new ApplicationException(ProcedureCalls.GetPlainText(ex),ex);
			}
		}
	}
}
