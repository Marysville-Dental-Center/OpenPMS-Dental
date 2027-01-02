// What the tests of Canada's claims share (docs/specs/canada-claims-program.md): a CDA service that the test plays, its answers, and a made-up practice with CDAnet providers, carriers and plans.
// No test reaches a network. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using DataConnectionBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Eclaims;
using Shared.Tests;
using UnitTestsCore;

namespace BCLAIMTests {
	///<summary>The practice's side and the CDA service's folder. Dispose puts every seam back.</summary>
	public sealed class CanadaKit:IDisposable {
		///<summary>Made up. Every message has it.</summary>
		public const string SOFTWARE_NUMBER="Z9x";
		public static readonly Encoding EncodingCda=Encoding.GetEncoding(850);
		public readonly LegacySendKit Kit=new LegacySendKit();
		public readonly Clearinghouse ClearinghouseClin;
		///<summary>Each message the service took, in order.</summary>
		public readonly List<string> ListMessages=new List<string>();
		private readonly TimeSpan _timeSpanWaitOld=Canadian.TimeSpanWaitForAnswer;
		private static int _electIdLast=770000;

		///<summary>Call BClaimDb.Begin before. The program keeps the claims, as in every test of its own connections' rows.</summary>
		public CanadaKit(EclaimsCommBridge eclaimsCommBridge=EclaimsCommBridge.ITRANS2) {
			OpenPmsDentalBusiness.Api.ApiRouting.FuncIsRoutedOverride=x => false;
			Clearinghouse clearinghouse=Kit.NewClearinghouse(eclaimsCommBridge);
			clearinghouse.Eformat=ElectronicClaimFormat.Canadian;
			clearinghouse.ISA08=SOFTWARE_NUMBER;
			clearinghouse.ClientProgram=Path.Combine(Kit.Folder,"service.exe");
			Clearinghouses.Insert(clearinghouse);
			Clearinghouses.RefreshCache();
			ClearinghouseClin=Clearinghouses.OverrideFields(Clearinghouses.GetClearinghouse(clearinghouse.ClearinghouseNum),0);
			Canadian.TimeSpanWaitForAnswer=TimeSpan.FromSeconds(30);
			_regionOld=PrefC.GetString(PrefName.LanguageAndRegion);
			SetRegion("en-CA");
			Thread.CurrentThread.CurrentCulture=new CultureInfo("en-CA");
		}

		public void Dispose() {
			Thread.CurrentThread.CurrentCulture=new CultureInfo("en-US");
			Canadian.TimeSpanWaitForAnswer=_timeSpanWaitOld;
			SetRegion(_regionOld);
			OpenPmsDentalBusiness.Api.ApiRouting.FuncIsRoutedOverride=null;
			Kit.Dispose();
		}

		private readonly string _regionOld;

		///<summary>The practice's, by which the OpenPMS API makes its claims.</summary>
		public static void SetRegion(string cultureName) {
			Prefs.UpdateString(PrefName.LanguageAndRegion,cultureName);
			Cache.Refresh(InvalidType.Prefs);
		}

		public static void WithPref(PrefName prefName,long value,Action action) {
			long valueOld=PrefC.GetLong(prefName);
			Prefs.UpdateLong(prefName,value);
			Cache.Refresh(InvalidType.Prefs);
			try {
				action();
			}
			finally {
				Prefs.UpdateLong(prefName,valueOld);
				Cache.Refresh(InvalidType.Prefs);
			}
		}

		#region The service
		///<summary>Runs action with a CDA service that answers each message with funcAnswer: what its output file holds. Null: it takes the message and never answers.</summary>
		public void WithService(Func<string,string?> funcAnswer,Action action) {
			using ManualResetEventSlim manualResetEventStop=new ManualResetEventSlim();
			Exception? exceptionService=null;
			Thread thread=new Thread(() => {
				try {
					while(!manualResetEventStop.Wait(20)) {
						foreach(string path in Directory.GetFiles(Kit.ExportPath,"input.*")) {
							string extension=Path.GetExtension(path);
							string message=File.ReadAllText(path,EncodingCda);
							lock(ListMessages) {
								ListMessages.Add(message);
							}
							string? answer=funcAnswer(message);
							File.Move(path,Path.Combine(Kit.ExportPath,"_nput"+extension),true);
							if(answer!=null) {
								WriteAnswer(extension,answer);
							}
						}
					}
				}
				catch(Exception ex) {
					exceptionService=ex;
				}
			});
			thread.Start();
			try {
				action();
			}
			finally {
				manualResetEventStop.Set();
				thread.Join();
			}
			Assert.IsNull(exceptionService,exceptionService?.ToString());
		}

