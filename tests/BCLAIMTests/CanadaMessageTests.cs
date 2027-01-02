// The messages to Canada's claim networks, byte for byte (docs/specs/canada-claims-program.md, C2): Golden/CanadaMessages.txt was written by the program as it built them before the messages were
// separated from what the program saved around them, at 1.0.5. One number in it was put in by hand: 990000002, the billing provider's (B03), in the two messages about eligibility of version 04; the
// test had taken the one of the scratch database's default provider. It is written again with OPMS_WRITE_CANADA_GOLDEN=1, which only a change of the standard is a reason for. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Eclaims;

namespace BCLAIMTests {
	[TestClass]
	public class CanadaMessageTests {
		private CanadaKit _kit=null!;
		private readonly List<string> _listLines=new List<string>();

		[TestInitialize]
		public void TestInitialize() {
			BClaimDb.Begin();
			_kit=new CanadaKit();
		}

		[TestCleanup]
		public void TestCleanup() {
			_kit?.Dispose();
			if(BClaimDb.SkipReason==null) {
				BClaimDb.SetStorage(DataStorageType.InDatabase);
			}
		}

		private static string GetPathGolden([CallerFilePath] string path="") {
			return Path.Combine(Path.GetDirectoryName(path)!,"Golden","CanadaMessages.txt");
		}

		///<summary>name: the scenario. Carriers get their numbers as the tests run, so they are written as what they are.</summary>
		private void Add(string name,CanadaScenario scenario,Action action,int count=1) {
			List<string> listMessages=_kit.Capture(action);
			Assert.AreEqual(count,listMessages.Count,name);
			for(int i=0;i<listMessages.Count;i++) {
				int place=name=="outstanding 02" ? 22 : 28;//that one names no carrier
				Assert.AreEqual(CanadaKit.SOFTWARE_NUMBER,listMessages[i].Substring(place,3),name+": field A06 is the number that the practice typed in.");
				string message=(listMessages[i].Substring(0,place)+"[A06]"+listMessages[i].Substring(place+3)).Replace(scenario.Carrier1.ElectID,"[CAR1]").Replace(DateTime.Today.ToString("yyyyMMdd",CultureInfo.InvariantCulture),"[TODAY]");
				if(scenario.Carrier2!=null) {
					message=message.Replace(scenario.Carrier2.ElectID,"[CAR2]");
				}
				_listLines.Add(name+(count==1 ? "" : " "+(i+1).ToString(CultureInfo.InvariantCulture))+"\t"+listMessages[i].Length.ToString(CultureInfo.InvariantCulture)+"\t"+message);
			}
		}

		private void AddClaim(string name,CanadaScenario scenario,Claim claim) {
			CanadaKit.NewEtransNumbers();
			Add(name,scenario,() => Send(claim));
		}

		private void Send(Claim claim) {
			Canadian.SendClaim(_kit.ClearinghouseClin,Claims.GetQueueList(claim.ClaimNum,0,0).Single(),false,true,null,null,null);
		}

		private static void FillClaim(Claim claim) {
			claim.CanadianMaterialsForwarded="EI";
			claim.CanadianReferralProviderNum="REF0000001";
			claim.CanadianReferralReason=3;
			claim.AccidentDate=new DateTime(2026,2,1);
			claim.PreAuthString="PRE000001";
			claim.CanadianIsInitialUpper="N";
			claim.CanadianDateInitialUpper=new DateTime(2015,4,5);
			claim.CanadianIsInitialLower="Y";
			claim.CanadianDateInitialLower=new DateTime(2016,5,6);
			claim.IsOrtho=true;
			claim.CanadianMaxProsthMaterial=7;
			claim.CanadianMandProsthMaterial=2;
		}

		[TestMethod]
		public void EveryMessage_IsAsBefore() {
			Claims_();
			SecondClaims();
			Reversals();
			Attachments();
			Eligibility();
			Requests();
			string text=string.Join("\n",_listLines)+"\n";
			string path=GetPathGolden();
			if(Environment.GetEnvironmentVariable("OPMS_WRITE_CANADA_GOLDEN")=="1") {
				Directory.CreateDirectory(Path.GetDirectoryName(path)!);
				File.WriteAllText(path,text,new UTF8Encoding(false));
				Assert.Inconclusive("Written: "+path);
			}
			string[] arrayGolden=File.ReadAllText(path,Encoding.UTF8).Replace("\r\n","\n").TrimEnd('\n').Split('\n');
			for(int i=0;i<Math.Min(arrayGolden.Length,_listLines.Count);i++) {
				Assert.AreEqual(arrayGolden[i],_listLines[i]);
			}
			Assert.AreEqual(arrayGolden.Length,_listLines.Count);
		}

