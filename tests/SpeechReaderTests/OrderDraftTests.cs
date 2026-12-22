// Dictated next steps, lab cases and medical history (SCRIBE-6; docs/port-notes/SCRIBE-6.md), without a database or a window: what is sent, the draft read as untrusted text, a
// prescription that opens nothing, when a lab case is due, the referral source whose name was said, and the lines of the list. Made-up practice and phrases only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Speech;
using OpenPmsDentalBusiness.Speech.Charting;

namespace SpeechReaderTests {
	[TestClass]
	public class OrderDraftTests {
		private const string STEPS="NextSteps";
		private const string LAB="LabSlip";
		private const string MEDICAL="MedHistory";
		private const string SAID="Crown prep on fourteen in two weeks with me. Have the front desk call about her insurance. Refer to Dr. Example for the implant.";
		private static readonly CultureInfo _us=new CultureInfo("en-US",false);
		private static readonly DateTime _dateToday=new DateTime(2026,12,22);//a Tuesday

		#region Kit
		private static DictationDraftRequest Request(string kind,ToothNumberingNomenclature numbering=ToothNumberingNomenclature.Universal) {
			PracticeSetup practiceSetup=new PracticeSetup().AddCode(201,TreatmentArea.Tooth).AddCode(112,TreatmentArea.Surf);
			return DictationDraftRequest.ForOrders(kind,numbering,TreatmentDraftLists.Create(practiceSetup.Codes,TreatmentKit.Priorities,TreatmentKit.Prognoses,"",numbering),
				new[] { new Provider { ProvNum=3,Abbr="AEX" },new Provider { ProvNum=4,Abbr=" " } });
		}

		private static JsonObject Step(string kind,string text,string transcript,string quote,string? when=null,long? provNum=null,string? question=null,params string[] arrayCodes) {
			return new JsonObject { ["Kind"]=kind,["Text"]=text,["ProcCodes"]=new JsonArray(arrayCodes.Select(x => (JsonNode)x!).ToArray()),["When"]=when,["ProvNum"]=provNum,["Question"]=question,
				["Quotes"]=new JsonArray(TreatmentKit.Quote(transcript,quote)),["Verified"]=transcript.Contains(quote,StringComparison.OrdinalIgnoreCase) };
		}

		private static JsonObject Flag(string kind,string text,string transcript,string quote,string? question=null) {
			return new JsonObject { ["Kind"]=kind,["Text"]=text,["Question"]=question,["Quotes"]=new JsonArray(TreatmentKit.Quote(transcript,quote)),
				["Verified"]=transcript.Contains(quote,StringComparison.OrdinalIgnoreCase) };
		}

		private static JsonObject Content(string list,params JsonNode?[] arrayItems) {
			return new JsonObject { [list]=new JsonArray(arrayItems),["Questions"]=new JsonArray() };
		}

		private static JsonObject Lab(string transcript,string? dueDate,params string[] arrayTeeth) {
			return new JsonObject { ["Restoration"]="Crown",["Teeth"]=new JsonArray(arrayTeeth.Select(x => (JsonNode)x!).ToArray()),["Material"]="Zirconia",["Shade"]="A2",["DueDate"]=dueDate,
				["Instructions"]="Light contact.",["Quotes"]=new JsonArray(TreatmentKit.Quote(transcript,transcript)),["Verified"]=true,["Questions"]=new JsonArray() };
		}

		private static OrderDraft Read(string kind,string transcript,JsonNode content) {
			return DictationDraftReader.ReadOrders(new SpeechDraft { Kind=kind,Content=JsonSerializer.SerializeToElement(content) },Request(kind),transcript);
		}

		private static string Describe(OrderDraft orderDraft) {
			return string.Join("; ",orderDraft.Items.Select(x => x.Kind+" '"+x.Text+"'"+(x.ListCodeNums.Count==0 ? "" : " "+string.Join(",",x.ListCodeNums))+(x.When=="" ? "" : " "+x.When)
				+(x.ProvNum==0 ? "" : " by "+x.ProvNum)+(x.IsVerified ? "" : " unverified")+(x.Faults==OrderDraftFault.None ? "" : " "+x.Faults)));
		}

