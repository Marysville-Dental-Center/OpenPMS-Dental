// What is read in an answer of Canada's claim networks (docs/specs/canada-claims-program.md, C3), held against the rows that the program wrote from the same answer (Canadian.EOBImportHelper).
// Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Eclaims;
using Claim=OpenPmsDentalBusiness.Claim;
using ClaimProc=OpenPmsDentalBusiness.ClaimProc;
using Patient=OpenPmsDentalBusiness.Patient;
using Procedure=OpenPmsDentalBusiness.Procedure;

namespace BCLAIMTests {
	[TestClass]
	public class CanadaAnswerTests {
		private const string ELECT_ID="770001";
		private CanadaKit _kit=null!;

		[TestInitialize]
		public void TestInitialize() {
			BClaimDb.Begin();
			_kit=new CanadaKit();
		}

		[TestCleanup]
		public void TestCleanup() {
			_kit?.Dispose();
		}

		private static string Message(string version="04") {
			return "SYNPREFIX   "+"000123"+version+"01"+ELECT_ID;
		}

		///<summary>Two labs on the first line, a deductible, two notes, one of them in two parts, and a procedure that the carrier put in the place of line 2.</summary>
		private static string WholeEob(string type="21") {
			List<(string,string)> listFields=new List<(string,string)> { ("A05",ELECT_ID),("A07","0"),("A11","N"),("B01",CanadaKit.ProviderNumber),("B02",CanadaKit.OfficeNumber),("G01","SYNREF 1") };
			if(type=="21") {
				listFields.Add(("G03","20260302"));
			}
			listFields.AddRange(new[] { ("G04","96550"),("G27","E"),("F06","3"),("G10","1"),("G11","3"),("G28","50000"),("G29","500"),("G30","") });
			listFields.AddRange(type=="21" ? new[] { ("F01","4"),("G33","0"),("G55","50000"),("G39","0"),("G42","1") } : new[] { ("G39","0"),("G42","1"),("G46","1"),("G47","1") });
			listFields.AddRange(Line(1,"64040","500","80","51232","8000","100","7000","4020","50","2010","1","2"));
			listFields.AddRange(Line(2,"0","0","0","0","0","0","0","0","0","0","0","0"));
			listFields.AddRange(Line(3,"4500","0","100","4500","0","0","0","0","0","0","2","0"));
			listFields.AddRange(new[] { ("G18","      2"),("G19","99903"),("G20","9000"),("G44","1000"),("G21","250"),("G22","70"),("G23","6300"),("G24","2"),("G25","0") });
			listFields.AddRange(new[] { ("G41","1"),("G45","1"),("G26","First note,"),("G41","1"),("G45","1"),("G26"," continued"),("G41","1"),("G45","2"),("G26","Second note") });
			return CanadaKit.Answer(Message(),type,listFields.ToArray()).Substring(8);
		}

		private static (string,string)[] Line(int number,string eligible,string deductible,string percentage,string benefit,string lab1Deductible,string lab1Percentage,string lab1Benefit,string lab2Deductible,
			string lab2Percentage,string lab2Benefit,string note1,string note2)
		{
			return new[] { ("F07",number.ToString(CultureInfo.InvariantCulture)),("G12",eligible),("G13",deductible),("G14",percentage),("G15",benefit),("G43","0"),("G56",lab1Deductible),("G57",lab1Percentage),
				("G58",lab1Benefit),("G02","0"),("G59",lab2Deductible),("G60",lab2Percentage),("G61",lab2Benefit),("G16",note1),("G17",note2) };
		}