		private void Claims_() {
			CanadaScenario scenario=CanadaScenario.New(hasSecond:true);
			AddClaim("claim 04, two plans",scenario,scenario.NewClaim(actionFill:FillClaim));
			scenario=CanadaScenario.New(planFlag:"",isAssigned:false);
			AddClaim("claim 04, one plan, pays the subscriber",scenario,scenario.NewClaim());
			scenario=CanadaScenario.New(planFlag:"N");
			AddClaim("predetermination 04",scenario,scenario.NewClaim("PreAuth"));
			AddClaim("predetermination 04, orthodontics",scenario,scenario.NewClaim("PreAuth",x => {
				x.CanadaEstTreatStartDate=new DateTime(2026,4,1);
				x.CanadaInitialPayment=500.5;
				x.CanadaPaymentMode=1;
				x.CanadaTreatDuration=24;
				x.CanadaNumAnticipatedPayments=12;
				x.CanadaAnticipatedPayAmount=100;
			}));
			scenario=CanadaScenario.New(electId:"000125");
			AddClaim("claim 04, carrier that wants a tooth for everything",scenario,scenario.NewClaim());
			scenario=CanadaScenario.New("02",hasSecond:true,version2:"02");
			AddClaim("claim 02, two plans",scenario,scenario.NewClaim(actionFill:FillClaim));
			scenario=CanadaScenario.New("02",isAssigned:false);
			AddClaim("claim 02, one plan",scenario,scenario.NewClaim(actionFill:x => x.CanadianMaterialsForwarded="I"));
			AddClaim("predetermination 02",scenario,scenario.NewClaim("PreAuth"));
		}

		///<summary>A claim to the second plan repeats what the first one's message said, and carries its EOB.</summary>
		private void SecondClaims() {
			foreach(string version2 in new[] { "04","02" }) {
				CanadaScenario scenario=CanadaScenario.New(hasSecond:true,version2:version2);
				Claim claim=scenario.NewClaim();
				CanadaKit.NewEtransNumbers();
				//The first plan pays all of it, so no second claim is made by itself.
				_kit.WithService(x => CanadaKit.Eob(x,scenario.Carrier1.ElectID,30000,new[] { 10000,10000,10000 },note:"Synthetic note"),() => Send(claim));
				Claim claimSecond=scenario.NewClaim("S");
				Add("second claim to version "+version2,scenario,() => Send(claimSecond));
			}
		}

		private void Reversals() {
			foreach(string version in new[] { "04","02" }) {
				CanadaScenario scenario=CanadaScenario.New(version);
				Claim claim=SendTaken(scenario,version);
				Add("reversal "+version,scenario,() => CanadianOutput.SendClaimReversal(_kit.ClearinghouseClin,claim,scenario.Plan1,scenario.Sub1,true,null));
			}
		}

		private Claim SendTaken(CanadaScenario scenario,string version="04") {
			Claim claim=scenario.NewClaim();
			CanadaKit.NewEtransNumbers();
			_kit.WithService(x => version=="04" ? CanadaKit.ClaimAck(x,scenario.Carrier1.ElectID) : CanadaKit.Answer(x,"11",("A05",scenario.Carrier1.ElectID),("A07","0"),("B01",CanadaKit.ProviderNumber),
				("B02",CanadaKit.OfficeNumber),("G01","SYNREF00000001"),("G05","E"),("G06","0"),("G07","Synthetic disposition"),("G02","Y"),("G04","12000"),("G27","E")),() => Send(claim));
			claim=Claims.GetClaim(claim.ClaimNum);
			Assert.AreEqual("SYNREF00000001",claim.CanadaTransRefNum);
			return claim;
		}