		private static DictatedOrders Orders(OrderDraft orderDraft,DictationPlaceKind kind,List<OrderItem> listOpened,params Procedure[] arrayProcedures) {
			DictatedOrders dictatedOrders=new DictatedOrders(1,ToothNumberingNomenclature.Universal,listOpened.Add) { FuncProcCode=x => "Z"+x,FuncProvider=x => "AEX" };
			dictatedOrders.Refresh(new PatientData { PatNum=1,ListProcedures=arrayProcedures.ToList() });
			Assert.IsTrue(dictatedOrders.AddDraft(new DictationListResult(new DictationTarget(kind,1,0),7,"",null,orderDraft,""),_us));
			return dictatedOrders;
		}
		#endregion Kit

		#region What is sent
		[TestMethod]
		public void WhatIsSent_IsThePracticesOwn_AndNoMoreThanTheKindNeeds() {
			string json=JsonSerializer.Serialize(Request(STEPS).Context,ApiJson.Options);
			Assert.AreEqual("Universal",Request(STEPS).Context.ToothNumbering);
			StringAssert.Contains(json,"Z201");
			CollectionAssert.AreEqual(new long[] { 3 },Request(STEPS).Context.Providers!.Select(x => x.ProvNum).ToArray());
			foreach(string kind in new[] { LAB,MEDICAL }) {
				SpeechDraftContext context=Request(kind).Context;
				Assert.IsTrue(context.ProcedureCodes==null && context.Providers==null && context.Priorities==null,kind);
			}
			Assert.ThrowsExactly<ArgumentException>(() => Request("Prescription"));
			//No method takes a patient: nothing of one can be sent.
			foreach(System.Reflection.MethodInfo methodInfo in typeof(DictationDraftRequest).GetMethods().Where(x => x.Name.StartsWith("For",StringComparison.Ordinal))) {
				Assert.IsFalse(methodInfo.GetParameters().Any(x => x.ParameterType==typeof(Patient) || x.ParameterType==typeof(Procedure) || x.Name=="patNum"),methodInfo.Name);
			}
		}
		#endregion What is sent

		#region Reading
		[TestMethod]
		public void NextSteps_AreRead() {
			Assert.AreEqual("Appointment 'Crown prep #14' 201 in two weeks by 3; Task 'Call about insurance'; Referral 'Implant, Dr. Example'",Describe(Read(STEPS,SAID,Content("Steps",
				Step("Appointment","Crown prep #14",SAID,"Crown prep on fourteen in two weeks with me","in two weeks",3,null,"Z201","z201"),
				Step("Task","Call about insurance",SAID,"Have the front desk call about her insurance"),
				Step("Referral","Implant, Dr. Example",SAID,"Refer to Dr. Example for the implant")))));
		}

		[TestMethod]
		public void WhatIsNotValid_IsLeftOutAndNamed() {
			Assert.AreEqual("Unknown 'x' unverified Kind; Appointment 'y' 201 unverified Code, Provider; Task '' unverified Shape; Unknown '' unverified Kind, Shape; Task '[patient] called' TakenOut; Task 'call [Phone]' TakenOut",
				Describe(Read(STEPS,SAID,Content("Steps",Step("Chart","x",SAID,"never said"),Step("Appointment","y",SAID,"never said",null,99,null,"Z201","D9999"),
					new JsonObject { ["Kind"]="Task",["Text"]=new JsonArray(),["Quotes"]="none" },"a text",Step("Task","[patient] called",SAID,"Crown prep"),Step("Task","call [Phone]",SAID,"Crown prep"))))
						.Replace(" unverified TakenOut"," TakenOut",StringComparison.Ordinal));
			OrderDraft orderDraft=Read(STEPS,SAID,Content("Steps",Step("Task",new string('x',5000),SAID,"Crown prep")));
			Assert.AreEqual(DictationDraftReader.MaxItemText,orderDraft.Items[0].Text.Length);
			Assert.AreEqual(OrderDraftFault.TextTooLong,orderDraft.Items[0].Faults);
		}

