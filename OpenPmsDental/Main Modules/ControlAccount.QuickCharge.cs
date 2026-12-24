// MA-ROUTE-PROC (docs/port-notes/MA-ROUTE-PROC.md, "Parity", 16): the Account's Quick Charge of several codes through the OpenPMS API: each code goes through its own
// Edit Procedure window, which shows only when something is to be corrected, and all of them are then stored in one save, with one line in the Audit Trail.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Procs;

namespace OpenPmsDental {
	public partial class ControlAccount {
		private void QuickCharge_Routed(string[] arrayProcCodes) {
			Provider provider=Providers.GetProv(_patient.PriProv);
			List<ProcedureSave> listProcedureSaves=new List<ProcedureSave>();
			try {
				EnterQuickCharge(arrayProcCodes,provider,listProcedureSaves);
			}
			finally {
				listProcedureSaves.ForEach(x => x.Signers?.Dispose());//who signed in with Change User in one of the windows
			}
		}

		///<summary>listProcedureSaves: empty, gets what the windows leave to be stored together.</summary>
		private void EnterQuickCharge(string[] arrayProcCodes,Provider provider,List<ProcedureSave> listProcedureSaves) {
			Dictionary<Procedure,Action> dictActionsAfter=new Dictionary<Procedure,Action>();
			bool isAdded=false;
			foreach(string procCode in arrayProcCodes) {
				int countCollected=listProcedureSaves.Count;
				bool isTaken=AddProcAndValidate(procCode,provider,(procedureSave,actionAfter) => {
					listProcedureSaves.Add(procedureSave);
					dictActionsAfter[procedureSave.Procedure]=actionAfter;
				});
				isAdded|=isTaken && listProcedureSaves.Count==countCollected;//its window stored it
			}
			ProceduresEntered proceduresEntered=new ProceduresEntered();
			if(listProcedureSaves.Count>0) {
				try {
					ProceduresArea.IsRouted();//throws when the API cannot be used
					proceduresEntered=ProcedureSaves.CreateQuickCharges(listProcedureSaves,(apiQuestion,procedure) => ProceduresQuestionL.For(_patient,x => procedure)(apiQuestion));
				}
				catch(ApiException ex) {
					ProceduresQuestionL.ShowRefusal(this,ex);
				}
			}
			foreach(Procedure procedure in proceduresEntered.Entered) {
				dictActionsAfter[procedure]();
				if(procedure.ProcStatus==ProcStat.C) {
					AutomationL.Trigger(EnumAutomationTrigger.ProcedureComplete,new List<string> { ProcedureCodes.GetStringProcCode(procedure.CodeNum) },_patient.PatNum);
				}
			}
			string textRefused=ProcedureSaves.GetTextRefused(proceduresEntered.Refused);
			string textNotSigned=ProcedureSaves.GetTextNotSigned(proceduresEntered.NotSigned);
			string text=string.Join("\r\n\r\n",new[] { textRefused,textNotSigned }.Where(x => x!=""));
			if(text!="") {
				MessageBox.Show(this,text);
			}
			if(isAdded || proceduresEntered.Entered.Count>0) {
				ModuleSelected(_patient.PatNum);
			}
		}
	}
}
