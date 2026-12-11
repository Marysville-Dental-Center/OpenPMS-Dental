// Declined treatment plans (docs/specs/declined-treatment-plans.md; package TP-DECLINE; owner, 2026-12-10: "I still want a record of rejected
// options"). The OpenPMS API records in treatplandecline each saved plan the patient declined by signing another; the program only reads the
// table: the Treatment Plan module shows a declined plan in its own columns (TreatPlanListGrid) and refuses to sign it. The texts are made here,
// out of the module, so they are testable without a window or a database.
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
	}
}
