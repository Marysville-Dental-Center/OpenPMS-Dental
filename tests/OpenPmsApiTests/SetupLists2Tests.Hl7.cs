// HL7 messages that the OpenPMS API exchanges (docs/specs/api-hl7.md, sections 5.1 and 6): a definition's connection and allowed addresses, the charges that staff send, and a failed message once more, against the
// fake API. With an API that lists no feature for them, as version 1.0.0, nothing of it is asked or sent. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Hl7;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.SetupLists;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	public partial class SetupLists2Tests {
		#region A definition's connection
		private long AddEnabledDefinition() {
			B.HL7Def hL7Def=MakeHL7Def(false);
			hL7Def.IsEnabled=true;
			hL7Def.ModeTx=ModeTxHL7.TcpIp;
			HL7Defs.InsertDeep(hL7Def);
			Fake.ChangeElsewhere("hl7defs",hL7Def.HL7DefNum,"AllowedAddresses",new JsonArray("192.0.2.5"));
			Fake.ChangeElsewhere("hl7defs",hL7Def.HL7DefNum,"Exchange",MakeExchange(true,null,null));
			_server.ClearRequests();
			return hL7Def.HL7DefNum;
		}

		private static JsonObject MakeExchange(bool isRunning,string? problem,string? problemText) {
			return new JsonObject { ["IsRunning"]=isRunning,["DateTLastContact"]="2027-01-01T09:30:00-08:00",["Problem"]=problem,["ProblemText"]=problemText };
		}

		///<summary>The definition as the window has it: with the keys that the API gave its rows.</summary>
		private B.HL7Def LoadDefinition(long hL7DefNum) {
			B.HL7Def hL7Def=MakeHL7Def(false);
			hL7Def.HL7DefNum=hL7DefNum;
			hL7Def.IsEnabled=true;
			hL7Def.ModeTx=ModeTxHL7.TcpIp;
			JsonNode jsonNodeMessage=Fake.Get("hl7defs",hL7DefNum)!["Messages"]![0]!;
			hL7Def.hl7DefMessages[0].HL7DefMessageNum=(long)jsonNodeMessage["HL7DefMessageNum"]!;
			hL7Def.hl7DefMessages[0].ListHL7DefSegments[0].HL7DefSegmentNum=(long)jsonNodeMessage["Segments"]![0]!["HL7DefSegmentNum"]!;
			hL7Def.hl7DefMessages[0].ListHL7DefSegments[0].hl7DefFields[0].HL7DefFieldNum=(long)jsonNodeMessage["Segments"]![0]!["Fields"]![0]!["HL7DefFieldNum"]!;
			return hL7Def;
		}

		[TestMethod]
		public void HL7Def_ItsConnectionIsRead_AndTheAllowedAddressesGoWithTheSave() {
			long hL7DefNum=AddEnabledDefinition();
			Hl7Calls.FuncIsExchangedOverride=x => x==Hl7Exchange.Definition;
			HL7DefEdit hL7DefEdit=new HL7DefEdit(LoadDefinition(hL7DefNum));
			hL7DefEdit.ReadExchange();
			CollectionAssert.AreEqual(new[] { "192.0.2.5" },hL7DefEdit.ListAllowedAddresses);
			Assert.IsTrue(hL7DefEdit.Exchange!.IsRunning);
			hL7DefEdit.Save(null);
			Assert.IsFalse(_server.GetRequests().Any(x => x.Method!="GET"),"Nothing was changed.");
			hL7DefEdit.ListAllowedAddresses=new List<string> { "192.0.2.5","192.0.2.6" };
			hL7DefEdit.Save(null);
			Assert.AreEqual("[\"192.0.2.5\",\"192.0.2.6\"]",GetBodySent()["AllowedAddresses"]!.ToJsonString());
			//The save's answer says what the API found when it tried the connection.
			B.HL7Def hL7Def=LoadDefinition(hL7DefNum);
			hL7DefEdit=new HL7DefEdit(hL7Def);
			hL7DefEdit.ReadExchange();
			Fake.ChangeElsewhere("hl7defs",hL7DefNum,"Exchange",MakeExchange(false,"port_taken","The port 5845 is in use."));
			hL7Def.Note="Changed";
			hL7DefEdit.Save(null);
			Assert.AreEqual("The port 5845 is in use.",Hl7Calls.GetTextOfProblem(hL7DefEdit.Exchange));
		}

		///<summary>The addresses are for TCP: with folders none go along, also not those from before.</summary>
		[TestMethod]
		public void HL7Def_FromTcpToFolders_GetsNoAddresses() {
			long hL7DefNum=AddEnabledDefinition();
			Hl7Calls.FuncIsExchangedOverride=x => x==Hl7Exchange.Definition;
			B.HL7Def hL7Def=LoadDefinition(hL7DefNum);
			HL7DefEdit hL7DefEdit=new HL7DefEdit(hL7Def);
			hL7DefEdit.ReadExchange();
			hL7Def.ModeTx=ModeTxHL7.File;
			hL7Def.IncomingFolder=@"\\server\share\in";
			hL7Def.OutgoingFolder=@"\\server\share\out";
			hL7DefEdit.Save(null);
			Assert.AreEqual("File",(string?)GetBodySent()["ModeTx"]);
			Assert.IsFalse(GetBodySent().ContainsKey("AllowedAddresses"),GetBodySent().ToJsonString());
		}

		///<summary>Version 1.0.0 of the API knows none of it: it is asked nothing more, and gets no field that it would refuse.</summary>
		[TestMethod]
		public void HL7Def_AnApiThatExchangesNothing_IsNotAsked_AndGetsNoAddresses() {
			long hL7DefNum=AddEnabledDefinition();
			HL7Defs.FillCacheFromTable(B.Crud.HL7DefCrud.ListToTable(new List<B.HL7Def>(),"HL7Def"));
			Assert.IsFalse(Hl7Calls.IsExchanged(Hl7Exchange.Definition) || Hl7Calls.IsExchanged(Hl7Exchange.MedLab) || Hl7Calls.IsExchanged(Hl7Exchange.EcwOlder) || Hl7Calls.IsExchangedHere());
			B.HL7Def hL7Def=LoadDefinition(hL7DefNum);
			HL7DefEdit hL7DefEdit=new HL7DefEdit(hL7Def);
			hL7DefEdit.ReadExchange();
			Assert.AreEqual(0,TakeRequests().Count);
			Assert.IsNull(hL7DefEdit.ListAllowedAddresses);
			hL7DefEdit.ListAllowedAddresses=new List<string> { "192.0.2.7" };//the box is not there; were it
			hL7Def.Note="Changed";
			hL7DefEdit.Save(null);
			Assert.IsFalse(GetBodySent().ContainsKey("AllowedAddresses"));
			foreach(HL7MessageStatus hL7MessageStatus in Enum.GetValues<HL7MessageStatus>()) {
				Assert.IsFalse(Hl7Calls.IsRetryOffered(hL7MessageStatus),hL7MessageStatus.ToString());
			}
		}

		[TestMethod]
		public void HL7Def_TextsForStaff_AddressesAndShares() {
			DateTime ToLocal(DateTimeOffset dateTimeOffset) => dateTimeOffset.DateTime;
			DateTime dateTimeContact=new DateTime(2027,1,1,9,30,0);
			string contact=" Last contact: "+dateTimeContact.ToShortDateString()+" "+dateTimeContact.ToShortTimeString()+".";
			HL7DefWholeExchange exchange=new HL7DefWholeExchange { IsRunning=true,DateTLastContact=new DateTimeOffset(dateTimeContact,TimeSpan.FromHours(-8)) };
			Assert.AreEqual("",Hl7Calls.GetTextOfExchange(null,ToLocal));
			Assert.AreEqual("Running."+contact,Hl7Calls.GetTextOfExchange(exchange,ToLocal));
			exchange=new HL7DefWholeExchange { IsRunning=false,Problem="folder_not_reached",ProblemText="The folder cannot be reached." };
			Assert.AreEqual("Not running. The folder cannot be reached.",Hl7Calls.GetTextOfExchange(exchange,ToLocal));
			exchange.ProblemText=null;
			Assert.AreEqual("folder_not_reached",Hl7Calls.GetTextOfProblem(exchange),"A problem without words still says something.");
			string Read(string text) {
				string problem=Hl7Calls.ReadAddresses(text,out List<string> listAddresses);
				return problem!="" ? problem : string.Join("|",listAddresses);
			}
			Assert.AreEqual("",Read("  "));
			Assert.AreEqual("192.0.2.5|192.0.2.6|2001:db8::1",Read("192.0.2.5, 192.0.2.6;2001:DB8::1\r\n192.0.2.5"));
			foreach(string wrong in new[] { "5","192.0.2","192.0.2.999","server1","192.0.2.0/24","010.0.0.1" }) {
				Assert.AreEqual("This is not an IP address: "+wrong,Read("192.0.2.5 "+wrong));
			}
			foreach(string wrong in new[] { "0.0.0.0","0.0.0.5","255.255.255.255","224.0.0.1","239.1.2.3","::","ff02::1","::ffff:0.0.0.0" }) {
				Assert.AreEqual("This is not the address of one computer: "+wrong,Read("192.0.2.5 "+wrong));
			}
			Assert.AreEqual("127.0.0.1",Read("127.0.0.1"),"The other program may run on the server.");
			Assert.AreEqual("At most 20 addresses may connect.",Read(string.Join(",",Enumerable.Range(1,21).Select(x => "192.0.2."+x))));
			foreach((string folder,string problem) in new[] { (@"\\server\share",""),(@"\\server\share\in ",""),(@"\\192.0.2.5\HL7$\in",""),(@"C:\Messages","must be on a share"),(@"\\server","must be on a share"),
				(@"\\server\","must be on a share"),(@"\\.\C:\In","must be on a share"),(@"\\?\C:\In","must be on a share"),(@"\In","must be on a share"),("","must be on a share"),
				(@"\\localhost\share\in","its own server"),(@"\\LocalHost\c$\in","its own server"),(@"\\127.0.0.1\share","its own server"),(@"\\127.1.2.3\share","its own server"),
				(@"\\server\c$\in","whole disk"),(@"\\server\ADMIN$","whole disk") })
			{
				string said=Hl7Calls.GetProblemOfFolder(folder);
				Assert.IsTrue(problem=="" ? said=="" : said.Contains(problem,StringComparison.Ordinal),folder+": "+said);
			}
		}
		#endregion A definition's connection

		#region Charges
		private static JsonObject ChargeSent() {
			return new JsonObject { ["HL7MsgNum"]=71,["ProcNums"]=new JsonArray(31,32) };
		}

		private string SendCharges(Func<Hl7ChargeSent> funcSend) {
			_server.ClearRequests();
			Assert.IsTrue(funcSend().IsSent);
			RecordedRequest recordedRequest=_server.GetRequests().Single();
			Assert.AreEqual("POST /api/v1/hl7msgs/Charges",recordedRequest.Method+" "+recordedRequest.PathAndQuery);
			Assert.AreNotEqual("",recordedRequest.GetHeader("Idempotency-Key"));
			return recordedRequest.Body;
		}

		[TestMethod]
		public void Hl7Charges_EachWindowsOwn() {
			Hl7Calls.FuncIsExchangedOverride=x => x==Hl7Exchange.Definition;
			Fake.FuncAnswerOther=(method,path) => (200,ChargeSent());
			Assert.AreEqual("{\"Source\":\"AppointmentFinish\",\"PatNum\":5,\"AptNum\":7,\"PdfBase64\":\"UERG\"}",
				SendCharges(() => Hl7Calls.SendCharges(Hl7ChargeSource.AppointmentFinish,5,7,pdfBase64:"UERG")));
			Assert.AreEqual("{\"Source\":\"AppointmentNotes\",\"PatNum\":5,\"AptNum\":7,\"PdfBase64\":\"UERG\"}",
				SendCharges(() => Hl7Calls.SendCharges(Hl7ChargeSource.AppointmentNotes,5,7,pdfBase64:"UERG")));
			Assert.AreEqual("{\"Source\":\"TreatmentPlan\",\"PatNum\":5,\"AptNum\":8,\"PdfBase64\":\"UERG\"}",
				SendCharges(() => Hl7Calls.SendCharges(Hl7ChargeSource.TreatmentPlan,5,8,pdfBase64:"UERG")));
			Assert.AreEqual("{\"Source\":\"Chart\",\"PatNum\":5,\"ProcNums\":[31,32]}",
				SendCharges(() => Hl7Calls.SendCharges(Hl7ChargeSource.Chart,5,0,new List<long> { 31,32 })));
		}

		#region A try without an answer
		///<summary>The messages that the API has made, each by what was asked with it.</summary>
		private readonly List<string> _listMade=new List<string>();

		private void ServeCharges() {
			Hl7Calls.FuncIsExchangedOverride=x => x==Hl7Exchange.Definition;
			Fake.IsKeyOfOneContent=true;
			Fake.FuncAnswerOther=(method,path) => {
				_listMade.Add(_server.GetRequests().Last().Body);
				return (200,ChargeSent());
			};
		}

		///<summary>As the API refuses a charge: one title for all, and why in the detail. procNum: the procedure that the detail names, 0 for none.</summary>
		private static JsonObject RefuseCharge(string code,string detail,long procNum=0) {
			JsonObject jsonObject=FakeSetupWholesApi.MakeProblem(409,code,"The message cannot be sent");
			jsonObject["detail"]=detail;
			if(procNum!=0) {
				jsonObject["references"]=new JsonArray(new JsonObject { ["kind"]="Procedure",["num"]=procNum,["text"]="Procedure "+procNum,["name"]="D1110, 1/4/2027" });
			}
			return jsonObject;
		}

		private ApiException SendWithoutAnswer(Func<Hl7ChargeSent> funcSend) {
			Fake.CountAnswersToLose=100;//also of the transport's own second try
			ApiException apiException=Assert.Throws<ApiException>(() => funcSend());
			Fake.CountAnswersToLose=0;
			Assert.AreEqual("maybe",Hl7Calls.GetTextNotSent(apiException,"not","maybe"));
			return apiException;
		}

		private static Hl7ChargeSent SendNotes(string content,string pdfBase64,long aptNum=7,Hl7ChargeSource hl7ChargeSource=Hl7ChargeSource.AppointmentNotes) {
			return Hl7Calls.SendCharges(hl7ChargeSource,5,aptNum,pdfBase64:pdfBase64,contentOfPdf:content);
		}

		///<summary>The same PDF made once more has other bytes. A try whose answer was lost goes again as it was, so the other program gets one message.</summary>
		[TestMethod]
		public void Hl7Charges_AnswerLost_TheSameGoesOnce() {
			ServeCharges();
			SendWithoutAnswer(() => SendNotes("The notes","Rmlyc3Q="));
			Hl7ChargeSent hl7ChargeSent=SendNotes("The notes","U2Vjb25k");
			Assert.AreEqual((true,false),(hl7ChargeSent.IsSent,hl7ChargeSent.IsEarlierSent));
			StringAssert.Contains(_listMade.Single(),"Rmlyc3Q=");
			SendNotes("The notes","U2Vjb25k");
			Assert.AreEqual(2,_listMade.Count,"Answered: the next press is another message.");
		}

		///<summary>The toolbar has one button for all patients: what was sent for the second one made the program forget the first one's try, and the first one's charges went twice.</summary>
		[TestMethod]
		public void Hl7Charges_TheChart_AnotherPatientInBetween_TheSameGoesOnce() {
			ServeCharges();
			SendWithoutAnswer(() => Hl7Calls.SendCharges(Hl7ChargeSource.Chart,5,0,new List<long> { 31,32 }));
			Assert.IsTrue(Hl7Calls.SendCharges(Hl7ChargeSource.Chart,6,0,new List<long> { 41 }).IsSent);
			Assert.IsTrue(Hl7Calls.SendCharges(Hl7ChargeSource.Chart,5,0,new List<long> { 31,32 }).IsSent);
			Assert.AreEqual(2,_listMade.Count,string.Join("\n",_listMade));
			Assert.AreEqual(1,_listMade.Count(x => x.Contains("\"PatNum\":5",StringComparison.Ordinal)));
		}

		///<summary>Other procedures than in a try without an answer are a message of their own; whether one of them was in it is for the API to say.</summary>
		[TestMethod]
		public void Hl7Charges_TheChart_OtherProcedures_AreTheirOwn() {
			ServeCharges();
			SendWithoutAnswer(() => Hl7Calls.SendCharges(Hl7ChargeSource.Chart,5,0,new List<long> { 31,32 }));
			Assert.IsTrue(Hl7Calls.SendCharges(Hl7ChargeSource.Chart,5,0,new List<long> { 35 }).IsSent);
			Assert.IsTrue(Hl7Calls.SendCharges(Hl7ChargeSource.Chart,5,0,new List<long> { 32,31 }).IsSent);
			Assert.AreEqual(2,_listMade.Count,string.Join("\n",_listMade));
		}

		///<summary>The notes were changed after a try without an answer: the old ones went, and staff read that the notes were sent.</summary>
		[TestMethod]
		public void Hl7Charges_TheNotesWereChangedSince_TheNewOnesGo() {
			ServeCharges();
			SendWithoutAnswer(() => SendNotes("Old","T2xk"));
			Hl7ChargeSent hl7ChargeSent=SendNotes("New","TmV3");
			Assert.AreEqual((true,true),(hl7ChargeSent.IsSent,hl7ChargeSent.IsEarlierSent),"The earlier one had arrived, and is named.");
			Assert.AreEqual(2,_listMade.Count);
			StringAssert.Contains(_listMade[1],"TmV3");
			Assert.AreEqual((true,false),(SendNotes("New","TmV3").IsSent,SendNotes("New","TmV3").IsEarlierSent),"All of it is settled.");
		}

		///<summary>When the earlier try never arrived, the notes of now are the one message.</summary>
		[TestMethod]
		public void Hl7Charges_TheEarlierNotesNeverArrived_OnlyTheNewOnesGo() {
			ServeCharges();
			SendWithoutAnswer(() => SendNotes("Old","T2xk"));
			_listMade.Clear();
			Fake.ForgetKeys();
			Hl7ChargeSent hl7ChargeSent=SendNotes("New","TmV3");
			Assert.AreEqual((true,false),(hl7ChargeSent.IsSent,hl7ChargeSent.IsEarlierSent));
			StringAssert.Contains(_listMade.Single(),"TmV3");
		}

		///<summary>No answer to the new ones either: both hang on one key, and the next press finds out which arrived.</summary>
		[TestMethod]
		public void Hl7Charges_TwoTriesWithoutAnAnswer_AreBothSettled() {
			ServeCharges();
			SendWithoutAnswer(() => SendNotes("Old","T2xk"));
			SendWithoutAnswer(() => SendNotes("New","TmV3"));
			Hl7ChargeSent hl7ChargeSent=SendNotes("New","TmV3");
			Assert.AreEqual((true,true),(hl7ChargeSent.IsSent,hl7ChargeSent.IsEarlierSent));
			Assert.AreEqual(2,_listMade.Count,string.Join("\n",_listMade));
		}

		///<summary>An appointment's charges go once: with other notes than in the earlier try they are not sent a second time.</summary>
		[TestMethod]
		public void Hl7Charges_FinishAndSend_WithOtherNotesThanBefore_IsNotSentTwice() {
			ServeCharges();
			SendWithoutAnswer(() => SendNotes("Old","T2xk",hl7ChargeSource:Hl7ChargeSource.AppointmentFinish));
			Hl7ChargeSent hl7ChargeSent=SendNotes("New","TmV3",hl7ChargeSource:Hl7ChargeSource.AppointmentFinish);
			Assert.AreEqual((false,true),(hl7ChargeSent.IsSent,hl7ChargeSent.IsEarlierSent));
			Assert.AreEqual(1,_listMade.Count);
			Assert.IsTrue(SendNotes("Other","T3RoZXI=",aptNum:8).IsSent,"Another appointment is its own.");
		}

		///<summary>The earlier try had arrived and was refused: the one that goes after it says which procedures had gone before, as any other.</summary>
		[TestMethod]
		public void Hl7Charges_AfterAnEarlierTryThatWasRefused_WhatHadGoneBeforeIsNamed() {
			Hl7Calls.FuncIsExchangedOverride=x => x==Hl7Exchange.Definition;
			Fake.IsKeyOfOneContent=true;
			Fake.FuncAnswerOther=(method,path) => (409,RefuseCharge("duplicate_procedures","Made-up words."));
			SendWithoutAnswer(() => SendNotes("Old","T2xk",hl7ChargeSource:Hl7ChargeSource.AppointmentFinish));
			JsonObject jsonObjectSent=ChargeSent();
			jsonObjectSent["ProcNumsSentBefore"]=new JsonArray(33);
			Fake.FuncAnswerOther=(method,path) => (200,(JsonObject)jsonObjectSent.DeepClone());
			Hl7ChargeSent hl7ChargeSent=SendNotes("New","TmV3",hl7ChargeSource:Hl7ChargeSource.AppointmentFinish);
			Assert.AreEqual((true,false),(hl7ChargeSent.IsSent,hl7ChargeSent.IsEarlierSent));
			Assert.AreEqual(33L,hl7ChargeSent.ListProcNumsSentBefore.Single());
		}

		///<summary>A treatment plan that was signed after a try without an answer: the old PDF, without the signature, went, and nobody read it. Another plan is its own.</summary>
		[TestMethod]
		public void Hl7Charges_ATreatmentPlanSignedSince_GoesAsItIsNow() {
			Hl7ChargeSent SendPlan(long treatPlanNum,string content,string pdfBase64) {
				return Hl7Calls.SendCharges(Hl7ChargeSource.TreatmentPlan,5,8,pdfBase64:pdfBase64,contentOfPdf:content,treatPlanNum:treatPlanNum);
			}
			ServeCharges();
			SendWithoutAnswer(() => SendPlan(9,"Not signed","T2xk"));
			Assert.IsFalse(SendPlan(10,"Another plan","T3RoZXI=").IsEarlierSent);
			Hl7ChargeSent hl7ChargeSent=SendPlan(9,"Signed","TmV3");
			Assert.AreEqual((true,true),(hl7ChargeSent.IsSent,hl7ChargeSent.IsEarlierSent));
			Assert.AreEqual(3,_listMade.Count,string.Join("\n",_listMade));
			StringAssert.Contains(_listMade[2],"TmV3");
		}

		///<summary>The API forgets a key a day after its first use. Another try without an answer renewed the program's time for it, so the same could go twice. After 23 hours from the first try staff are asked.</summary>
		[TestMethod]
		public void Hl7Charges_ATryFromYesterday_IsAskedAbout_AndAnotherTryMakesItNoYounger() {
			ServeCharges();
			ManualTimeProvider manualTimeProvider=new ManualTimeProvider();
			//The sign-in's sessions hand it on from one to the next; here it alone goes by the clock.
			typeof(ApiSession).GetProperty(nameof(ApiSession.KeptSaves))!.SetValue(SetupListCalls.GetSession(),new ApiKeptSaves(manualTimeProvider));
			SendWithoutAnswer(() => SendNotes("The notes","T2xk"));
			manualTimeProvider.Advance(TimeSpan.FromHours(20));
			SendWithoutAnswer(() => SendNotes("The notes","T2xk"));
			manualTimeProvider.Advance(TimeSpan.FromHours(4));
			Fake.ForgetKeys();
			List<string> listQuestions=new List<string>();
			Hl7ChargeSent Send(bool isYes) {
				return Hl7Calls.SendCharges(Hl7ChargeSource.AppointmentNotes,5,7,pdfBase64:"T2xk",contentOfPdf:"The notes",funcAskTooOld:x => {
					listQuestions.Add(x);
					return isYes;
				});
			}
			Assert.ThrowsExactly<ApiConfirmDeclinedException>(() => Send(false));
			Assert.AreEqual(1,_listMade.Count,"Nothing goes without a yes.");
			StringAssert.Contains(listQuestions.Single(),"got no answer, and it is too long ago to find out whether it was sent");
			Assert.IsTrue(Send(true).IsSent);
			Assert.AreEqual((2,2),(_listMade.Count,listQuestions.Count));
			Assert.IsTrue(Send(false).IsSent,"Answered once: nothing is open any more.");
			Assert.AreEqual(2,listQuestions.Count);
		}

		///<summary>Nothing went out: the next press is the first one.</summary>
		[TestMethod]
		public void Hl7Charges_Refused_IsNotRemembered() {
			ServeCharges();
			Fake.NextRefusal=RefuseCharge("no_message_defined","There is no DFT message type defined for the enabled HL7 definition.");
			ApiException apiException=Assert.Throws<ApiException>(() => SendNotes("Old","T2xk"));
			Assert.AreEqual("not",Hl7Calls.GetTextNotSent(apiException,"not","maybe"));
			StringAssert.Contains(ClaimsAreaRouted.GetUserText(apiException),"There is no DFT message type defined");
			Assert.IsFalse(SendNotes("New","TmV3").IsEarlierSent);
			StringAssert.Contains(_listMade.Single(),"TmV3");
		}
		#endregion A try without an answer

		[TestMethod]
		public void Hl7Charges_ProceduresWithoutAnAppointment_TheChartHasAskedAlready() {
			Hl7Calls.FuncIsExchangedOverride=x => x==Hl7Exchange.Definition;
			Fake.FuncAnswerOther=(method,path) => (200,ChargeSent());
			JsonObject MakeQuestion() {
				JsonObject jsonObject=FakeSetupWholesApi.MakeProblem(409,"question","Procedures without an appointment");
				jsonObject["question"]=new JsonObject { ["code"]="procedures_without_appointment",["text"]="Send anyway?",["choices"]=new JsonArray(new JsonObject { ["label"]="Yes",["value"]="Yes" },
					new JsonObject { ["label"]="No",["value"]="No" }) };
				return jsonObject;
			}
			Fake.NextRefusal=MakeQuestion();
			Assert.IsTrue(Hl7Calls.SendCharges(Hl7ChargeSource.Chart,5,0,new List<long> { 31 },isWithoutAppointmentConfirmed:true).IsSent);
			Assert.AreEqual("{\"procedures_without_appointment\":\"Yes\"}",GetBodySent()["Answers"]!.ToJsonString());
			Fake.NextRefusal=MakeQuestion();
			Assert.ThrowsExactly<ApiConfirmDeclinedException>(() => Hl7Calls.SendCharges(Hl7ChargeSource.Chart,5,0,new List<long> { 31 }));
		}

		///<summary>Sent before, perhaps on another computer: staff read that, and not that it was not sent.</summary>
		[TestMethod]
		public void Hl7Charges_SentAlready_IsNoFailure_WithTheApisWords() {
			Hl7Calls.FuncIsExchangedOverride=x => x==Hl7Exchange.Definition;
			List<string> listMessages=BPROCTests.WindowRig.Run(() => {
				Fake.NextRefusal=RefuseCharge("already_sent","The charges of this appointment were sent already.");
				Hl7ChargeSent hl7ChargeSent=Hl7InterfaceL.TrySendCharges(null!,"It was not sent.","It may have been sent.",() => SendNotes("The notes","UERG",hl7ChargeSource:Hl7ChargeSource.AppointmentFinish))!;
				Assert.AreEqual((false,true),(hl7ChargeSent.IsSent,hl7ChargeSent.IsSentBefore),"Nothing goes now.");
				Fake.NextRefusal=RefuseCharge("no_message_defined","There is no DFT message type.");
				Assert.IsNull(Hl7InterfaceL.TrySendCharges(null!,"It was not sent.","It may have been sent.",() => SendNotes("The notes","UERG",hl7ChargeSource:Hl7ChargeSource.AppointmentFinish)));
			});
			Assert.AreEqual(2,listMessages.Count,string.Join(" | ",listMessages));
			StringAssert.Contains(listMessages[0],"The charges of this appointment were sent already.");
			Assert.IsFalse(listMessages[0].Contains("It was not sent.",StringComparison.Ordinal),listMessages[0]);
			StringAssert.Contains(listMessages[1],"It was not sent.");
			StringAssert.Contains(listMessages[1],"There is no DFT message type.","The title alone says nothing.");
		}

		///<summary>A question of the API that no window knows: nothing goes, and staff read it. Nothing is said only when they were asked and said No.</summary>
		[TestMethod]
		public void Hl7Charges_AQuestionNobodyWasAsked_IsShown() {
			Hl7Calls.FuncIsExchangedOverride=x => x==Hl7Exchange.Definition;
			List<string> listMessages=BPROCTests.WindowRig.Run(() => {
				JsonObject jsonObject=RefuseCharge("question","Is this meant?");
				jsonObject["question"]=new JsonObject { ["code"]="something_new",["text"]="Is this meant?",["choices"]=new JsonArray(new JsonObject { ["label"]="Yes",["value"]="Yes" },new JsonObject { ["label"]="No",["value"]="No" }) };
				Fake.NextRefusal=jsonObject;
				Assert.IsNull(Hl7InterfaceL.TrySendCharges(null!,"It was not sent.","It may have been sent.",() => SendNotes("The notes","UERG")));
				Assert.IsNull(Hl7InterfaceL.TrySendCharges(null!,"It was not sent.","It may have been sent.",
					() => throw new ApiConfirmDeclinedException(new ApiException("sendHl7Charges",0,Hl7Calls.CodeEarlierTryUnknown,"","Not known."))));
			});
			StringAssert.Contains(listMessages.Single(),"It was not sent.");
		}

		///<summary>The API names one of the procedures; staff read it by its name.</summary>
		[TestMethod]
		public void Hl7Charges_OneProcedureSentAlready_IsNamed() {
			Hl7Calls.FuncIsExchangedOverride=x => x==Hl7Exchange.Definition;
			List<string> listMessages=BPROCTests.WindowRig.Run(() => {
				Fake.NextRefusal=RefuseCharge("already_sent","In a message already that was sent or waits to be (HL7 Messages): Procedure 31. What is changed afterwards isn't sent: make the same change in the other system. Choose the procedures without these.",31);
				Assert.IsTrue(Hl7InterfaceL.TrySendCharges(null!,"It was not sent.","It may have been sent.",() => SendNotes("The notes","UERG",hl7ChargeSource:Hl7ChargeSource.AppointmentFinish))!.IsSentBefore);
			});
			StringAssert.Contains(listMessages.Single(),"D1110, 1/4/2027","The procedure by its name.");
			StringAssert.Contains(listMessages.Single(),"The message cannot be sent");
			StringAssert.Contains(listMessages.Single(),"Choose the procedures without these.","Staff read that none went, and what to do.");
			Assert.IsFalse(listMessages.Single().Contains("It was not sent.",StringComparison.Ordinal),listMessages.Single());
		}
		#endregion Charges

		#region A failed message once more
		[TestMethod]
		public void Hl7Message_Retried_IsShownAsItIsNow() {
			Hl7Calls.FuncIsExchangedOverride=x => x==Hl7Exchange.Definition;
			Hl7Calls.IsSendAgainKnownOverride=false;
			Assert.AreEqual("OutFailed,InFailed",string.Join(",",Enum.GetValues<HL7MessageStatus>().Where(Hl7Calls.IsRetryOffered)));
			string pathAsked="";
			Fake.FuncAnswerOther=(method,path) => {
				pathAsked=method+" "+path;
				return (200,new JsonObject { ["HL7Msg"]=new JsonObject { ["HL7MsgNum"]=41,["HL7Status"]="InProcessed",["MsgText"]="MSH|",["AptNum"]=null,["DateTStamp"]="2027-01-01T09:30:00-08:00",["PatNum"]=5,
					["Note"]="Left out: AL1 2." },["LeftOut"]=new JsonArray(new JsonObject { ["Segment"]="AL1",["Sequence"]=2,["Reason"]="not_in_the_list",["Code"]="1002" }) });
			};
			B.HL7Msg hL7Msg=Hl7Calls.Retry(new B.HL7Msg { HL7MsgNum=41,HL7Status=HL7MessageStatus.InFailed,Note="" },out List<string> listLeftOut);
			Assert.AreEqual("POST /hl7msgs/41/Retry",pathAsked);
			Assert.IsFalse(_server.GetRequests().Last().Body.Contains("SendAgain",StringComparison.Ordinal),"Only for one that was sent.");
			Assert.AreEqual((41L,HL7MessageStatus.InProcessed,5L,0L,"Left out: AL1 2."),(hL7Msg.HL7MsgNum,hL7Msg.HL7Status,hL7Msg.PatNum,hL7Msg.AptNum,hL7Msg.Note));
			CollectionAssert.AreEqual(new[] { "AL1 2" },listLeftOut);
			Fake.NextRefusal=FakeSetupWholesApi.MakeProblem(409,"text_gone","The text of this message is no longer kept.");
			Assert.AreEqual("text_gone",Assert.Throws<ApiException>(() => Hl7Calls.Retry(hL7Msg,out _)).Code);
		}

		///<summary>A message that was sent goes once more only after a question, and only where the specification and the API have it.</summary>
		[TestMethod]
		public void Hl7Message_ThatWasSent_OnceMore_IsAskedFirst() {
			Hl7Calls.FuncIsExchangedOverride=x => x==Hl7Exchange.EcwOlder;
			Hl7Calls.IsSendAgainKnownOverride=false;
			Assert.IsFalse(Hl7Calls.IsRetryOffered(HL7MessageStatus.OutSent));
			Hl7Calls.IsSendAgainKnownOverride=true;
			Assert.AreEqual("OutSent,OutFailed,InFailed",string.Join(",",Enum.GetValues<HL7MessageStatus>().Where(Hl7Calls.IsRetryOffered)));
			Hl7Calls.FuncIsExchangedOverride=_ => false;
			Assert.IsFalse(Hl7Calls.IsRetryOffered(HL7MessageStatus.OutSent));
			Assert.AreEqual("",Hl7Calls.GetQuestionBeforeRetry(new B.HL7Msg { HL7Status=HL7MessageStatus.OutFailed,MsgText="MSH|" }));
			string asked="This message was sent on "+new DateTime(2027,1,4).ToShortDateString()+". Send it once more? The other program may then have it twice.";
			B.HL7Msg hL7Msg=new B.HL7Msg { HL7MsgNum=41,HL7Status=HL7MessageStatus.OutSent,DateTStamp=new DateTime(2027,1,4,9,42,0),MsgText="MSH|^~\\&|^1.2.3.4^HL7||Example||20270104094200||SIU^S12|C77|P|2.6\r\n" };
			Assert.AreEqual(asked,Hl7Calls.GetQuestionBeforeRetry(hL7Msg));
			hL7Msg.MsgText="MSH|^~\\&|OD||ECW||20270104094200||DFT^P03||P|2.3\r\n";
			Assert.AreEqual(asked+" The other program can't tell the two apart.",Hl7Calls.GetQuestionBeforeRetry(hL7Msg));
		}

		///<summary>The request for a message that was sent asks for it in so many words, and the program goes on with the new message, not with the old one. IsSendAgainKnownOverride stays as it is in the program: the client knows the member.</summary>
		[TestMethod]
		public void Hl7Message_ThatWasSent_OnceMore_SaysSo_AndTheNewOneIsShown() {
			Hl7Calls.FuncIsExchangedOverride=x => x==Hl7Exchange.Definition;
			Assert.IsTrue(Hl7Calls.IsRetryOffered(HL7MessageStatus.OutSent));
			string pathAsked="";
			Fake.FuncAnswerOther=(method,path) => {
				pathAsked=method+" "+path;
				return (200,new JsonObject { ["HL7Msg"]=new JsonObject { ["HL7MsgNum"]=42,["HL7Status"]="OutPending",["MsgText"]="MSH|",["AptNum"]=7,["DateTStamp"]="2027-01-04T09:30:00-08:00",["PatNum"]=5,
					["Note"]="Message 41 once more." },["LeftOut"]=new JsonArray() });
			};
			B.HL7Msg hL7Msg=Hl7Calls.Retry(new B.HL7Msg { HL7MsgNum=41,HL7Status=HL7MessageStatus.OutSent,AptNum=7,PatNum=5,Note="" },out List<string> listLeftOut);
			Assert.AreEqual("POST /hl7msgs/41/Retry",pathAsked);
			LedgerApiKit.AssertJson("{'SendAgain':true}",JsonNode.Parse(_server.GetRequests().Last().Body));
			Assert.AreEqual((42L,HL7MessageStatus.OutPending,5L,7L,"Message 41 once more."),(hL7Msg.HL7MsgNum,hL7Msg.HL7Status,hL7Msg.PatNum,hL7Msg.AptNum,hL7Msg.Note));
			Assert.AreEqual(0,listLeftOut.Count);
		}
		#endregion A failed message once more
	}
}