		///<summary>extension: ".001" for the message with the number 1, 1001 and so on.</summary>
		public void WriteAnswer(string extension,string answer) {
			string pathTemp=Path.Combine(Kit.Folder,"answer"+extension);
			File.WriteAllText(pathTemp,answer,EncodingCda);
			File.Move(pathTemp,Path.Combine(Kit.ExportPath,"output"+extension),true);
		}

		///<summary>What action sends to a service that refuses everything before it goes out (1013, no certificate).</summary>
		public List<string> Capture(Action action) {
			ListMessages.Clear();
			WithService(x => Refusal,() => {
				try {
					action();
				}
				catch(ApplicationException ex) when(ex.Message.Contains("1013")) {
					return;
				}
			});
			return ListMessages.ToList();
		}

		public const string Refusal="1,1013,000,";

		///<summary>How long a message waits for its answer. Disposing the kit puts it back.</summary>
		public static TimeSpan WaitForAnswer { set => Canadian.TimeSpanWaitForAnswer=value; }

		///<summary>What the program does by itself with the heartbeat: answers that came late are read, and told to the API (or the stand-in).</summary>
		public static void Recover() {
			LegacySendRecovery.RunLeft(LegacySender.MakeApi(isBackground:true),LegacySender.MakeJournal());
		}

		///<summary>The OpenPMS API for the sends is a stand-in from here on, until the returned action.</summary>
		public static Action UseStandInApi() {
			FakeLegacySendApi fakeLegacySendApi=new FakeLegacySendApi(new ClockForTests()) { UserNum=Security.CurUser.UserNum,IsCanada=true };
			OpenPmsDentalBusiness.Api.ApiClaims.FuncIsSendingTheApisOverride=() => true;
			OpenPmsDentalBusiness.Api.ApiClaims.FuncIsCanadaServedOverride=() => true;
			LegacySender.FuncMakeApiForTests=() => fakeLegacySendApi;
			return () => {
				OpenPmsDentalBusiness.Api.ApiClaims.FuncIsSendingTheApisOverride=null;
				OpenPmsDentalBusiness.Api.ApiClaims.FuncIsCanadaServedOverride=null;
				LegacySender.FuncMakeApiForTests=null;
			};
		}
		#endregion The service

		#region Answers
		///<summary>An answer's text: fields by their number and value, in the order of the message, each as long as the standard has it: numbers with zeros before, the rest with blanks behind.
		///The start is the message's own prefix, number and version.</summary>
		public static string Answer(string message,string type,params (string id,string value)[] arrayFields) {
			return "1,0,000,"+AnswerText(message.Substring(0,12),message.Substring(12,6),message.Substring(18,2),type,arrayFields);
		}

		public static string AnswerText(string prefix,string sequenceNumber,string version,string type,params (string id,string value)[] arrayFields) {
			StringBuilder stringBuilder=new StringBuilder(prefix+sequenceNumber+version+type);
			foreach((string id,string value) in arrayFields) {
				if(id=="G40") {//as long as G39 says
					stringBuilder.Append(value);
					continue;
				}
				CCDField ccdField=new CCDField(id,type,version=="02");
				int length=ccdField.GetRequiredLength(new CCDFieldInputter());
				stringBuilder.Append(ccdField.format=="N" || ccdField.format=="D" ? value.PadLeft(length,'0') : value.PadRight(length));
				Assert.IsTrue(value.Length<=length,id+" has room for "+length);
			}
			return stringBuilder.ToString();
		}

		///<summary>What every answer of version 04 begins with after its type.</summary>
		private static List<(string,string)> GetStart(string electId,string mailbox) {
			return new List<(string,string)> { ("A05",electId),("A07","0"),("A11",mailbox),("B01",ProviderNumber),("B02",OfficeNumber) };
		}

		///<summary>11: the claim was taken. status: A, B, C, E, H, M, N, R.</summary>
		public static string ClaimAck(string message,string electId,string status="A",string mailbox="N",string reference="SYNREF00000001") {
			List<(string,string)> listFields=GetStart(electId,mailbox);
			listFields.AddRange(new[] { ("G01",reference),("G05",status),("G06","0"),("G07","Synthetic disposition"),("G04","12000"),("G27","E"),("G31","0"),("G39","0"),("G42","1") });
			return Answer(message,"11",listFields.ToArray());
		}

