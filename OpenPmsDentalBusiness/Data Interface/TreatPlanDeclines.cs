// Declined treatment plans (docs/specs/declined-treatment-plans.md; package TP-DECLINE; owner, 2026-12-10: "I still want a record of rejected
// options"). The OpenPMS API records in treatplandecline each saved plan the patient declined by signing another; the program only reads the
// table: the Treatment Plan module labels a declined plan and refuses to sign it. The labels are made here, out of the module, so they are
// testable without a window or a database.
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

		///<summary>The second line of a declined plan's Heading in the plan list: "Declined 12/10/2026, chose Option B" for an unsigned plan, "Signed
		///12/1/2026, later declined 12/10/2026, chose Option B" for a signed one. The chosen plan's heading is left out when it is not among the
		///patient's plans (deleted). Dates in the user's culture: a person reads them.</summary>
		public static string GetLabel(TreatPlan treatPlan,TreatPlanDecline treatPlanDecline,IEnumerable<TreatPlan> listTreatPlansOfPat) {
			string chosen=listTreatPlansOfPat.FirstOrDefault(x => x.TreatPlanNum==treatPlanDecline.TreatPlanNumChosen)?.Heading??"";
			string declined=treatPlanDecline.DateTDeclined.ToShortDateString();
			string label;
			if(string.IsNullOrEmpty(treatPlan.Signature)) {
				label=Lans.g("TreatPlanDeclines","Declined")+" "+declined;
			}
			else {
				string signed=treatPlan.DateTSigned.Year>1880 ? " "+treatPlan.DateTSigned.ToShortDateString() : "";
				label=Lans.g("TreatPlanDeclines","Signed")+signed+", "+Lans.g("TreatPlanDeclines","later declined")+" "+declined;
			}
			if(chosen!="") {
				label+=", "+Lans.g("TreatPlanDeclines","chose")+" "+chosen;
			}
			return label;
		}

		///<summary>Sign's refusal for a declined plan.</summary>
		public static string GetSignRefusal(TreatPlanDecline treatPlanDecline,IEnumerable<TreatPlan> listTreatPlansOfPat) {
			string chosen=listTreatPlansOfPat.FirstOrDefault(x => x.TreatPlanNum==treatPlanDecline.TreatPlanNumChosen)?.Heading??"";
			return Lans.g("TreatPlanDeclines","The patient declined this plan on")+" "+treatPlanDecline.DateTDeclined.ToShortDateString()
				+(chosen=="" ? "" : " "+Lans.g("TreatPlanDeclines","and chose")+" "+chosen)+". "
				+Lans.g("TreatPlanDeclines","To offer it again, save the option again.");
		}
	}
}