		[TestMethod]
		public void AnEob_IsReadIntoItsFields_InEveryRegion() {
			foreach(string culture in new[] { "en-CA","fr-CA" }) {
				Thread.CurrentThread.CurrentCulture=new CultureInfo(culture);
				CanadianMessage canadianMessage=CanadianAnswerReader.Read(WholeEob()).Message;
				Assert.AreEqual("04 21 123 770001 [SYNREF 1      ] 965.50",string.Format(CultureInfo.InvariantCulture,"{0} {1} {2} {3} [{4}] {5:0.00}",canadianMessage.FormatVersion,canadianMessage.MessageType,
					canadianMessage.OfficeSequenceNumber,canadianMessage.CarrierID,canadianMessage.TransRefNum,canadianMessage.TotalAmountOfService));
				Assert.IsNull(canadianMessage.AckCode,"An EOB has none.");
				CanadianEob canadianEob=canadianMessage.Eob!;
				Assert.IsTrue(canadianEob.HasValidPaymentLines);
				CollectionAssert.AreEqual(new[] { 1,2,3 },canadianEob.Lines.Select(x => x.LineNumber).ToList());
				CanadianEobLine canadianEobLine=canadianEob.Lines[0];
				Assert.AreEqual((5m,80,512.32m),(canadianEobLine.Deductible,canadianEobLine.Percentage,canadianEobLine.Benefit));
				Assert.AreEqual((80m,100,70m),(canadianEobLine.Lab1!.Deductible,canadianEobLine.Lab1.Percentage,canadianEobLine.Lab1.Benefit));
				Assert.AreEqual((40.2m,50,20.1m),(canadianEobLine.Lab2!.Deductible,canadianEobLine.Lab2.Percentage,canadianEobLine.Lab2.Benefit));
				CollectionAssert.AreEqual(new[] { 1,2 },canadianEobLine.NoteNumbers);
				CanadianEobCarrierProc canadianEobCarrierProc=canadianEob.CarrierProcs.Single();
				Assert.AreEqual(("2","99903",10m,2.5m,70,63m),(string.Join(",",canadianEobCarrierProc.LineNumbers),canadianEobCarrierProc.ProcCode,canadianEobCarrierProc.LabEligibleAmount,
					canadianEobCarrierProc.Deductible,canadianEobCarrierProc.Percentage,canadianEobCarrierProc.Benefit));
				CollectionAssert.AreEqual(new[] { "1 First note,","1  continued","2 Second note" },canadianEob.Notes.Select(x => x.Number+" "+x.Text.TrimEnd()).ToList());
			}
		}

		///<summary>The program's own posting of the same answer writes these amounts.</summary>
		[TestMethod]
		public void WhatIsRead_IsWhatTheProgramPosted() {
			foreach(string type in new[] { "21","23" }) {
				CanadaScenario scenario=CanadaScenario.New();
				Claim claim=scenario.NewClaim(type=="23" ? "PreAuth" : "P");
				Patient patient=scenario.Patient_;
				List<Procedure> listProcedures=Procedures.Refresh(patient.PatNum);
				foreach(Procedure procedure in listProcedures.Where(x => x.ProcNumLab!=0)) {
					BClaimDb.CreateClaimProc(procedure,scenario.Plan1,scenario.Sub1.InsSubNum,claim.ClaimNum,type=="23" ? ClaimProcStatus.Preauth : ClaimProcStatus.NotReceived);
				}
				List<ClaimProc> listClaimProcs=ClaimProcs.Refresh(patient.PatNum);
				string text=WholeEob(type);
				Canadian.EOBImportHelper(new CCDFieldInputter(text),ClaimProcs.GetForSendClaim(listClaimProcs,claim.ClaimNum),listProcedures,listClaimProcs,claim,true,null,EraBehaviors.DownloadAndReceive,patient);
				CanadianEob canadianEob=CanadianAnswerReader.Read(text).Message.Eob!;
				List<ClaimProc> listStored=ClaimProcs.Refresh(patient.PatNum).FindAll(x => x.ClaimNum==claim.ClaimNum);//with the labs
				foreach(CanadianEobLine canadianEobLine in canadianEob.Lines) {
					ClaimProc claimProc=listStored.Single(x => x.ProcNum==scenario.ListProcedures[canadianEobLine.LineNumber-1].ProcNum);
					//The carrier's own procedure for line 2 is added to it.
					List<CanadianEobCarrierProc> listCarrierProcs=canadianEob.CarrierProcs.FindAll(x => x.LineNumbers.SequenceEqual(new[] { canadianEobLine.LineNumber }));
					decimal deductible=canadianEobLine.Deductible!.Value+listCarrierProcs.Sum(x => x.Deductible);
					Assert.AreEqual(canadianEobLine.Percentage,claimProc.Percentage,type);
					if(type=="21") {
						Assert.AreEqual(((double)deductible,(double)(canadianEobLine.Benefit!.Value+listCarrierProcs.Sum(x => x.Benefit))),(claimProc.DedApplied,claimProc.InsPayAmt),type+" line "+canadianEobLine.LineNumber);
					}
					else {
						Assert.AreEqual((double)deductible,claimProc.DedEst,type+" line "+canadianEobLine.LineNumber);
					}
					string remarks=string.Join(",",canadianEobLine.NoteNumbers!.Where(x => x!=0).Select(x => string.Concat(canadianEob.Notes.Where(y => y.Number==x).Select(y => y.Text))));
					Assert.AreEqual(remarks.Trim(),claimProc.Remarks.Trim(),type);
				}
				if(type=="21") {
					List<ClaimProc> listLabs=listStored.FindAll(x => listProcedures.Exists(y => y.ProcNum==x.ProcNum && y.ProcNumLab!=0)).OrderBy(x => x.ProcNum).ToList();
					CollectionAssert.AreEqual(new[] { (80.0,70.0),(40.2,20.1) },listLabs.Select(x => (x.DedApplied,x.InsPayAmt)).ToList());
				}
				StringAssert.Contains(listStored.Single(x => x.ProcNum==0).Remarks,canadianEob.CarrierProcs[0].ProcCode);
			}
		}