		public static string ReversalAck(string message,string electId,string status) {
			List<(string,string)> listFields=GetStart(electId,"N");
			listFields.AddRange(new[] { ("E19","1"),("G01","SYNREF00000001"),("G05",status),("G06","0"),("G07","Synthetic disposition"),("G04","12000"),("G31","0") });
			return Answer(message,"12",listFields.ToArray());
		}

		///<summary>14: nothing is left in the mailbox.</summary>
		public static string MailboxEmpty(string message,string electId) {
			List<(string,string)> listFields=GetStart(electId,"N");
			listFields.AddRange(new[] { ("B03",ProviderNumber),("G05","X"),("G06","0"),("G07","") });
			return Answer(message,"14",listFields.ToArray());
		}

		///<summary>21: what a carrier pays. listLines: the benefit of each line, in cents. embedded: an answer inside it, whole.</summary>
		public static string Eob(string message,string electId,int totalCents,IReadOnlyList<int> listLines,string embedded="",string note="",string sequenceNumber="",string mailbox="N") {
			List<(string,string)> listFields=GetStart(electId,mailbox);
			listFields.AddRange(new[] { ("G01","SYNREF00000001"),("G03","20260302"),("G04",totalCents.ToString(CultureInfo.InvariantCulture)),("G27","E"),
				("F06",listLines.Count.ToString(CultureInfo.InvariantCulture)),("G10","0"),("G11",note=="" ? "0" : "1"),("G28",listLines.Sum().ToString(CultureInfo.InvariantCulture)),("G29","0"),("G30",""),
				("F01","4"),("G33","0"),("G55",listLines.Sum().ToString(CultureInfo.InvariantCulture)),("G39",embedded.Length.ToString(CultureInfo.InvariantCulture)),("G42","1") });
			for(int i=0;i<listLines.Count;i++) {
				listFields.AddRange(new[] { ("F07",(i+1).ToString(CultureInfo.InvariantCulture)),("G12",listLines[i].ToString(CultureInfo.InvariantCulture)),("G13","500"),("G14","80"),
					("G15",listLines[i].ToString(CultureInfo.InvariantCulture)),("G43","0"),("G56","0"),("G57","0"),("G58","0"),("G02","0"),("G59","0"),("G60","0"),("G61","0"),("G16",note=="" ? "0" : "1"),("G17","0") });
			}
			if(note!="") {
				listFields.AddRange(new[] { ("G41","1"),("G45","1"),("G26",note) });
			}
			if(embedded!="") {
				listFields.Add(("G40",embedded));
			}
			string answer=Answer(message,"21",listFields.ToArray());
			return sequenceNumber=="" ? answer : answer.Replace(message.Substring(0,18),message.Substring(0,12)+sequenceNumber);
		}
		#endregion Answers

		#region The practice
		public const string ProviderNumber="990000001";
		public const string OfficeNumber="9901";

		public static Provider NewProvider(string number=ProviderNumber,string officeNumber=OfficeNumber) {
			long provNum=ProviderT.CreateProvider("C"+BClaimDb.NewSuffix().Substring(0,4),"Synthetic","Provider");
			Provider provider=Providers.GetProv(provNum).Copy();
			provider.IsCDAnet=true;
			provider.NationalProvID=number;
			provider.CanadianOfficeNum=officeNumber;
			Providers.Update(provider);
			Providers.RefreshCache();
			return provider;
		}

		public static CanadianNetwork NewNetwork(string abbr="SYN",bool isRprHandler=false) {
			CanadianNetwork canadianNetwork=new CanadianNetwork { Abbrev=abbr,Descript="Synthetic network",CanadianTransactionPrefix="SYNPREFIX",CanadianIsRprHandler=isRprHandler };
			canadianNetwork.CanadianNetworkNum=CanadianNetworks.Insert(canadianNetwork);
			CanadianNetworks.RefreshCache();
			return canadianNetwork;
		}