		private void Attachments() {
			BClaimDb.SetStorage(DataStorageType.LocalAtoZ);
			CanadaScenario scenario=CanadaScenario.New();
			Claim claim=SendTaken(scenario);
			foreach((string name,string text) in new[] { ("long.txt","Synthetic attachment, the longer one."),("short.pdf","Synthetic.") }) {
				string nameFile=Guid.NewGuid().ToString("N")+Path.GetExtension(name);
				File.WriteAllText(Path.Combine(EmailAttaches.GetAttachPath(),nameFile),text,Encoding.ASCII);
				claim.Attachments.Add(new ClaimAttach { ClaimNum=claim.ClaimNum,DisplayedFileName=name,ActualFileName=nameFile });
			}
			Claims.Update(claim);
			Add("attachments",scenario,() => CanadianOutput.SendAttachments(_kit.ClearinghouseClin,claim.PatNum,scenario.Plan1,scenario.Sub1,claim));
		}

		private void Eligibility() {
			foreach((string version,string planFlag) in new[] { ("04","A"),("04",""),("02","") }) {
				CanadaScenario scenario=CanadaScenario.New(version,planFlag:planFlag);
				Patient patient=scenario.Spouse;
				CanadaKit.NewEtransNumbers();
				CanadaKit.WithPref(PrefName.InsBillingProv,scenario.ProviderBill.ProvNum,() => Add("eligibility "+version+(planFlag=="" ? "" : ", plan flag "+planFlag),scenario,
					() => CanadianOutput.SendElegibility(_kit.ClearinghouseClin,patient.PatNum,scenario.Plan1,new DateTime(2026,3,2),Relat.Spouse,"02",false,scenario.Sub1,true,null)));
			}
		}

		///<summary>Bug 50: the summary of one carrier ended in an error, and that of every carrier in "does not support".</summary>
		[TestMethod]
		public void TheSummary_OfACarrier_AndOfEveryCarrier_IsAsked() {
			CanadaScenario scenario=CanadaScenario.New();
			DateTime date=new DateTime(2026,3,2);
			string ofOne=_kit.Capture(() => CanadianOutput.GetSummaryReconciliation(_kit.ClearinghouseClin,scenario.Carrier1,null,scenario.ProviderTreat,date,true,null)).Single();
			StringAssert.StartsWith(ofOne,"SYNPREFIX   ");
			Assert.AreEqual(("05",scenario.Carrier1.ElectID,63),(ofOne.Substring(20,2),ofOne.Substring(22,6),ofOne.Length));
			string ofAll=_kit.Capture(() => CanadianOutput.GetSummaryReconciliation(_kit.ClearinghouseClin,CanadianOutput.MakeCarrierOfAll(CanSupTransTypes.RequestForSummaryReconciliation_05),null,scenario.ProviderTreat,
				date,true,null)).Single();
			Assert.AreEqual((new string(' ',12),"999999",63),(ofAll.Substring(0,12),ofAll.Substring(22,6),ofAll.Length));
		}

		private void Requests() {
			CanadaScenario scenario=CanadaScenario.New();
			CanadaKit.NewEtransNumbers();
			DateTime date=new DateTime(2026,3,2);
			Add("payment reconciliation",scenario,() => CanadianOutput.GetPaymentReconciliations(_kit.ClearinghouseClin,scenario.Carrier1,scenario.ProviderTreat,scenario.ProviderBill,date,0,true,null));
			Add("summary reconciliation of a network",scenario,() => CanadianOutput.GetSummaryReconciliation(_kit.ClearinghouseClin,null,scenario.Network,scenario.ProviderTreat,date,true,null));
			CanadaKit.WithPref(PrefName.ClearinghouseDefaultDent,_kit.ClearinghouseClin.HqClearinghouseNum,() => {
				Add("outstanding of a carrier",scenario,() => CanadianOutput.GetOutstandingForDefault(scenario.ProviderTreat,"04",scenario.Carrier1));
				Add("outstanding 02",scenario,() => CanadianOutput.GetOutstandingForDefault(scenario.ProviderTreat,"02"));
			});
			CanadianNetwork canadianNetwork=CanadaKit.NewNetwork("SYR",isRprHandler:true);
			Carrier carrier=CanadaKit.NewCarrier(canadianNetwork);
			Add("payment reconciliation of a network that answers for its carriers",scenario,() => CanadianOutput.GetPaymentReconciliations(_kit.ClearinghouseClin,carrier,scenario.ProviderTreat,scenario.ProviderBill,
				date,0,true,null));
		}
	}
}
