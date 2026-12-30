// A lingual Class V surface (docs/specs/lingual-class-v.md; package LINGUAL-V; owner, 2026-12-22: "Build it"). A lingual Class V is saved as
// L in procedurelog.Surf, which Open Dental and the claims read as the lingual surface, and marked by a row of the fork table
// proclingualclassv. This class reads the marks of a patient or of a list of procedures and sets or clears one procedure's mark; the lists that
// show surfaces pass the marks to Tooth.SurfMarkLingualClassV, which shows the L of a marked procedure as L5.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Reflection;
using CodeBase;
using DataConnectionBase;
using OpenPmsDentalBusiness.Api.Rows;

namespace OpenPmsDentalBusiness {
	public class ProcLingualClassVs {
		///<summary>The patient's procedures marked as a lingual Class V.</summary>
		public static List<long> GetProcNumsForPat(long patNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<long>>(MethodBase.GetCurrentMethod(),patNum);
			}
			string command="SELECT proclingualclassv.ProcNum FROM proclingualclassv "
				+"INNER JOIN procedurelog ON procedurelog.ProcNum=proclingualclassv.ProcNum "
				+"WHERE procedurelog.PatNum="+POut.Long(patNum);
			return Db.GetListLong(command);
		}

		///<summary>Those of the procedures marked as a lingual Class V.</summary>
		public static List<long> GetProcNumsForProcs(List<long> listProcNums) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<long>>(MethodBase.GetCurrentMethod(),listProcNums);
			}
			List<long> listProcNumsDistinct=(listProcNums??new List<long>()).Where(x => x>0).Distinct().ToList();
			if(listProcNumsDistinct.Count==0) {
				return new List<long>();
			}
			if(Api.Procs.ProcedureRows.IsOn()) {//READS-TP
				return Api.Procs.ProcedureRows.GetLingualClassV(listProcNumsDistinct);
			}
			string command="SELECT ProcNum FROM proclingualclassv WHERE ProcNum IN ("+string.Join(",",listProcNumsDistinct.Select(x => POut.Long(x)))+")";
			return Db.GetListLong(command);
		}

		///<summary>The marks of the patient's procedures, for the lists that show them.</summary>
		public static HashSet<long> GetForPat(long patNum) {
			Meth.NoCheckMiddleTierRole();
			return new HashSet<long>(GetProcNumsForPat(patNum));
		}

		///<summary>The marks of the procedures, for the lists that show them.</summary>
		public static HashSet<long> GetForProcs(List<long> listProcNums) {
			Meth.NoCheckMiddleTierRole();
			return new HashSet<long>(GetProcNumsForProcs(listProcNums));
		}

		///<summary>The procedure's surfaces with its lingual Class V marked (L5), for Tooth.SurfTidyFromDbToDisplay.</summary>
		public static string MarkSurf(Procedure procedure,HashSet<long>? hashSetMarked) {
			Meth.NoCheckMiddleTierRole();
			return Tooth.SurfMarkLingualClassV(procedure.Surf,hashSetMarked!=null && hashSetMarked.Contains(procedure.ProcNum));
		}

		///<summary>The procedure's surfaces as shown (Tooth.SurfTidyFromDbToDisplay), with its lingual Class V as L5. Reads the mark only for a saved
		///procedure whose surfaces have L and that did not bring it along from the OpenPMS API, so a list pays a query only for those rows; a list of a whole chart reads GetForPat once instead.</summary>
		public static string SurfToDisplay(Procedure procedure) {
			Meth.NoCheckMiddleTierRole();
			string surf=procedure.Surf??"";
			bool isLingualClassV=surf.Contains("L") && procedure.ProcNum>0 && (procedure.IsLingualClassV??GetProcNumsForProcs(new List<long> { procedure.ProcNum }).Count>0);
			return SurfToDisplay(procedure,isLingualClassV);
		}

		///<summary>The same, when it is known whether the procedure is a lingual Class V.</summary>
		public static string SurfToDisplay(Procedure procedure,bool isLingualClassV) {
			Meth.NoCheckMiddleTierRole();
			return Tooth.SurfTidyFromDbToDisplay(Tooth.SurfMarkLingualClassV(procedure.Surf??"",isLingualClassV),procedure.ToothNum);
		}

		///<summary>Marks the procedure as a lingual Class V, or clears its mark. A procedure is marked only when its surfaces have L; the caller
		///passes what the surfaces as typed or chosen said (Tooth.HasLingualClassV).</summary>
		public static void Set(long procNum,bool isLingualClassV) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),procNum,isLingualClassV);
				return;
			}
			Api.Procs.ProceduresArea.CheckDirect("ProcLingualClassVs.Set");//MA-ROUTE-PROC: with the procedure's save (IsLingualClassV)
			if(procNum<=0) {
				return;
			}
			if(isLingualClassV) {
				Db.NonQ("INSERT IGNORE INTO proclingualclassv (ProcNum) VALUES ("+POut.Long(procNum)+")");
				return;
			}
			Db.NonQ("DELETE FROM proclingualclassv WHERE ProcNum="+POut.Long(procNum));
		}

		///<summary>Keeps the procedure's mark as its surfaces were typed or chosen (L5 marks it; L or no L clears it). Called after the procedure is
		///saved, with the surfaces as shown.</summary>
		public static void SetFromDisplay(long procNum,string surfDb,string surfDisplay) {
			Meth.NoCheckMiddleTierRole();
			Set(procNum,(surfDb??"").Contains("L") && Tooth.HasLingualClassV(surfDisplay));
		}
	}
}