		public static Carrier NewCarrier(CanadianNetwork canadianNetwork,string version="04",string electId="",CanSupTransTypes canSupTransTypes=AllTypes) {
			Carrier carrier=CarrierT.CreateCarrier("Synthetic Canadian Carrier "+BClaimDb.NewSuffix());
			Carrier carrierOld=carrier.Copy();
			carrier.IsCDA=true;
			carrier.ElectID=electId=="" ? (++_electIdLast).ToString(CultureInfo.InvariantCulture) : electId;
			carrier.CDAnetVersion=version;
			carrier.CanadianEncryptionMethod=1;
			carrier.CanadianNetworkNum=canadianNetwork.CanadianNetworkNum;
			carrier.CanadianSupportedTypes=canSupTransTypes;
			Carriers.Update(carrier,carrierOld);
			Carriers.RefreshCache();
			return carrier;
		}

		public const CanSupTransTypes AllTypes=(CanSupTransTypes)(262144*2-1);

		public static InsPlan NewPlan(Carrier carrier,string number,string planFlag="") {
			InsPlan insPlan=InsPlanT.CreateInsPlan(carrier.CarrierNum);
			InsPlan insPlanOld=insPlan.Copy();
			insPlan.GroupNum="PLAN"+number;
			insPlan.DivisionNo="DIV"+number;
			insPlan.DentaideCardSequence=3;
			insPlan.CanadianPlanFlag=planFlag;
			insPlan.CanadianDiagnosticCode="DIAG1";
			insPlan.CanadianInstitutionCode="INST1";
			InsPlans.Update(insPlan,insPlanOld);
			return InsPlans.RefreshOne(insPlan.PlanNum);
		}

		public static void NewEtransNumbers() {
			DataCore.NonQ("DELETE FROM etrans");//the sequence numbers and counters begin anew
		}
		#endregion The practice
	}

	///<summary>A patient with one or two CDAnet plans, procedures with labs and an extracted tooth; every date is fixed, so the messages are the same each time.</summary>
	public sealed class CanadaScenario {
		public Patient Patient_=null!;
		public Patient Spouse=null!;
		public Provider ProviderTreat=null!;
		public Provider ProviderBill=null!;
		public CanadianNetwork Network=null!;
		public Carrier Carrier1=null!;
		public Carrier? Carrier2;
		public InsPlan Plan1=null!;
		public InsPlan? Plan2;
		public InsSub Sub1=null!;
		public InsSub? Sub2;
		public readonly List<Procedure> ListProcedures=new List<Procedure>();
		public static readonly DateTime DateService=new DateTime(2026,3,2);

		public static CanadaScenario New(string version="04",bool hasSecond=false,string version2="04",string electId="",string planFlag="A",bool isAssigned=true) {
			CanadaScenario scenario=new CanadaScenario();
			scenario.ProviderTreat=CanadaKit.NewProvider();
			scenario.ProviderBill=CanadaKit.NewProvider("990000002","9902");
			scenario.Network=CanadaKit.NewNetwork();
			scenario.Carrier1=CanadaKit.NewCarrier(scenario.Network,version,electId);
			scenario.Plan1=CanadaKit.NewPlan(scenario.Carrier1,"1",planFlag);
			scenario.Patient_=NewPatient(scenario,"Ren\u00e9","Tremblay-C\u00f4t\u00e9","Q","fr",new DateTime(1980,5,6));
			scenario.Spouse=NewPatient(scenario,"Anne","O'Synthetic","","",new DateTime(1982,7,8));
			scenario.Sub1=NewSub(scenario,scenario.Patient_,scenario.Plan1,1,"123-456-789","01",Relat.Self,isAssigned);
			if(hasSecond) {
				scenario.Carrier2=CanadaKit.NewCarrier(scenario.Network,version2);
				scenario.Plan2=CanadaKit.NewPlan(scenario.Carrier2,"2");
				scenario.Sub2=NewSub(scenario,scenario.Spouse,scenario.Plan2,2,"987-654-321","02",Relat.Spouse,isAssigned);
			}
			ProcedureCodeT.CreateProcCode("99905",treatmentArea:TreatmentArea.Tooth,paintType:ToothPaintingType.Extraction);
			ProcedureCodeT.CreateProcCode("99901",treatmentArea:TreatmentArea.Surf);
			ProcedureCodeT.CreateProcCode("99902",treatmentArea:TreatmentArea.Tooth);
			ProcedureCodeT.CreateProcCode("99903");
			ProcedureCodeT.CreateProcCode("99904",isCanadianLab:true);
			ProcedureT.CreateProcedure(scenario.Patient_,"99905",ProcStat.EO,"14",0,new DateTime(2020,1,15));
			scenario.AddProcedure("99902","3",800.5,100,50.25);
			scenario.AddProcedure("99901","19",120,surf:"MO");
			scenario.AddProcedure("99903","",45);
			return scenario;
		}

