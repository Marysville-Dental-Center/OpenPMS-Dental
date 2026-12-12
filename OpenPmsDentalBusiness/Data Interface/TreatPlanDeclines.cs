// Declined treatment plans (docs/specs/declined-treatment-plans.md; package TP-DECLINE; owner, 2026-12-10: "I still want a record of rejected
// options"). The OpenPMS API records in treatplandecline each saved plan the patient declined by signing another; the program only reads the
// table: the Treatment Plan module shows a declined plan in its own columns (TreatPlanListGrid) and refuses to sign it. The texts are made here,
// out of the module, so they are testable without a window or a database. F7 (consistency audit): the one rule for a procedure that only declined
// options hold (GetDeclinedOnly), which predeterminations read as the OpenPMS API's DeclinedOption.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;
using System.Reflection;
using CodeBase;
using DataConnectionBase;

namespace OpenPmsDentalBusiness {
	///<summary>One declined saved plan (a row of treatplandecline).</summary>
	public class TreatPlanDecline {
		public long TreatPlanDeclineNum;
		public long TreatPlanNum;
		public long TreatPlanNumChosen;
		public DateTime DateTDeclined;
	}

	public class TreatPlanDeclines {
		///<summary>The declines of the patient's plans, by the declined plan's TreatPlanNum.</summary>
		public static Dictionary<long,TreatPlanDecline> GetForPat(long patNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<Dictionary<long,TreatPlanDecline>>(MethodBase.GetCurrentMethod(),patNum);
			}
			string command="SELECT treatplandecline.TreatPlanDeclineNum,treatplandecline.TreatPlanNum,treatplandecline.TreatPlanNumChosen,"
				+"treatplandecline.DateTDeclined FROM treatplandecline "
				+"INNER JOIN treatplan ON treatplan.TreatPlanNum=treatplandecline.TreatPlanNum "
				+"WHERE treatplan.PatNum="+POut.Long(patNum);
			DataTable table=DataCore.GetTable(command);
			Dictionary<long,TreatPlanDecline> dictDeclines=new Dictionary<long,TreatPlanDecline>();
			foreach(DataRow dataRow in table.Rows) {
				TreatPlanDecline treatPlanDecline=new TreatPlanDecline {
					TreatPlanDeclineNum=PIn.Long(dataRow["TreatPlanDeclineNum"].ToString()),
					TreatPlanNum=PIn.Long(dataRow["TreatPlanNum"].ToString()),
					TreatPlanNumChosen=PIn.Long(dataRow["TreatPlanNumChosen"].ToString()),
					DateTDeclined=PIn.DateT(dataRow["DateTDeclined"].ToString()),
				};
				dictDeclines[treatPlanDecline.TreatPlanNum]=treatPlanDecline;
			}
			return dictDeclines;
		}

		///<summary>The heading of the plan the patient chose instead: the plan list's Chose column and Sign's refusal. "" when that plan is gone.</summary>
		public static string GetChosenHeading(TreatPlanDecline treatPlanDecline,IEnumerable<TreatPlan> listTreatPlansOfPat) {
			return listTreatPlansOfPat.FirstOrDefault(x => x.TreatPlanNum==treatPlanDecline.TreatPlanNumChosen)?.Heading??"";
		}

		///<summary>Sign's refusal for a declined plan.</summary>
		public static string GetSignRefusal(TreatPlanDecline treatPlanDecline,IEnumerable<TreatPlan> listTreatPlansOfPat) {
			string chosen=GetChosenHeading(treatPlanDecline,listTreatPlansOfPat);
			return Lans.g("TreatPlanDeclines","The patient declined this plan on")+" "+treatPlanDecline.DateTDeclined.ToShortDateString()
				+(chosen=="" ? "" : " "+Lans.g("TreatPlanDeclines","and chose")+" "+chosen)+". "
				+Lans.g("TreatPlanDeclines","To offer it again, save the option again.");
		}

