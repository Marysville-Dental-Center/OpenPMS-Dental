// API-ROWS (docs/specs/api-rows.md, section 3, "A procedure without a status"): an old row that holds 0 in ProcStatus, in the three forms in which the OpenPMS API answers it. The program's row
// is the one that the database gives, and a save says nothing of the status that nobody changed. No database exists in this suite. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Procs;
using OpenPmsDentalBusiness.Api.Rows;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class ProcedureWithoutStatusTests {
		///<summary>As it is read from the database.</summary>
		private static B.ProcStat ReadFromDatabase() {
			DataTable table=B.Crud.ProcedureCrud.ListToTable(new List<B.Procedure> { ProceduresApiKit.MakeProcedure(41) });
			table.Rows[0]["ProcStatus"]="0";
			return B.Crud.ProcedureCrud.TableToList(table)[0].ProcStatus;
		}

		[TestMethod]
		public void AProcedure_NullOrNone_IsReadAsTheDatabaseGivesIt() {
			B.ProcStat procStatDatabase=ReadFromDatabase();
			Assert.AreEqual(0,(int)procStatDatabase);
			ApiRowTable apiRowTable=ApiRowTables.Get<B.Procedure>();
			foreach(string? status in new[] { null,"None" }) {
				JsonObject jsonObject=ApiRowValues.ToJson(apiRowTable,ProceduresApiKit.MakeProcedure(41));
				jsonObject["ProcStatus"]=status;
				Assert.AreEqual(procStatDatabase,((B.Procedure)ApiRowValues.FromJson(apiRowTable,jsonObject,"getProcedure")).ProcStatus,"FromJson, "+(status??"null"));
				B.Procedure procedure=(B.Procedure)ApiRowValues.FromRead(apiRowTable,jsonObject,"getProcedure");
				Assert.AreEqual(procStatDatabase,procedure.ProcStatus,"FromRead, "+(status??"null"));
				Assert.IsFalse(ApiLeftOut.IsNotKnown(procedure,"ProcStatus"),"It is known that there is none.");
			}
			JsonObject jsonObjectMissing=ApiRowValues.ToJson(apiRowTable,ProceduresApiKit.MakeProcedure(41));
			jsonObjectMissing.Remove("ProcStatus");
			Assert.Throws<ApiException>(() => ApiRowValues.FromJson(apiRowTable,jsonObjectMissing,"getProcedure"),"A procedure's own answer always says it.");
		}

		[TestMethod]
		public void AMultiVisitLink_LeavesItOut_AndIsReadAsTheDatabaseGivesIt() {
			ApiRowTable apiRowTable=ApiReferenceLists.Get("ProcMultiVisits").Table;
			JsonObject jsonObject=ApiRowValues.ToJson(apiRowTable,new B.ProcMultiVisit { ProcMultiVisitNum=9,GroupProcMultiVisitNum=8,ProcNum=41,ProcStatus=B.ProcStat.TP,PatNum=5 });
			Assert.AreEqual(B.ProcStat.TP,((B.ProcMultiVisit)ApiRowValues.FromRead(apiRowTable,jsonObject,"getReferenceData")).ProcStatus);
			jsonObject.Remove("ProcStatus");
			B.ProcMultiVisit procMultiVisit=(B.ProcMultiVisit)ApiRowValues.FromRead(apiRowTable,jsonObject,"getReferenceData");
			Assert.AreEqual(ReadFromDatabase(),procMultiVisit.ProcStatus);
			Assert.IsFalse(ApiLeftOut.IsNotKnown(procMultiVisit,"ProcStatus"),"Whoever reads it from memory gets it, and no error.");
			Assert.AreEqual(41,procMultiVisit.ProcNum);
			jsonObject.Remove("ProcNum");
			Assert.Throws<ApiException>(() => ApiRowValues.FromRead(apiRowTable,jsonObject,"getReferenceData"));
		}

		[TestMethod]
		public void ASave_LeavesTheStatusOut_UnlessAPersonChoseOne() {
			ProceduresApiKit proceduresApiKit=new ProceduresApiKit();
			try {
				foreach(string? status in new[] { null,"None" }) {
					B.Procedure procedureOld=ProceduresApiKit.MakeProcedure(41,x => x.ProcStatus=(B.ProcStat)0);
					proceduresApiKit.Store(procedureOld);
					proceduresApiKit.ChangeElsewhere(41,"ProcStatus",status);
					proceduresApiKit.ServeSave();
					B.Procedure procedure=procedureOld.Copy();
					procedure.Surf="MOD";
					ProcedureSaves.Save(new ProcedureSave(procedure,procedureOld),null);
					JsonObject jsonObjectSent=proceduresApiKit.GetBody()["Procedure"]!.AsObject();
					CollectionAssert.AreEqual(new[] { "Surf" },jsonObjectSent.Select(x => x.Key).ToArray(),status??"null");
					Assert.AreEqual(0,(int)procedure.ProcStatus);
					procedureOld=procedure.Copy();
					procedure.ProcStatus=B.ProcStat.TP;
					ProcedureSaves.Save(new ProcedureSave(procedure,procedureOld),null);
					Assert.AreEqual("TP",(string?)proceduresApiKit.GetBody()["Procedure"]!["ProcStatus"]);
				}
			}
			finally {
				proceduresApiKit.Dispose();
			}
		}
	}
}
