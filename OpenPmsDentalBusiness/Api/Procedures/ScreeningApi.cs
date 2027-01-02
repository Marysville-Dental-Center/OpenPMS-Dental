// School screenings (docs/specs/api-procedures.md, 7.1): the procedures a screening sheet plans and completes, entered through the OpenPMS API with the Source that
// writes the screening's log line and dates no first visit.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;

namespace OpenPmsDentalBusiness.Api.Procs {
	///<summary>A procedure ticked on a screening sheet. Immutable.</summary>
	public sealed class ScreeningProcedure {
		public string ProcCode { get; }
		public ProcStat ProcStatus { get; }
		///<summary>"" for a code of the whole mouth.</summary>
		public string ToothNum { get; }
		public string Surf { get; }

		public ScreeningProcedure(string procCode,ProcStat procStatus,string toothNum="",string surf="") {
			ProcCode=procCode;
			ProcStatus=procStatus;
			ToothNum=toothNum;
			Surf=surf;
		}

		///<summary>As staff know it: its code, tooth and surfaces.</summary>
		public string GetName() {
			return ProcCode+(ToothNum=="" ? "" : " #"+Tooth.Display(ToothNum))+(Surf=="" ? "" : " "+Surf);
		}
	}

	public static class ScreeningApi {
		private const string LAN="Screens";

		///<summary>Enters them in order, each by itself. A sealant planned already is not planned again, and is completed where it is. provNum: 0 for the patient's own.
		///funcFindPlanned: the planned procedure of the same tooth and surfaces, null for none. funcGetCodeNum: 0 for a code the practice does not have,
		///which is refused. Returns what was refused and why, in words for the user; "" when nothing was.</summary>
		public static string Enter(long patNum,long provNum,long clinicNum,List<ScreeningProcedure> listScreeningProcedures,Func<ScreeningProcedure,Procedure?> funcFindPlanned,
			Func<string,long> funcGetCodeNum)
		{
			List<(string name,string reason)> listRefused=new List<(string,string)>();
			string reasonAll="";
			foreach(ScreeningProcedure screeningProcedure in listScreeningProcedures) {
				long codeNum=funcGetCodeNum(screeningProcedure.ProcCode);
				if(codeNum<1) {
					listRefused.Add((screeningProcedure.GetName(),GetTextNoCode()));
					continue;
				}
				if(reasonAll!="") {//the API does not answer: the others would wait for it one after another
					listRefused.Add((screeningProcedure.GetName(),reasonAll));
					continue;
				}
				try {
					ProceduresArea.IsRouted();//throws when the API cannot be used
					EnterOne(patNum,provNum,clinicNum,codeNum,screeningProcedure,screeningProcedure.ToothNum=="" ? null : funcFindPlanned(screeningProcedure));
				}
				catch(ApiException ex) {
					string reason=ProcedureCalls.GetUserText(ex);
					listRefused.Add((screeningProcedure.GetName(),reason));
					if(ex is ApiUnavailableException) {
						reasonAll=reason;
					}
				}
			}
			return GetTextRefused(listRefused);
		}

		///<summary>Why a procedure is not entered whose code is not in the practice's list.</summary>
		public static string GetTextNoCode() {
			return Lans.g(LAN,"The practice has no such procedure code.");
		}

		///<summary>What the user is told of the procedures that are not in the chart, by reason; "" for none. The same words for the API's refusals and the program's
		///own (Screens.ProcessScreenChart).</summary>
		public static string GetTextRefused(List<(string name,string reason)> listRefused) {
			if(listRefused.Count==0) {
				return "";
			}
			return Lans.g(LAN,"The screening is saved, but these procedures were not entered in the chart. Enter them there:")+"\r\n"
				+string.Join("\r\n",listRefused.GroupBy(x => x.reason).Select(x => string.Join(", ",x.Select(y => y.name))+"\r\n"+x.Key));
		}

		private static void EnterOne(long patNum,long provNum,long clinicNum,long codeNum,ScreeningProcedure screeningProcedure,Procedure? procedurePlanned) {
			if(procedurePlanned!=null) {
				if(screeningProcedure.ProcStatus==ProcStat.C) {
					ProcedureSaves.ChangeStatuses(new List<Procedure> { procedurePlanned },ProcStat.C,DateTime.MinValue,provNum,null,ProcedureSources.Screening);
				}
				return;
			}
			JsonObject jsonObjectEntry=new JsonObject { ["CodeNum"]=codeNum,["ProcStatus"]=screeningProcedure.ProcStatus.ToString(),
				["ClinicNum"]=clinicNum>0 ? JsonValue.Create(clinicNum) : null };
			if(provNum>0) {
				jsonObjectEntry["ProvNum"]=provNum;
			}
			if(screeningProcedure.ToothNum!="") {
				jsonObjectEntry["ToothNum"]=screeningProcedure.ToothNum;
				jsonObjectEntry["Surf"]=screeningProcedure.Surf;
			}
			ProcedureSaves.Enter(new Procedure { PatNum=patNum },jsonObjectEntry,ProcedureSources.Screening);
		}
	}
}