		#region Held only by declined options (F7)
		///<summary>The one rule for a procedure that only treatment options the patient declined hold (consistency audit F7,
		///docs/specs/predetermination-decision.md, section 8; the OpenPMS API's DeclinedOption, specification 0c97d67): the procedure is treatment
		///planned (TP or TPi), its ProcNum is a ProcNumOrig on at least one saved plan (TPStatus Saved) that has a treatplandecline row, and on no
		///saved plan without one. A procedure on no saved plan is never held only by declined options. Returns those procedures, each with the date
		///of the latest decline that holds it (what the Predet column shows). Rows of plans that are not saved are ignored. Pure.</summary>
		public static Dictionary<long,DateTime> GetDeclinedOnly(IEnumerable<TreatPlanSavedProc> listSavedProcs,IReadOnlyDictionary<long,TreatPlanDecline> dictDeclines) {
			Dictionary<long,DateTime> dictDeclinedOnly=new Dictionary<long,DateTime>();
			IEnumerable<IGrouping<long,TreatPlanSavedProc>> groupsByProc=listSavedProcs
				.Where(x => x.ProcNumOrig>0 && x.TPStatus==TreatPlanStatus.Saved)
				.GroupBy(x => x.ProcNumOrig);
			foreach(IGrouping<long,TreatPlanSavedProc> group in groupsByProc) {
				if(!group.All(x => x.ProcStatus==ProcStat.TP || x.ProcStatus==ProcStat.TPi)) {
					continue;//No longer treatment planned: nothing to decide or send.
				}
				if(group.Any(x => !dictDeclines.ContainsKey(x.TreatPlanNum))) {
					continue;//An open or chosen option (a saved plan not declined) holds it.
				}
				dictDeclinedOnly[group.Key]=group.Max(x => dictDeclines[x.TreatPlanNum].DateTDeclined);
			}
			return dictDeclinedOnly;
		}

		///<summary>GetDeclinedOnly for the patient, from the database: its declines, then the procedures of its saved plans. Empty when the patient
		///declined nothing (one query then). Only the OpenPMS API writes treatplandecline, so without it this is always empty.</summary>
		public static Dictionary<long,DateTime> GetDeclinedOnlyForPat(long patNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<Dictionary<long,DateTime>>(MethodBase.GetCurrentMethod(),patNum);
			}
			Dictionary<long,TreatPlanDecline> dictDeclines=GetForPat(patNum);
			if(dictDeclines.Count==0) {
				return new Dictionary<long,DateTime>();
			}
			string command="SELECT proctp.TreatPlanNum,proctp.ProcNumOrig,treatplan.TPStatus,procedurelog.ProcStatus FROM proctp "
				+"INNER JOIN treatplan ON treatplan.TreatPlanNum=proctp.TreatPlanNum "
				+"INNER JOIN procedurelog ON procedurelog.ProcNum=proctp.ProcNumOrig "
				+"WHERE treatplan.PatNum="+POut.Long(patNum)+" AND treatplan.TPStatus="+POut.Int((int)TreatPlanStatus.Saved)+" AND proctp.ProcNumOrig>0";
			DataTable table=DataCore.GetTable(command);
			List<TreatPlanSavedProc> listSavedProcs=new List<TreatPlanSavedProc>();
			foreach(DataRow dataRow in table.Rows) {
				listSavedProcs.Add(new TreatPlanSavedProc {
					TreatPlanNum=PIn.Long(dataRow["TreatPlanNum"].ToString()),
					ProcNumOrig=PIn.Long(dataRow["ProcNumOrig"].ToString()),
					TPStatus=(TreatPlanStatus)PIn.Int(dataRow["TPStatus"].ToString()),
					ProcStatus=(ProcStat)PIn.Int(dataRow["ProcStatus"].ToString()),
				});
			}
			return GetDeclinedOnly(listSavedProcs,dictDeclines);
		}
		#endregion Held only by declined options (F7)
	}

	///<summary>A procedure on a treatment plan (a proctp row's plan and original procedure), with the plan's status and the procedure's: the input of
	///TreatPlanDeclines.GetDeclinedOnly.</summary>
	public class TreatPlanSavedProc {
		public long TreatPlanNum;
		public long ProcNumOrig;
		public TreatPlanStatus TPStatus;
		public ProcStat ProcStatus;
	}
}