		///<summary>Refused as a whole, and the message holds none of it.</summary>
		[TestMethod]
		public void AContentThatIsNoDraft_IsRefused() {
			foreach((string kind,JsonNode content) in new (string,JsonNode)[] {
				(STEPS,"Xaviera Recognisable"),(STEPS,new JsonObject()),(STEPS,new JsonObject { ["Steps"]="Xaviera Recognisable" }),(MEDICAL,new JsonObject { ["Steps"]=new JsonArray() }),
				(STEPS,Content("Steps",Enumerable.Range(0,501).Select(x => (JsonNode)Step("Task","Xaviera Recognisable",SAID,"x")).ToArray())),
				(STEPS,Content("Steps",Enumerable.Range(0,20).Select(x => (JsonNode)Step("Task",new string('x',4000),SAID,"x")).ToArray())),(LAB,"Xaviera Recognisable") })
			{
				InvalidDataException ex=Assert.ThrowsExactly<InvalidDataException>(() => Read(kind,SAID,content));
				Assert.IsFalse(ex.ToString().Contains("Xaviera"),kind);
			}
			Assert.ThrowsExactly<InvalidDataException>(() => DictationDraftReader.ReadOrders(new SpeechDraft { Kind=LAB,Content=JsonSerializer.SerializeToElement(Content("Steps")) },Request(STEPS),SAID));
			Assert.AreEqual("OrderDraftItem OrderDraft",new OrderDraftItem()+" "+new OrderDraft(Array.Empty<OrderDraftItem>(),Array.Empty<string>()),"Nothing said is written out by accident.");
		}

		[TestMethod]
		public void MedicalHistory_IsFlags_AndNeverMore() {
			const string said="She is allergic to penicillin. Takes lisinopril ten milligrams. Has a pacemaker, I think.";
			Assert.AreEqual("Allergy 'Penicillin'; Medication 'Lisinopril 10 mg'; Problem 'Pacemaker'; Unknown 'z' unverified Kind",Describe(Read(MEDICAL,said,Content("Flags",
				Flag("Allergy","Penicillin",said,"allergic to penicillin"),Flag("Medication","Lisinopril 10 mg",said,"Takes lisinopril ten milligrams"),
				Flag("Condition","Pacemaker",said,"Has a pacemaker","Was that certain?"),Flag("Vitals","z",said,"never said")))));
		}

		///<summary>"No voice prescriptions": listed as said, whatever the draft made of it, and also when it left it out.</summary>
		[TestMethod]
		public void APrescription_IsListedAsSaid_AndOpensNothing() {
			const string said="Crown prep in two weeks. Prescribe amoxicillin five hundred milligrams. Rx for ibuprofen too. Call her tomorrow.";
			OrderDraft orderDraft=Read(STEPS,said,Content("Steps",Step("Appointment","Crown prep",said,"Crown prep in two weeks","in two weeks"),
				Step("Task","Send amoxicillin",said,"Prescribe amoxicillin five hundred milligrams"),Step("Task","Call the patient",said,"Call her tomorrow")));
			Assert.AreEqual("Appointment 'Crown prep' in two weeks; Prescription 'Send amoxicillin'; Task 'Call the patient'; Prescription 'Rx for ibuprofen too'",Describe(orderDraft));
			List<OrderItem> listOpened=new List<OrderItem>();
			DictatedOrders dictatedOrders=Orders(orderDraft,DictationPlaceKind.NextSteps,listOpened);
			foreach(IChartLine chartLine in dictatedOrders.ListLines.Where(x => x.KindText=="Prescription")) {
				Assert.AreEqual(0,chartLine.ListChoices.Count,"No Open");
				Assert.AreEqual(ChartLineRole.Words,chartLine.Role);
				Assert.AreEqual("Prescriptions are not dictated: use New Rx",chartLine.ListMarks.Single());
				Assert.AreNotEqual("",chartLine.WordsText);
			}
			foreach(string text in new[] { "Take impressions","The Rxample lab","Recall in six months" }) {
				Assert.IsFalse(DictationDraftReader.IsPrescription(text),text);
			}
		}
		#endregion Reading

		#region Lab cases
		[TestMethod]
		public void ALabCase_ItsInstructions_AndItsDate() {
			const string said="Zirconia crown on fourteen, shade A2, light contact, due in ten days";
			OrderDraft orderDraft=Read(LAB,said,Lab(said,"in ten days","14"));
			Assert.AreEqual("Restoration: Crown\r\nTeeth: 14\r\nMaterial: Zirconia\r\nShade: A2\r\nLight contact.",orderDraft.Items.Single().Text);
			int id=0;
			OrderItem orderItem=DictatedOrders.Create(new DictationListResult(new DictationTarget(DictationPlaceKind.LabCase,1,0),7,LAB,null,orderDraft,said),_us,ref id).Single();
			Assert.AreEqual(DateTime.Today.AddDays(10),orderItem.DateDue);
			Assert.AreEqual(orderDraft.Items.Single().Text,orderItem.GetNote(),"The date is in its own field.");
			//One that cannot be counted is said in the instructions, and marked.
			orderDraft=Read(LAB,said,Lab(said,"before her next visit","14","99"));
			orderItem=DictatedOrders.Create(new DictationListResult(new DictationTarget(DictationPlaceKind.LabCase,1,0),7,LAB,null,orderDraft,said),_us,ref id).Single();
			Assert.IsNull(orderItem.DateDue);
			StringAssert.EndsWith(orderItem.GetNote(),"\r\nDue: before her next visit");
			StringAssert.Contains(orderItem.GetNote(),"Teeth: 14, 99");
			CollectionAssert.AreEqual(new[] { "The draft's tooth is not a tooth: check the instructions","No date can be made of when it is due: enter it" },DictatedOrders.GetMarkTexts(orderItem));
			Assert.AreEqual(0,Read(LAB,said,new JsonObject { ["Questions"]=new JsonArray() }).Items.Count,"Nothing said of a lab case is no lab case.");
		}

