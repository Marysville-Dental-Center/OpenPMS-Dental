// READS-TP (docs/port-notes/READS-TP.md, "The small windows"): what the rules for notes read of a procedure and of a group note, and Sign Note's list, from the database and through the OpenPMS API over the same made-up
// data: the same, and through the API without a question to the database. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using BPROCTests;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Procs;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	public partial class ProcedureWindowTests {
		private static string ToText(B.Procedure? procedure) {
			return procedure==null ? "gone" : string.Join("|",procedure.ProcNum,procedure.ProcStatus,procedure.CodeNum,procedure.Surf,procedure.Note,procedure.UserNum,procedure.Signature,procedure.UserNum2,procedure.Signature2,
				procedure.SigIsTopaz);
		}

		///<summary>What the rules look at, as text.</summary>
		private static string GetFacts() {
			List<long> listProcNums=new List<long> { _procNumGroup,_procNumSigned,_procNumGroupTwice,_chartDb.ProcNumPlan,999999 };
			Dictionary<long,B.Procedure> dictProcedures=B.ProcNoteEditing.LoadProcedures(listProcNums);
			List<string> listFacts=listProcNums.ConvertAll(x => ToText(dictProcedures.GetValueOrDefault(x)));
			listFacts.AddRange(listProcNums.Select(x => ToText(B.ProcNoteEditing.LoadProcedure(x))));
			foreach(long groupNum in new[] { _procNumGroup,_procNumGroupTwice,_procNumSigned,0 }) {
				listFacts.Add("links "+string.Join(",",B.ProcGroupItems.GetForGroup(groupNum).Select(x => x.ProcGroupItemNum+" "+x.ProcNum+" "+x.GroupNum)));
				listFacts.Add("statuses "+string.Join(",",B.ProcNoteEditing.GetGroupProcStats(groupNum).OrderBy(x => x)));
			}
			listFacts.AddRange(new[] { _procNumGroup,_procNumSigned }.Select(x => B.ProcNoteEditing.CanEdit(dictProcedures[x],isAuditMode:false)).Select(x => x.State+" "+x.Reason));
			return string.Join("\n",listFacts);
		}

		[TestMethod]
		[Timeout(180000)]
		public void TheRulesForNotes_SeeTheSame_FromTheDatabase_AndFromTheApi() {
			WindowRig.Run(() => {
				string byDatabase;
				using(Rig rig=new Rig(isApi:false)) {
					byDatabase=GetFacts();
				}
				StringAssert.Contains(byDatabase,"links "+B.ProcGroupItems.GetForGroup(_procNumGroup)[0].ProcGroupItemNum);
				using Rig rigApi=new Rig(isApi:true);
				string byApi="";
				Assert.AreEqual("",string.Join("\n",GetCommands(() => byApi=GetFacts())));
				Assert.AreEqual(byDatabase,byApi);
			});
		}

		[TestMethod]
		[Timeout(180000)]
		public void SignNote_ShowsTheSame_AndAsksForAllNotesAtOnce() {
			WindowRig.Run(() => {
				List<string> listTexts=new List<string>();
				foreach(bool isApi in new[] { false,true }) {
					using Rig rig=new Rig(isApi);
					if(isApi) {
						rig.TakeCalls();
					}
					using FormSignNotes formSignNotes=new FormSignNotes(new List<long> { _procNumSigned,_procNumClaimed,_chartDb.ProcNumPlan,_procNumGroup,999999 },_ => false);
					List<string> listCommands=GetCommands(() => typeof(FormSignNotes).GetMethod("FillGrid",FLAGS)!.Invoke(formSignNotes,null));
					OpenPmsDental.UI.GridOD gridNotes=(OpenPmsDental.UI.GridOD)typeof(FormSignNotes).GetField("gridNotes",FLAGS)!.GetValue(formSignNotes)!;
					listTexts.Add(string.Join("\n",gridNotes.ListGridRows.Select(x => string.Join("|",x.Cells.Select(y => y.Text)))));
					if(isApi) {
						Assert.AreEqual("",string.Join("\n",listCommands));
						List<string> listCalls=rig.TakeCalls();
						Assert.AreEqual(1,listCalls.Count(x => x=="GET /procnotes"),string.Join(", ",listCalls));
						Assert.AreEqual(1,listCalls.Count(x => x=="GET /procedurelogs"),string.Join(", ",listCalls));
					}
				}
				StringAssert.Contains(listTexts[0],"Already signed.");
				Assert.AreEqual(listTexts[0],listTexts[1]);
			});
		}

		///<summary>LINGUAL-V: the mark comes with the procedure, and a list of numbers is asked for at once. An answer that does not say it of a lingual surface is refused.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void ALingualClassV_ComesWithTheProcedure() {
			WindowRig.Run(() => {
				using Rig rig=new Rig(isApi:true);
				ApiRouting.FuncIsReadRoutedOverride=x => false;
				B.Procedure procedure=B.Procedures.GetOneProc(_procNumClaimed,false);
				List<long> listProcNums=new List<long> { _procNumClaimed,_procNumSigned };
				B.DataCore.NonQ("UPDATE procedurelog SET Surf='L',ToothNum='3' WHERE ProcNum IN("+string.Join(",",listProcNums)+")");
				B.DataCore.NonQ("INSERT INTO proclingualclassv (ProcNum) VALUES("+_procNumClaimed+")");
				try {
					string GetShown() => string.Join(",",B.ProcLingualClassVs.GetProcNumsForProcs(listProcNums))+" "+string.Join(",",B.Procedures.GetManyProc(listProcNums,false).OrderBy(x => x.ProcNum)
						.Select(x => B.ProcLingualClassVs.SurfToDisplay(x)));
					string byDatabase=GetShown();
					StringAssert.Contains(byDatabase,"L5");
					ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.Procedures;
					string byApi="";
					rig.TakeCalls();
					Assert.AreEqual("",string.Join("\n",GetCommands(() => byApi=GetShown())));
					Assert.AreEqual(byDatabase,byApi);
					Assert.AreEqual(2,rig.TakeCalls().Count,"One for the numbers, one for the procedures, none for a row.");
				}
				finally {
					ApiRouting.FuncIsReadRoutedOverride=x => false;
					B.DataCore.NonQ("DELETE FROM proclingualclassv WHERE ProcNum="+_procNumClaimed);
					B.DataCore.NonQ("UPDATE procedurelog SET Surf='"+B.POut.String(procedure.Surf)+"',ToothNum='"+B.POut.String(procedure.ToothNum)+"' WHERE ProcNum IN("+string.Join(",",listProcNums)+")");
				}
			});
		}

		///<summary>The hashes of a patient's chart letters, by which an edited copy on this computer is known to be stored: the old versions too.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void TheHashesOfChartLetters_AreAskedForWithTheOldVersions() {
			WindowRig.Run(() => {
				using Rig rig=new Rig(isApi:true);
				ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.Images;
				Dictionary<string,string>? dictQuery=null;
				rig.Kit!.Lists.Serve(ApiOperations.ListChartLetters,call => {
					dictQuery=call.Query;
					return new JsonObject { ["Items"]=new JsonArray(new[] { (71L,"aa","Replaced"),(72L,"bb","Current") }.Select(x => (JsonNode?)System.Text.Json.JsonSerializer.SerializeToNode(new ChartLetter { DocNum=x.Item1,
						ChartLetterHash=x.Item2,Status=x.Item3,PatNum=_chartDb.Anna.PatNum,DateCreated=DateTimeOffset.Now,ETag="\"d\"" },
						new System.Text.Json.JsonSerializerOptions(OpenPmsDentalBusiness.Api.ApiJson.Options) { DefaultIgnoreCondition=System.Text.Json.Serialization.JsonIgnoreCondition.Never })).ToArray()) };
				});
				System.Data.DataTable? table=null;
				Assert.AreEqual("",string.Join("\n",GetCommands(() => table=B.ChartLetters.GetHashTableForPatient(_chartDb.Anna.PatNum))));
				Assert.AreEqual("71 aa,72 bb",string.Join(",",table!.Rows.Cast<System.Data.DataRow>().Select(x => x["DocNum"]+" "+x["ChartLetterHash"])));
				Assert.AreEqual("true",dictQuery!["History"]);
				Assert.AreEqual(_chartDb.Anna.PatNum.ToString(System.Globalization.CultureInfo.InvariantCulture),dictQuery["PatNum"]);
			});
		}
	}
}