		///<summary>Bug 54: a remark was the name of a class of the program.</summary>
		[TestMethod]
		public void TheNotesOfVersion02_AreTheirText() {
			string text=CanadaKit.Answer(Message("02"),"21",("A05",ELECT_ID),("A07","0"),("B01",CanadaKit.ProviderNumber),("B02",CanadaKit.OfficeNumber),("G01","SYNREF 1"),("G03","20260302"),("G04","4500"),("G27","E"),
				("G09","E"),("F06","1"),("G10","0"),("G11","2"),("G28","4500"),("G29","0"),("G30",""),("F07","1"),("G12","4500"),("G13","0"),("G14","80"),("G15","4500"),("G16","1"),("G17","2"),("G26","First note"),
				("G26","Second note")).Substring(8);
			Dictionary<int,string> dictionaryNotes=new CCDFieldInputter(text).GetExplantionNotesDict();
			Assert.AreEqual("First note|Second note",dictionaryNotes[1].Trim()+"|"+dictionaryNotes[2].Trim());
			CanadianEob canadianEob=CanadianAnswerReader.Read(text).Message.Eob!;
			CollectionAssert.AreEqual(new[] { "1 First note","2 Second note" },canadianEob.Notes.Select(x => x.Number+" "+x.Text.Trim()).ToList());
			Assert.IsNull(canadianEob.Lines.Single().Lab1,"Version 02 has no labs.");
		}

		[TestMethod]
		public void AnEmbeddedAnswer_StaysWhole() {
			string embedded=CanadaKit.Eob(Message(),"770002",3000,new[] { 1000 }).Substring(8);
			string text=CanadaKit.Eob(Message(),ELECT_ID,3000,new[] { 2000 },embedded).Substring(8);
			CanadianAnswer canadianAnswer=CanadianAnswerReader.Read(text);
			Assert.AreEqual(embedded,canadianAnswer.Embedded!.Text);
			Assert.AreEqual(("770001",20m,"770002",10m),(canadianAnswer.Message.CarrierID,canadianAnswer.Message.Eob!.Lines[0].Benefit,canadianAnswer.Embedded.Message.CarrierID,
				canadianAnswer.Embedded.Message.Eob!.Lines[0].Benefit));
			Assert.IsNull(CanadianAnswerReader.Read(CanadaKit.ClaimAck(Message(),ELECT_ID).Substring(8)).Embedded);
		}

		[TestMethod]
		public void WhatCannotBeRead_IsRefusedWithoutQuotingIt() {
			string text=WholeEob();
			foreach(string broken in new[] { "","SYNPREFIX   00012304",text.Substring(0,18)+"04"+"99"+text.Substring(22),text.Replace("051232","05x232") }) {
				ApplicationException ex=Assert.ThrowsExactly<ApplicationException>(() => CanadianAnswerReader.Read(broken));
				Assert.AreEqual("The carrier's answer could not be read.",ex.Message);
				Assert.IsNull(ex.InnerException);
			}
			Assert.IsTrue(CanadianAnswerReader.IsMailboxEmpty("SYNPREFIX   NO MORE ITEMS"));
		}
	}
}