		[TestMethod]
		[DataRow("in ten days","2027-01-01")]
		[DataRow("10 days","2027-01-01")]
		[DataRow("two weeks from today","2027-01-05")]
		[DataRow("due back in a week","2026-12-29")]
		[DataRow("in a month","2027-01-22")]
		[DataRow("tomorrow","2026-12-23")]
		[DataRow("the day after tomorrow","2026-12-24")]
		[DataRow("by Friday","2026-12-25")]
		[DataRow("this Monday","2026-12-28")]
		[DataRow("January 5","2027-01-05")]
		[DataRow("January 5th","2027-01-05")]
		[DataRow("the fifth of January","2027-01-05")]
		[DataRow("December twenty third","2026-12-23")]
		[DataRow("January 5, 2027","2027-01-05")]
		[DataRow("2027-01-05","2027-01-05")]
		[DataRow("1/5/2027","2027-01-05")]
		//What can mean two days, no day, the past or a day too far
		[DataRow("next Friday","")]
		[DataRow("Tuesday","")]
		[DataRow("next week","")]
		[DataRow("in ten business days","")]
		[DataRow("in a few days","")]
		[DataRow("before the next visit","")]
		[DataRow("1/5","")]
		[DataRow("today","")]
		[DataRow("2026-12-22","")]
		[DataRow("2026-01-05","")]
		[DataRow("2028-12-31","")]
		[DataRow("in 5000 days","")]
		[DataRow("February 30","")]
		[DataRow("two crowns","")]
		[DataRow("","")]
		public void WhenItIsDue(string said,string expected) {
			Assert.AreEqual(expected,SpokenDueDate.Read(said,_dateToday,_us)?.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture)??"");
		}

		///<summary>Opened days later, it still counts from the day it was said.</summary>
		[TestMethod]
		public void WhenItIsDue_CountsFromTheDayItWasSaid() {
			const string said="Crown, due in ten days";
			int id=0;
			DictationListResult Result(int daysAgo) {
				return new DictationListResult(new DictationTarget(DictationPlaceKind.LabCase,1,0),7,LAB,null,Read(LAB,said,Lab(said,"in ten days","14")),said,
					dateDictated:DateTime.Today.AddDays(-daysAgo));
			}
			Assert.AreEqual(DateTime.Today.AddDays(6),DictatedOrders.Create(Result(4),_us,ref id).Single().DateDue);
			OrderItem orderItem=DictatedOrders.Create(Result(12),_us,ref id).Single();
			Assert.IsNull(orderItem.DateDue,"A day that is past is no due date.");
			StringAssert.EndsWith(orderItem.GetNote(),"Due: "+DateTime.Today.AddDays(-2).ToShortDateString(),"Not \"in ten days\", which would count from today for who reads it.");
			StringAssert.StartsWith(DictatedOrders.GetMarkTexts(orderItem)[0],"The day it was due has passed");
		}
		#endregion Lab cases

