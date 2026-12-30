// PLAIN-READS (docs/port-notes/PLAIN-READS.md): ortho cases and the procedures that belong to them, through the OpenPMS API, with the questions counted. No database exists in this suite: a reader that asks it fails.
// Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class OrthoRowsTests {
		private const long PATIENT=21;
		private const long OTHER=22;
		private PlainRowsKit _kit=null!;
		private long _orthoCaseNumDone,_orthoCaseNumActive,_procNumBanding,_procNumVisit,_procNumFree,_procNumOther;

		[TestInitialize]
		public void TestInitialize() {
			_kit=new PlainRowsKit(ApiArea.Procedures,ApiArea.Patients);
			_procNumBanding=AddProcedure(PATIENT);
			_procNumVisit=AddProcedure(PATIENT);
			_procNumFree=AddProcedure(PATIENT);
			_procNumOther=AddProcedure(OTHER);
			_orthoCaseNumDone=_kit.Add<B.OrthoCase>(new JsonObject { ["PatNum"]=PATIENT,["IsActive"]=false });
			_orthoCaseNumActive=_kit.Add<B.OrthoCase>(new JsonObject { ["PatNum"]=PATIENT,["IsActive"]=true });
			AddLink(_procNumBanding,"Banding");
			AddLink(_procNumVisit,"Visit");
			_kit.TakeRequests();
		}

		[TestCleanup]
		public void TestCleanup() {
			_kit.Dispose();
		}

		private long AddProcedure(long patNum) {
			return _kit.Add<B.Procedure>(new JsonObject { ["PatNum"]=patNum,["ProcDate"]="2026-11-02",["ProcStatus"]="C" });
		}

		private void AddLink(long procNum,string procLinkType) {
			_kit.Add<B.OrthoProcLink>(new JsonObject { ["OrthoCaseNum"]=_orthoCaseNumActive,["ProcNum"]=procNum,["ProcLinkType"]=procLinkType });
		}

		private static string GetProcNums(IEnumerable<B.OrthoProcLink> enumerableOrthoProcLinks) {
			return string.Join(",",enumerableOrthoProcLinks.Select(x => x.ProcNum));
		}

		[TestMethod]
		public void TheProceduresOfACase() {
			Assert.AreEqual(_procNumBanding+","+_procNumVisit,GetProcNums(B.OrthoProcLinks.GetManyByOrthoCase(_orthoCaseNumActive)));
			Assert.AreEqual(_procNumBanding,B.OrthoProcLinks.GetByType(_orthoCaseNumActive,B.OrthoProcType.Banding).ProcNum);
			Assert.IsNull(B.OrthoProcLinks.GetByType(_orthoCaseNumActive,B.OrthoProcType.Debond));
			Assert.AreEqual(_procNumVisit.ToString(),GetProcNums(B.OrthoProcLinks.GetVisitLinksForOrthoCase(_orthoCaseNumActive)));
			Assert.AreEqual(4,_kit.TakeRequests().Count);
			Assert.AreEqual(2,B.OrthoProcLinks.GetManyByOrthoCases(new List<long> { _orthoCaseNumDone,_orthoCaseNumActive }).Count);
			Assert.AreEqual(1,_kit.TakeRequests().Count);
			Assert.AreEqual(0,B.OrthoProcLinks.GetManyByOrthoCases(new List<long> { 0 }).Count);
			Assert.AreEqual(0,_kit.TakeRequests().Count,"nothing is asked for no case");
		}

		///<summary>One procedure is one question. Several are found by their patients, never by one question for each.</summary>
		[TestMethod]
		public void OfAProcedure_AndOfSeveral() {
			Assert.IsTrue(B.OrthoProcLinks.IsProcLinked(_procNumVisit));
			Assert.IsFalse(B.OrthoProcLinks.IsProcLinked(_procNumFree));
			Assert.IsNull(B.OrthoProcLinks.GetByProcNum(_procNumFree));
			Assert.AreEqual(3,_kit.TakeRequests().Count);
			Assert.IsFalse(B.OrthoProcLinks.IsProcLinked(0));
			Assert.AreEqual(0,_kit.TakeRequests().Count);
			Assert.AreEqual(_procNumVisit.ToString(),GetProcNums(B.OrthoProcLinks.GetManyForProcs(new List<long> { _procNumFree,_procNumVisit,_procNumOther })));
			Assert.AreEqual(3,_kit.TakeRequests().Count);
			Assert.AreEqual(0,B.OrthoProcLinks.GetManyForProcs(new List<long> { _procNumOther,AddProcedure(OTHER) }).Count);
			Assert.AreEqual(2,_kit.TakeRequests().Count,"The patient has no ortho case.");
		}

		[TestMethod]
		public void TheCasesOfPatients_AndTheActiveOne() {
			Assert.AreEqual(2,B.OrthoCases.GetManyForPats(new List<long> { PATIENT,OTHER }).Count);
			Assert.AreEqual(_orthoCaseNumActive,B.OrthoCases.GetActiveForPat(PATIENT).OrthoCaseNum);
			Assert.IsNull(B.OrthoCases.GetActiveForPat(OTHER));
			Assert.AreEqual(_orthoCaseNumActive,B.OrthoCases.GetActiveForPats(new List<long> { PATIENT,OTHER }).Single().OrthoCaseNum);
			Assert.AreEqual(4,_kit.TakeRequests().Count);
		}

		///<summary>Edit Race and Ethnicity.</summary>
		[TestMethod]
		public void TheCodesOfRacesAndEthnicities() {
			_kit.Add<B.Cdcrec>(new JsonObject { ["CdcrecCode"]="2106-3",["HeirarchicalCode"]="R5",["Description"]="WHITE" });
			_kit.Add<B.Cdcrec>(new JsonObject { ["CdcrecCode"]="2135-2",["HeirarchicalCode"]="E1",["Description"]="HISPANIC OR LATINO" });
			CollectionAssert.AreEqual(new[] { "R5","E1" },B.Cdcrecs.GetAll().Select(x => x.HeirarchicalCode).ToList());
			CollectionAssert.AreEqual(new[] { "GET /cdcrecs" },_kit.TakeRequests().Select(x => x.Split('?')[0]).ToList());
		}
	}
}
