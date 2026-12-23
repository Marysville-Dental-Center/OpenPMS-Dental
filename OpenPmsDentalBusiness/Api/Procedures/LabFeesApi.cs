// Canada (docs/specs/api-procedures.md, 7.1): the lab fees typed in Edit Procedure, saved through the OpenPMS API after the procedure itself, each as the program
// saves it: a typed fee changes the lab procedure that is there or adds one to the procedure, an emptied one deletes it.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;

namespace OpenPmsDentalBusiness.Api.Procs {
	public static class LabFeesApi {
		///<summary>Whether a lab procedure is added: the procedure must not be on a claim then.</summary>
		public static bool IsAdding(List<Procedure> listProceduresLab,params double[] arrayFees) {
			for(int i=0;i<arrayFees.Length;i++) {
				if(arrayFees[i]!=0 && i>=listProceduresLab.Count) {
					return true;
				}
			}
			return false;
		}

		///<summary>Procedures.CanadianLabHelper through the API, for a procedure that is stored and is no lab fee itself. listProceduresLab: its lab procedures as the window
		///read them. funcMakeLab: the lab procedure the program makes for a fee, not stored. Throws ApiException, after which the lab fees before it are saved.</summary>
		public static void Save(Procedure procedure,List<Procedure> listProceduresLab,double fee1,double fee2,Func<double,Procedure> funcMakeLab) {
			double[] arrayFees=new[] { fee1,fee2 };
			for(int i=0;i<arrayFees.Length;i++) {
				if(i>=listProceduresLab.Count) {
					if(arrayFees[i]!=0) {
						Add(procedure,funcMakeLab(arrayFees[i]));
					}
					continue;
				}
				if(arrayFees[i]==0) {
					Delete(listProceduresLab[i]);
				}
				else {
					SetFee(listProceduresLab[i],arrayFees[i]);
				}
			}
		}

		///<summary>Entered as a new procedure of an Edit Procedure window is, then put on the procedure: two calls, since an entry has no parent.</summary>
		private static void Add(Procedure procedure,Procedure procedureLab) {
			ChartEntry.MakeUnsaved(procedureLab);
			ProcedureSaves.Create(new ProcedureSave(procedureLab,procedureLab.Copy()),apiQuestion => apiQuestion.Code==ProcedureCalls.CodeAutoCode ? ProcedureCalls.No : null);
			try {
				ProcedureSaves.AttachLabs(procedure.ProcNum,new List<long> { procedureLab.ProcNum });
			}
			catch(ApiException ex) {
				throw new ApiException(ex.OperationId,ex.Status,ex.Code,ex.RequestId,
					Lans.g("Procedures","The lab fee was entered, but it is not on its procedure. Attach it in the Chart."),null,ex);
			}
		}

		///<summary>Procedures.TryDeleteLab: one that may not be deleted (it is on a claim, or has an adjustment) stays with no fee.</summary>
		private static void Delete(Procedure procedureLab) {
			try {
				ProcedureSaves.Delete(procedureLab);
			}
			catch(ApiException ex) when(ex.Status==409 || ex.Status==403 || ex.Status==422) {
				SetFee(procedureLab,0);
			}
		}

		private static void SetFee(Procedure procedureLab,double fee) {
			Procedure procedureOld=procedureLab.Copy();
			procedureLab.ProcFee=fee;
			ProcedureSaves.SaveFields(procedureLab,procedureOld);
		}
	}
}