		#region Referrals
		[TestMethod]
		public void AReferralSource_IsOfferedWhenItsNameWasSaid() {
			Referral[] arrayReferrals={ new Referral { ReferralNum=1,LName="Example",FName="Alex",BusinessName="" },new Referral { ReferralNum=2,LName="Specimen",FName="Robin",BusinessName="" },
				new Referral { ReferralNum=3,LName="Specimen",FName="Sam",BusinessName="" },new Referral { ReferralNum=4,LName="",FName="",BusinessName="Sample Oral Surgery" },
				new Referral { ReferralNum=5,LName="Fictional",FName="Pat",BusinessName="",PatNum=9 },new Referral { ReferralNum=6,LName="Hidden",FName="Jo",BusinessName="",IsHidden=true },
				new Referral { ReferralNum=7,LName="To",FName="Al",BusinessName="" } };
			foreach((string said,long referralNum) in new[] { ("Refer to Dr. Example for the implant",1L),("refer to doctor specimen",0L),("to Robin Specimen",2L),("send to Sample Oral Surgery",4L),
				("to Fictional",0L),("to Hidden",0L),("to an endodontist",0L),("for example",0L),("to Example",0L),("counterexample",0L),("to Example or Sample Oral Surgery",0L) })
			{
				Assert.AreEqual(referralNum,SpokenReferral.Find(said,arrayReferrals),said);
			}
		}
		#endregion Referrals

		#region The list
		[TestMethod]
		public void Lines_AreDoneOneByOne_AndTheJobWithTheLast() {
			OrderDraft orderDraft=Read(STEPS,SAID,new JsonObject { ["Steps"]=new JsonArray(Step("Appointment","Crown prep",SAID,"Crown prep on fourteen","in two weeks",0,null,"Z201"),
				Step("Task","Call",SAID,"Have the front desk call")),["Questions"]=new JsonArray("Which visit first?") });
			List<OrderItem> listOpened=new List<OrderItem>();
			DictatedOrders dictatedOrders=Orders(orderDraft,DictationPlaceKind.NextSteps,listOpened,
				new Procedure { ProcNum=11,CodeNum=201,ToothNum="14",ProcStatus=ProcStat.TP },new Procedure { ProcNum=12,CodeNum=201,ToothNum="15",ProcStatus=ProcStat.TP,PlannedAptNum=5 },
				new Procedure { ProcNum=13,CodeNum=201,ToothNum="16",ProcStatus=ProcStat.C },new Procedure { ProcNum=14,CodeNum=112,ToothNum="3",ProcStatus=ProcStat.TP });
			Assert.IsFalse(dictatedOrders.AddDraft(new DictationListResult(new DictationTarget(DictationPlaceKind.NextSteps,1,0),7,"",null,orderDraft,""),_us),"Once");
			Assert.AreEqual("Appointment Task Question",string.Join(" ",dictatedOrders.ListLines.Select(x => x.KindText)));
			Assert.IsTrue(dictatedOrders.ListLines.All(x => !x.CanTick && !x.IsEntry));
			Assert.AreEqual(0,dictatedOrders.Save(3,DateTime.Today).CountSaved,"Add to Chart saves none of them.");
			dictatedOrders.ListLines[0].ListChoices.Single(x => x.IsMain).Action();
			Assert.AreEqual("Crown prep\r\nWhen: in two weeks",listOpened.Single().GetNote());
			CollectionAssert.AreEqual(new long[] { 11 },dictatedOrders.GetProceduresFor(listOpened[0]).Select(x => x.ProcNum).ToArray(),"Planned, and in no appointment yet");
			Assert.AreEqual(3,dictatedOrders.ListLines.Count,"Opened is not done.");
			dictatedOrders.SetDone(listOpened[0]);
			Assert.AreEqual(0,dictatedOrders.TakeJobsDone().Count);
			dictatedOrders.ListLines[0].Remove();
			Assert.IsFalse(dictatedOrders.HasPending);
			Assert.AreEqual(0,dictatedOrders.ListLines.Count,"Its question is answered by nobody any more.");
			CollectionAssert.AreEqual(new long[] { 7 },dictatedOrders.TakeJobsDone());
			Assert.AreEqual(0,dictatedOrders.TakeJobsDone().Count,"Given once");
		}

		[TestMethod]
		public void AnotherPatientsChart_ChangesNothing() {
			DictatedOrders dictatedOrders=Orders(Read(STEPS,SAID,Content("Steps",Step("Appointment","Crown",SAID,"Crown prep",null,0,null,"Z201"))),DictationPlaceKind.NextSteps,new List<OrderItem>());
			StringAssert.Contains(dictatedOrders.ListLines[0].ListMarks.Single(),"Nothing planned");
			dictatedOrders.Refresh(new PatientData { PatNum=2,ListProcedures=new List<Procedure> { new Procedure { CodeNum=201,ToothNum="14",ProcStatus=ProcStat.TP } } });
			StringAssert.Contains(dictatedOrders.ListLines[0].ListMarks.Single(),"Nothing planned");
		}
		#endregion The list
	}
}
