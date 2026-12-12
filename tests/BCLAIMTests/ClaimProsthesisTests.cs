// CLAIM-PROSTH (docs/specs/claim-prosthesis-choice.md): Initial or Replacement of a claim's crowns, bridges and dentures, kept only on the
// procedures. The claim's value worked out from them (no prosthesis, initial, replacement with the earliest date, mixed, not chosen); a claim made
// before this counting its own box for a procedure with none; Edit Claim's choice writing every prosthesis procedure and only those; the electronic
// claim's copy leaving the procedure in the list unchanged; the messages naming both places. Synthetic codes; no database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;

namespace BCLAIMTests {
	[TestClass]
	public class ClaimProsthesisTests {
		private const long CODE_NUM_CROWN=1;
		private const long CODE_NUM_BRIDGE=2;
		private const long CODE_NUM_FILLING=3;
		private static readonly Dictionary<long,ProcedureCode> _dictCodes=new Dictionary<long,ProcedureCode> {
			{ CODE_NUM_CROWN,new ProcedureCode { CodeNum=CODE_NUM_CROWN,ProcCode="Z2740",IsProsth=true } },
			{ CODE_NUM_BRIDGE,new ProcedureCode { CodeNum=CODE_NUM_BRIDGE,ProcCode="Z6240",IsProsth=true } },
			{ CODE_NUM_FILLING,new ProcedureCode { CodeNum=CODE_NUM_FILLING,ProcCode="Z2391",IsProsth=false } },
		};

		private static ProcedureCode GetCode(long codeNum) {
			return _dictCodes[codeNum];
		}

		private static Procedure MakeProc(long procNum,long codeNum,string prosthesis="",DateTime? dateOriginal=null) {
			return new Procedure { ProcNum=procNum,CodeNum=codeNum,Prosthesis=prosthesis,DateOriginalProsth=dateOriginal??DateTime.MinValue };
		}

		[TestMethod]
		public void GetValue_FromTheProcedures() {
			Claim claimNone=new Claim { IsProsthesis="N" };
			ClaimProsthesisValue value=ClaimProsthesis.GetValue(claimNone,new[] { MakeProc(1,CODE_NUM_FILLING) },GetCode);
			Assert.AreEqual("N",value.Code,"No prosthesis procedure: No.");
			Assert.IsFalse(value.HasProsthesis);
			value=ClaimProsthesis.GetValue(claimNone,new[] { MakeProc(1,CODE_NUM_CROWN,"I"),MakeProc(2,CODE_NUM_BRIDGE,"I"),MakeProc(3,CODE_NUM_FILLING) },GetCode);
			Assert.AreEqual("I",value.Code,"Every prosthesis initial: Initial, whatever the claim's own box says.");
			Assert.IsTrue(value.HasProsthesis);
			value=ClaimProsthesis.GetValue(claimNone,new[] { MakeProc(1,CODE_NUM_CROWN,"I"),MakeProc(2,CODE_NUM_BRIDGE,"R",new DateTime(2019,5,2)),
				MakeProc(3,CODE_NUM_BRIDGE,"R",new DateTime(2016,8,9)) },GetCode);
			Assert.AreEqual("R",value.Code,"Any replacement: Replacement.");
			Assert.AreEqual(new DateTime(2016,8,9),value.DatePrior,"The earliest original date.");
			value=ClaimProsthesis.GetValue(claimNone,new[] { MakeProc(1,CODE_NUM_CROWN,"I"),MakeProc(2,CODE_NUM_BRIDGE) },GetCode);
			Assert.AreEqual("",value.Code,"A prosthesis not chosen yet: nothing chosen.");
		}

		[TestMethod]
		public void GetValue_AClaimMadeBefore_CountsItsBoxForProceduresWithNone() {
			Claim claimInitial=new Claim { IsProsthesis="I" };
			ClaimProsthesisValue value=ClaimProsthesis.GetValue(claimInitial,new[] { MakeProc(1,CODE_NUM_CROWN) },GetCode);
			Assert.AreEqual("I",value.Code,"The reported claim: Initial chosen on the claim, none on the crown.");
			Claim claimReplacement=new Claim { IsProsthesis="R",PriorDate=new DateTime(2018,3,4) };
			value=ClaimProsthesis.GetValue(claimReplacement,new[] { MakeProc(1,CODE_NUM_CROWN),MakeProc(2,CODE_NUM_BRIDGE,"I") },GetCode);
			Assert.AreEqual("R",value.Code);
			Assert.AreEqual(new DateTime(2018,3,4),value.DatePrior,"The claim's prior date for the procedure with none.");
			value=ClaimProsthesis.GetValue(claimInitial,new[] { MakeProc(1,CODE_NUM_CROWN,"R",new DateTime(2015,1,2)) },GetCode);
			Assert.AreEqual("R",value.Code,"A procedure's own choice wins over the claim's box.");
		}