		private static Patient NewPatient(CanadaScenario scenario,string fName,string lName,string middleI,string language,DateTime birthdate) {
			Patient patient=PatientT.CreatePatient(BClaimDb.NewSuffix(),priProvNum:scenario.ProviderTreat.ProvNum,lName:lName,fName:fName,birthDate:birthdate,language:language,address:"1 Example Street",
				city:"Exampleville",zip:"A1A 1A1",state:"ON",middleI:middleI);
			Patient patientOld=patient.Copy();
			patient.LName=lName;//without the suffix that the tests' own maker may add
			patient.FName=fName;
			patient.Address2="Unit 2";
			patient.Gender=PatientGender.Female;
			patient.CanadianEligibilityCode=4;
			patient.SchoolName="Example School";
			Patients.Update(patient,patientOld);
			return Patients.GetPat(patient.PatNum);
		}

		private static InsSub NewSub(CanadaScenario scenario,Patient patientSubscriber,InsPlan insPlan,byte ordinal,string subscriberId,string patId,Relat relat,bool isAssigned) {
			InsSub insSub=InsSubT.CreateInsSub(patientSubscriber.PatNum,insPlan.PlanNum,subscriberId);
			insSub.AssignBen=isAssigned;
			InsSubs.Update(insSub);
			PatPlan patPlan=PatPlanT.CreatePatPlan(ordinal,scenario.Patient_.PatNum,insSub.InsSubNum);
			patPlan.PatID=patId;
			patPlan.Relationship=relat;
			PatPlans.Update(patPlan);
			return InsSubs.GetOne(insSub.InsSubNum);
		}

		public void AddProcedure(string code,string toothNum,double fee,double feeLab1=0,double feeLab2=0,string surf="") {
			Procedure procedure=ProcedureT.CreateProcedure(Patient_,code,ProcStat.C,toothNum,fee,DateService,provNum:ProviderTreat.ProvNum,surf:surf);
			ListProcedures.Add(procedure);
			foreach(double feeLab in new[] { feeLab1,feeLab2 }.Where(x => x>0)) {
				ProcedureT.CreateProcedure(Patient_,"99904",ProcStat.C,"",feeLab,DateService,provNum:ProviderTreat.ProvNum,procNumLab:procedure.ProcNum);
			}
		}

		///<summary>type: P, S or PreAuth. Of the second plan for S.</summary>
		public Claim NewClaim(string type="P",Action<Claim>? actionFill=null) {
			InsPlan insPlan=type=="S" ? Plan2! : Plan1;
			InsSub insSub=type=="S" ? Sub2! : Sub1;
			Claim claim=BClaimDb.CreateClaim(Patient_,insPlan,insSub.InsSubNum,type,EnumClaimMedType.Dental,"W",DateService);
			claim.ProvTreat=ProviderTreat.ProvNum;
			claim.ProvBill=ProviderBill.ProvNum;
			claim.PatRelat=type=="S" ? Relat.Spouse : Relat.Self;
			if(Plan2!=null) {
				claim.PlanNum2=type=="S" ? Plan1.PlanNum : Plan2.PlanNum;
				claim.InsSubNum2=type=="S" ? Sub1.InsSubNum : Sub2!.InsSubNum;
				claim.PatRelat2=type=="S" ? Relat.Self : Relat.Spouse;
			}
			claim.CanadianMaterialsForwarded="";
			claim.CanadianIsInitialUpper="X";
			claim.CanadianIsInitialLower="X";
			claim.ClaimFee=ListProcedures.Sum(x => x.ProcFee);
			actionFill?.Invoke(claim);
			Claims.Update(claim);
			for(int i=0;i<ListProcedures.Count;i++) {
				ClaimProc claimProc=BClaimDb.CreateClaimProc(ListProcedures[i],insPlan,insSub.InsSubNum,claim.ClaimNum,type=="PreAuth" ? ClaimProcStatus.Preauth : ClaimProcStatus.NotReceived);
				claimProc.LineNumber=(byte)(i+1);
				ClaimProcs.Update(claimProc);
			}
			return Claims.GetClaim(claim.ClaimNum);
		}
	}
}