		[TestMethod]
		public void ForClaim_FillsACopy_TheListIsUnchanged() {
			Procedure procedure=MakeProc(1,CODE_NUM_CROWN);
			Claim claim=new Claim { IsProsthesis="R",PriorDate=new DateTime(2018,3,4) };
			Procedure procedureSent=ClaimProsthesis.ForClaim(procedure,GetCode(CODE_NUM_CROWN),claim);
			Assert.AreEqual("R",procedureSent.Prosthesis);
			Assert.AreEqual(new DateTime(2018,3,4),procedureSent.DateOriginalProsth);
			Assert.AreEqual("",procedure.Prosthesis,"The procedure in the list keeps what was entered in it.");
			Assert.AreEqual(DateTime.MinValue,procedure.DateOriginalProsth);
			Procedure procedureFilling=MakeProc(2,CODE_NUM_FILLING);
			Assert.AreSame(procedureFilling,ClaimProsthesis.ForClaim(procedureFilling,GetCode(CODE_NUM_FILLING),claim),"Not a prosthesis: untouched.");
			Procedure procedureOwn=MakeProc(3,CODE_NUM_BRIDGE,"I");
			Assert.AreSame(procedureOwn,ClaimProsthesis.ForClaim(procedureOwn,GetCode(CODE_NUM_BRIDGE),claim),"Its own choice: untouched.");
			Assert.AreSame(procedure,ClaimProsthesis.ForClaim(procedure,GetCode(CODE_NUM_CROWN),new Claim { IsProsthesis="N" }),"The claim's No covers nothing.");
		}

		[TestMethod]
		public void GetChanges_WritesEveryProsthesis_OnlyThose() {
			List<Procedure> listProcs=new List<Procedure> { MakeProc(1,CODE_NUM_CROWN),MakeProc(2,CODE_NUM_BRIDGE,"R",new DateTime(2015,1,2)),
				MakeProc(3,CODE_NUM_FILLING),MakeProc(4,CODE_NUM_CROWN,"I") };
			List<(Procedure procedureNew,Procedure procedureOld)> listChanges=ClaimProsthesis.GetChanges(listProcs,GetCode,"I",DateTime.MinValue,isBlankOnly:false);
			CollectionAssert.AreEquivalent(new long[] { 1,2 },listChanges.Select(x => x.procedureNew.ProcNum).ToList(),"Prostheses not already Initial.");
			Assert.IsTrue(listChanges.All(x => x.procedureNew.Prosthesis=="I" && x.procedureNew.DateOriginalProsth==DateTime.MinValue));
			Assert.AreEqual("R",listProcs[1].Prosthesis,"The procedures passed in are not changed; the caller saves the copies.");
			listChanges=ClaimProsthesis.GetChanges(listProcs,GetCode,"R",new DateTime(2017,6,7),isBlankOnly:true);
			Assert.AreEqual(1,listChanges.Count,"A claim made before this: only the procedure with no choice of its own.");
			Assert.AreEqual(1,listChanges[0].procedureNew.ProcNum);
			Assert.AreEqual(new DateTime(2017,6,7),listChanges[0].procedureNew.DateOriginalProsth);
			Assert.AreEqual(0,ClaimProsthesis.GetChanges(listProcs,GetCode,"N",DateTime.MinValue,isBlankOnly:false).Count,"No writes nothing.");
			Assert.AreEqual(0,ClaimProsthesis.GetChanges(listProcs,GetCode,"",DateTime.MinValue,isBlankOnly:true).Count,"Nothing chosen writes nothing.");
		}

		[TestMethod]
		public void GetProcsOnClaim_EachOnce_PaymentsSkipped() {
			List<ClaimProc> listClaimProcs=new List<ClaimProc> { new ClaimProc { ProcNum=1 },new ClaimProc { ProcNum=1 },new ClaimProc { ProcNum=0 },new ClaimProc { ProcNum=3 } };
			List<Procedure> listProcs=new List<Procedure> { MakeProc(1,CODE_NUM_CROWN),MakeProc(2,CODE_NUM_CROWN),MakeProc(3,CODE_NUM_FILLING) };
			CollectionAssert.AreEqual(new long[] { 1,3 },ClaimProsthesis.GetProcsOnClaim(listClaimProcs,listProcs).Select(x => x.ProcNum).ToList());
		}

		[TestMethod]
		public void Messages_NameBothPlaces() {
			string message=ClaimProsthesis.GetMessageMissing(GetCode(CODE_NUM_CROWN));
			StringAssert.StartsWith(message,"Z2740 ");
			StringAssert.Contains(message,"claim's Crown, Bridge, or Denture");
			StringAssert.Contains(message,"procedure's Prosthesis Replacement");
			StringAssert.Contains(ClaimProsthesis.GetMessageMissingDate(GetCode(CODE_NUM_CROWN)),"Prior Date of Placement");
		}
	}
}
