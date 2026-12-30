// The made-up practice whose claims the claim files are made of (docs/port-notes/CLAIM-GOLDEN.md): one of each kind that the writers treat differently. Every name, number and code is fictional, every date is fixed
// and every key is fixed, so the files are the same on every day and computer. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness;
using Crud=OpenPmsDentalBusiness.Crud;

namespace M2CLAIMFORMTests {
	public static class ClaimFileData {
		public static readonly DateTime DateService=new DateTime(2025,3,10);
		private static readonly DateTime _dateSent=new DateTime(2025,3,12);
		///<summary>Each table's first key, above every row that the other tests of this assembly make.</summary>
		private const long KEY_FIRST=50001;
		private static readonly string[] _arrayTables={ "provider","providerclinic","providerident","employer","carrier","insplan","inssub","patient","patplan","procedurecode","site","procedurelog","claim","claimproc",
			"insfilingcode","clinic","toothinitial","electid" };
		///<summary>Written by the database or of no meaning for a claim file.</summary>
		private static readonly string[] _arrayColumnsLeftOut={ "DateEntryC","DateTStamp","SecDateTEdit","SecDateTEntry","SecDateEntry","SecUserNumEntry","SecurityHash","ProvColor","OutlineColor","GraphicColor","ApptTextBackColor","ProcCat" };
		private static bool _isSeeded;
		public static readonly Dictionary<string,Claim> DictClaims=new Dictionary<string,Claim>();
		private static readonly Dictionary<string,long> _dictCodes=new Dictionary<string,long>();
		public static long ProvNumGroup;
		public static long ProvNumDana;
		public static long ProvNumLee;
		public static long ProvNumOther;
		public static long ProvNumClinicA;
		public static long ProvNumClinicB;
		public static long SiteNumA;
		public static long SiteNumB;
		public static long CarrierNumFirst;
		public static long ClinicNumNorth;
		public static long InsFilingCodeNumMedicaid;
		public static long InsFilingCodeNumCommercial;
		private static InsPlan _insPlanFirst=null!;
		private static InsPlan _insPlanSecond=null!;
		private static InsPlan _insPlanMedicalFirst=null!;
		private static InsPlan _insPlanMedicalSecond=null!;

		#region Records
		private static long AddProvider(string abbr,string lName,string fName,string mi,string npi,string taxonomy,bool isNotPerson=false) {
			long provNum=Crud.ProviderCrud.Insert(new Provider { Abbr=abbr,LName=lName,FName=fName,MI=mi,Suffix="",NationalProvID=npi,TaxonomyCodeOverride=taxonomy,IsNotPerson=isNotPerson,UsingTIN=true,SSN="99"+npi.Substring(3),
				MedicaidID="",ItemOrder=90,ProvStatus=ProviderStatus.Active });
			Crud.ProviderClinicCrud.Insert(new ProviderClinic { ProvNum=provNum,StateLicense="LIC"+npi.Substring(6),DEANum="",StateRxID="",StateWhereLicensed="OR",CareCreditMerchantId="" });
			return provNum;
		}

		private static Patient AddPatient(string lName,string fName,string middleI,DateTime birthdate,PatientGender patientGender,string address,string address2,string studentStatus="") {
			Patient patient=new Patient { LName=lName,FName=fName,MiddleI=middleI,Birthdate=birthdate,Gender=patientGender,PatStatus=PatientStatus.Patient,Address=address,Address2=address2,City="Sampleton",State="OR",Zip="97001-0001",
				HmPhone="(503)555-0110",PriProv=ProvNumDana,StudentStatus=studentStatus,Position=PatientPosition.Single,SSN="" };
			patient.PatNum=Crud.PatientCrud.Insert(patient);
			patient.Guarantor=patient.PatNum;
			Crud.PatientCrud.Update(patient);
			return patient;
		}

		private static InsPlan AddPlan(string carrierName,string electID,string employer,string groupNum,bool isMedical=false) {
			long carrierNum=Crud.CarrierCrud.Insert(new Carrier { CarrierName=carrierName,ElectID=electID,Address="200 Payer Road",Address2="Floor 2",City="Claimsburg",State="OR",Zip="97003-0003",Phone="(503)555-0120",TIN="",
				CDAnetVersion="" });
			InsPlan insPlan=new InsPlan { CarrierNum=carrierNum,EmployerNum=employer=="" ? 0 : Crud.EmployerCrud.Insert(new Employer { EmpName=employer }),GroupNum=groupNum,GroupName="Sample Group",PlanType="",IsMedical=isMedical,
				FilingCode=InsFilingCodeNumCommercial,PlanNote="",TrojanID="",DivisionNo="",CanadianPlanFlag="",CanadianDiagnosticCode="",CanadianInstitutionCode="",RxBIN="",SopCode="" };
			insPlan.PlanNum=Crud.InsPlanCrud.Insert(insPlan);
			return insPlan;
		}

		///<summary>The plan of a subscriber, and the patients it covers with their relationship and place.</summary>
		private static InsSub AddSubscriber(InsPlan insPlan,Patient patientSubscriber,string subscriberID,params (Patient Patient,Relat Relat,byte Ordinal)[] arrayCovered) {
			InsSub insSub=new InsSub { PlanNum=insPlan.PlanNum,Subscriber=patientSubscriber.PatNum,SubscriberID=subscriberID,ReleaseInfo=true,AssignBen=true,DateEffective=new DateTime(2024,1,1),BenefitNotes="",SubscNote="" };
			insSub.InsSubNum=Crud.InsSubCrud.Insert(insSub);
			foreach((Patient patient,Relat relat,byte ordinal) in arrayCovered) {
				Crud.PatPlanCrud.Insert(new PatPlan { PatNum=patient.PatNum,InsSubNum=insSub.InsSubNum,Ordinal=ordinal,Relationship=relat,PatID="" });
			}
			return insSub;
		}

		private static void AddCode(string procCode,string descript,TreatmentArea treatmentArea,bool isProsth=false) {
			_dictCodes[procCode]=Crud.ProcedureCodeCrud.Insert(new ProcedureCode { ProcCode=procCode,Descript=descript,AbbrDesc=procCode,ProcTime="/X/",TreatArea=treatmentArea,IsProsth=isProsth,
				ProcCat=Defs.GetDefsForCategory(DefCat.ProcCodeCats,true)[0].DefNum,LaymanTerm="",DefaultNote="",SubstitutionCode="",MedicalCode="",DrugNDC="",RevenueCodeDefault="",AlternateCode1="",DefaultClaimNote="",
				DefaultTPNote="",TaxCode="",PaintText="",DiagnosticCodes="" });
		}

		private static Procedure MakeProc(Patient patient,string procCode,double fee,string toothNum="",string surf="",Action<Procedure>? action=null) {
			Procedure procedure=new Procedure { PatNum=patient.PatNum,CodeNum=_dictCodes[procCode],ProcDate=DateService,DateEntryC=DateService,DateTP=DateService,ProcFee=fee,UnitQty=1,ProcStatus=ProcStat.C,ProvNum=ProvNumDana,
				ToothNum=toothNum,Surf=surf,ToothRange="",PlaceService=PlaceOfService.Office,CodeMod1="",CodeMod2="",CodeMod3="",CodeMod4="",RevCode="",Prosthesis="",DiagnosticCode="",DiagnosticCode2="",DiagnosticCode3="",
				DiagnosticCode4="",ClaimNote="",IcdVersion=10 };
			action?.Invoke(procedure);
			procedure.ProcNum=Crud.ProcedureCrud.Insert(procedure);
			return procedure;
		}

		private static Claim AddClaim(string name,Patient patient,InsPlan insPlan,InsSub insSub,Relat relat,List<Procedure> listProcedures,Action<Claim>? action=null) {
			Claim claim=new Claim { PatNum=patient.PatNum,PlanNum=insPlan.PlanNum,InsSubNum=insSub.InsSubNum,PatRelat=relat,DateService=DateService,DateSent=_dateSent,DateSentOrig=_dateSent,ClaimStatus="W",ClaimType="P",
				ProvBill=ProvNumGroup,ProvTreat=ProvNumDana,PlaceService=PlaceOfService.Office,MedType=EnumClaimMedType.Dental,ClaimIdentifier="SAMPLE-"+name,ClaimFee=listProcedures.Sum(x => x.ProcFee),ClaimNote="",AccidentRelated="",
				AccidentST="",AttachedFlags="Mail",AttachmentID="",PreAuthString="",IsProsthesis="N",ReasonUnderPaid="",RefNumString="",UniformBillType="",AdmissionTypeCode="",AdmissionSourceCode="",PatientStatusCode="",
				PriorAuthorizationNumber="",OrigRefNum="",Narrative="",CanadianMaterialsForwarded="",CanadianReferralProviderNum="",CanadianIsInitialLower="",CanadianIsInitialUpper="",CanadaTransRefNum="" };
			action?.Invoke(claim);
			claim.ClaimNum=Crud.ClaimCrud.Insert(claim);
			for(int i=0;i<listProcedures.Count;i++) {
				AddClaimProc(claim,listProcedures[i],i+1,claim.ClaimType=="PreAuth" ? ClaimProcStatus.Preauth : ClaimProcStatus.NotReceived);
			}
			return DictClaims[name]=claim;
		}

		///<summary>procedure null: a total payment.</summary>
		private static void AddClaimProc(Claim claim,Procedure? procedure,int lineNumber,ClaimProcStatus claimProcStatus,double insPayAmt=0,double dedApplied=0,double writeOff=0,DateTime? dateCP=null) {
			Crud.ClaimProcCrud.Insert(new ClaimProc { ClaimNum=claim.ClaimNum,PatNum=claim.PatNum,PlanNum=claim.PlanNum,InsSubNum=claim.InsSubNum,ProcNum=procedure?.ProcNum??0,ProvNum=procedure?.ProvNum??claim.ProvTreat,
				FeeBilled=procedure?.ProcFee??0,CodeSent=procedure==null ? "" : _dictCodes.First(x => x.Value==procedure.CodeNum).Key,ProcDate=procedure?.ProcDate??claim.DateService,DateCP=dateCP??claim.DateService,
				LineNumber=(byte)lineNumber,Status=claimProcStatus,InsPayAmt=insPayAmt,DedApplied=dedApplied,WriteOff=writeOff,Percentage=-1,PercentOverride=-1,AllowedOverride=-1,CopayAmt=-1,CopayOverride=-1,PaidOtherIns=-1,
				DedEst=-1,DedEstOverride=-1,InsEstTotalOverride=-1,PaidOtherInsOverride=-1,WriteOffEst=-1,WriteOffEstOverride=-1,Remarks="",EstimateNote="",ClaimAdjReasonCodes="" });
		}
		#endregion Records

		public static void Seed() {
			if(_isSeeded) {
				return;
			}
			_isSeeded=true;
			foreach(string table in _arrayTables) {
				DataCore.NonQ("ALTER TABLE "+table+" AUTO_INCREMENT="+KEY_FIRST);
			}
			SetPrefs();
			InsFilingCodeNumCommercial=Crud.InsFilingCodeCrud.Insert(new InsFilingCode { Descript="Sample commercial",EclaimCode="CI",ItemOrder=90 });
			InsFilingCodeNumMedicaid=Crud.InsFilingCodeCrud.Insert(new InsFilingCode { Descript="Sample Medicaid",EclaimCode="MC",ItemOrder=91 });
			ProvNumGroup=AddProvider("GRP","Sample Dental Group","","","1000000004","1223G0001X",isNotPerson:true);
			ProvNumDana=AddProvider("DANA","Sample","Dana","R","1000000012","1223P0221X");
			ProvNumLee=AddProvider("LEE","Example","Lee","","1000000020","1223S0112X");
			ProvNumOther=AddProvider("OTHER","Other Dental Group","","","1000000038","1223G0001X",isNotPerson:true);
			ProvNumClinicA=AddProvider("PLACEA","North Sample Hospital","","","1000000046","1223G0001X",isNotPerson:true);
			ProvNumClinicB=AddProvider("PLACEB","South Sample Hospital","","","1000000053","1223G0001X",isNotPerson:true);
			SiteNumA=Crud.SiteCrud.Insert(new Site { Description="North",Note="",Address="1 North Way",Address2="",City="Northton",State="OR",Zip="97011-0011",ProvNum=ProvNumClinicA,PlaceService=PlaceOfService.OutpatHospital });
			SiteNumB=Crud.SiteCrud.Insert(new Site { Description="South",Note="",Address="2 South Way",Address2="",City="Southton",State="OR",Zip="97012-0012",ProvNum=ProvNumClinicB,PlaceService=PlaceOfService.OutpatHospital });
			AddCode("Z0001","Sample exam",TreatmentArea.Mouth);
			AddCode("Z0002","Sample filling",TreatmentArea.Surf);
			AddCode("Z0003","Sample crown",TreatmentArea.Tooth,isProsth:true);
			AddCode("Z0004","Sample extraction",TreatmentArea.Tooth);
			AddCode("Z0005","Sample arch",TreatmentArea.Arch);
			AddCode("Z0800","Sample lab",TreatmentArea.None);
			AddCode("10001","Sample incision",TreatmentArea.None);
			AddCode("ZZ901","Sample medical exam",TreatmentArea.None);
			_insPlanFirst=AddPlan("Sample Mutual Dental","ZZ101","Sample Mills","GRP100");
			CarrierNumFirst=_insPlanFirst.CarrierNum;
			_insPlanSecond=AddPlan("Example Benefit Trust","ZZ102","Example Foods","GRP200");
			_insPlanMedicalFirst=AddPlan("Sample Medical Mutual","ZZ103","Sample Mills","MED100",isMedical:true);
			_insPlanMedicalSecond=AddPlan("Example Medical Trust","ZZ104","Example Foods","MED200",isMedical:true);
			foreach(string electID in new[] { "ZZ101","ZZ102" }) {//the site number that the payer gave the billing provider
				Crud.ProviderIdentCrud.Insert(new ProviderIdent { ProvNum=ProvNumGroup,PayorID=electID,SuppIDType=ProviderSupplementalID.SiteNumber,IDNumber="SITE"+electID.Substring(2) });
			}
			Cache.Refresh(InvalidType.AllLocal);
			SeedClaims();
			SeedXConnect();
		}

		///<summary>After all the others, so that their numbers stay: a clinic, and a claim with everything that XConnect's check can be told.</summary>
		private static void SeedXConnect() {
			ClinicNumNorth=Crud.ClinicCrud.Insert(new Clinic { Description="Sample Dental North",Abbr="North",Address="10 North Street",Address2="Suite 3",City="Northton",State="OR",Zip="97011-0021",Phone="5035550131",Fax="5035550132",
				BillingAddress="11 Billing Street",BillingAddress2="Floor 1",BillingCity="Billton",BillingState="OR",BillingZip="97014-0022",PayToAddress="12 Pay Street",PayToAddress2="",PayToCity="Payton",PayToState="OR",
				PayToZip="97015-0023",SchedNote="",TimeZone="",EmailAliasOverride="",ItemOrder=90 });
			Crud.ElectIDCrud.Insert(new ElectID { PayorID="ZZ105",CarrierName="Sample State Medicaid",IsMedicaid=true,ProviderTypes="",Comments="" });
			InsPlan insPlan=AddPlan("Sample State Medicaid","ZZ105","","GRP300");
			AddCode("Z0006","Sample quadrant",TreatmentArea.Quad);
			AddCode("Z0007","Sample range",TreatmentArea.ToothRange);
			//One who bills with their own number and has a license, one without a license whom two payers gave a number.
			long provNumKim=AddProvider("KIM","Soloson","Kim","","1000000061","1223X0400X");
			long provNumPat=AddProvider("PAT","Plainson","Pat","L","1000000079","1223E0200X");
			DataCore.NonQ("UPDATE provider SET UsingTIN=0,StateLicense='DL0061',StateWhereLicensed='OR',MedicaidID='MCD0061' WHERE ProvNum="+POut.Long(provNumKim));
			DataCore.NonQ("UPDATE provider SET MedicaidID='MCD0079' WHERE ProvNum="+POut.Long(provNumPat));
			foreach((ProviderSupplementalID providerSupplementalID,string number) in new[] { (ProviderSupplementalID.BlueCross,"BC0079"),(ProviderSupplementalID.BlueShield,"BS0079") }) {
				Crud.ProviderIdentCrud.Insert(new ProviderIdent { ProvNum=provNumPat,PayorID="ZZ105",SuppIDType=providerSupplementalID,IDNumber=number });
			}
			Patient patientRob=AddPatient("Exampleton","Rob","",new DateTime(1975,12,13),PatientGender.Male,"7 Example Street","");
			Patient patientMax=AddPatient("Exampleton","Max","P",new DateTime(2006,1,2),PatientGender.Other,"8 Campus Road","Room 9",studentStatus:"P");
			patientMax.SchoolName="Sample College";
			patientMax.Position=PatientPosition.Married;
			patientMax.EmployerNum=Crud.EmployerCrud.Insert(new Employer { EmpName="Sample Bakery" });
			Crud.PatientCrud.Update(patientMax);
			InsSub insSub=AddSubscriber(insPlan,patientRob,"SUB-0005",(patientMax,Relat.Child,1));
			foreach((string toothNum,ToothInitialType toothInitialType) in new[] { ("1",ToothInitialType.Missing),("16",ToothInitialType.Missing),("8",ToothInitialType.Primary) }) {
				Crud.ToothInitialCrud.Insert(new ToothInitial { PatNum=patientMax.PatNum,ToothNum=toothNum,InitialType=toothInitialType,DrawingSegment="",DrawText="" });
			}
			AddClaim("XFull",patientMax,insPlan,insSub,Relat.Child,new List<Procedure> {
				MakeProc(patientMax,"Z0003",1234.56,"19",action:x => { x.Prosthesis="R";x.DateOriginalProsth=new DateTime(2015,1,20);x.DiagnosticCode="K02.9";x.DiagnosticCode2="K05.10";x.IsPrincDiag=true;x.ProvNum=provNumPat; }),
				MakeProc(patientMax,"Z0001",57,action:x => { x.SiteNum=SiteNumA;x.ProvNum=ProvNumClinicA;x.CodeMod1="25";x.CodeMod2="59";x.CodeMod3="76";x.CodeMod4="77";x.DiagnosticCode="K08.109";x.DiagnosticCode2="K05.10"; }),
				MakeProc(patientMax,"Z0002",90.1,"14","O"),
				MakeProc(patientMax,"Z0002",110,"15","MO"),
				MakeProc(patientMax,"Z0006",75.5,surf:"LL",action:x => x.UnitQty=2),
				MakeProc(patientMax,"Z0005",420,surf:"L"),
				MakeProc(patientMax,"Z0007",33.33,action:x => x.ToothRange="2,3,5"),
				MakeProc(patientMax,"Z0800",12) },x => {
					x.ProvBill=provNumKim;
					x.ProvTreat=provNumPat;
					x.ClinicNum=ClinicNumNorth;
					x.CorrectionType=ClaimCorrectionType.Replacement;
					x.OrigRefNum="REF-0001";
					x.PriorAuthorizationNumber="PA-0001";
					x.AttachmentID="DXC0012345";
					x.AttachedFlags="EoB,Note,Perio,Misc";
					x.ClaimNote="Synthetic note for the payer";
					x.Narrative="Synthetic narrative";
					x.IsProsthesis="R";
					x.IsOrtho=true;
					x.OrthoDate=new DateTime(2025,2,17);
					x.OrthoTotalM=24;
					x.OrthoRemainM=23;
					x.AccidentRelated="A";
					x.AccidentDate=new DateTime(2025,1,5);
					x.AccidentST="OR";
				});
		}

		private static void SeedClaims() {
			Patient patientAva=AddPatient("Sampleton","Ava","Q",new DateTime(1980,2,3),PatientGender.Female,"1 Example Street","Apt 4");
			Patient patientCarl=AddPatient("Sampleton","Carl","",new DateTime(1979,4,5),PatientGender.Male,"1 Example Street","Apt 4");
			Patient patientBen=AddPatient("Sampleton","Ben","T",new DateTime(2005,6,7),PatientGender.Male,"3 Campus Road","",studentStatus:"F");
			Patient patientTess=AddPatient("Exampleton","Tess","",new DateTime(1990,8,9),PatientGender.Female,"5 Example Street","");
			Patient patientJo=AddPatient("Berg, van der","Jo-Ann","A",new DateTime(1985,10,11),PatientGender.Female,"Voorbeeldstraat 12 b","");
			Relat child=Relat.Child;
			InsSub insSubFirst=AddSubscriber(_insPlanFirst,patientAva,"SUB-0001",(patientAva,Relat.Self,1),(patientBen,child,1));
			InsSub insSubSecond=AddSubscriber(_insPlanSecond,patientCarl,"SUB-0002",(patientBen,child,2));
			InsSub insSubMedicalFirst=AddSubscriber(_insPlanMedicalFirst,patientAva,"MED-0001",(patientBen,child,3));
			InsSub insSubMedicalSecond=AddSubscriber(_insPlanMedicalSecond,patientCarl,"MED-0002",(patientBen,child,4));
			InsSub insSubTess=AddSubscriber(_insPlanFirst,patientTess,"SUB-0003",(patientTess,Relat.Self,1));
			InsSub insSubJo=AddSubscriber(_insPlanFirst,patientJo,"SUB-0004",(patientJo,Relat.Self,1));
			AddClaim("A",patientAva,_insPlanFirst,insSubFirst,Relat.Self,new List<Procedure> { MakeProc(patientAva,"Z0001",57.25),MakeProc(patientAva,"Z0002",210.5,"30","MOD") },x => x.AttachedFlags="");
			//The first insurance's claim, received: a payment with a deductible and a write-off, a payment alone, nothing, and a total payment.
			void AddSecondary(string name,InsPlan insPlan,InsSub insSub,InsPlan insPlanOther,InsSub insSubOther,List<Procedure> listProcedures,Action<Claim> action) {
				Claim claimFirst=AddClaim(name+"-first",patientBen,insPlanOther,insSubOther,child,new List<Procedure>(),x => {
					x.ClaimStatus="R";
					x.DateReceived=new DateTime(2025,3,28);
					action(x);
					x.ClaimIdentifier="SAMPLE-"+name+"-FIRST";
					x.ClaimFee=listProcedures.Sum(y => y.ProcFee);
				});
				DateTime datePaid=new DateTime(2025,3,28);
				AddClaimProc(claimFirst,listProcedures[0],1,ClaimProcStatus.Received,insPayAmt:60,dedApplied:25,writeOff:15.5,dateCP:datePaid);
				AddClaimProc(claimFirst,listProcedures[1],2,ClaimProcStatus.Received,insPayAmt:80.25,dateCP:datePaid);
				AddClaimProc(claimFirst,listProcedures[2],3,ClaimProcStatus.Received,dateCP:datePaid);
				AddClaimProc(claimFirst,null,0,ClaimProcStatus.Received,insPayAmt:10,dateCP:datePaid.AddDays(1));
				AddClaim(name,patientBen,insPlan,insSub,child,listProcedures,x => {
					x.ClaimType="S";
					x.PlanNum2=insPlanOther.PlanNum;
					x.InsSubNum2=insSubOther.InsSubNum;
					x.PatRelat2=child;
					x.PlaceService=PlaceOfService.OutpatHospital;
					x.ClaimNote="Synthetic note for the payer";
					x.AttachmentID="ZZATT12345";
					x.AttachedFlags="EoB";
					action(x);
				});
			}
			Action<Procedure> actionPlace=x => x.PlaceService=PlaceOfService.OutpatHospital;
			AddSecondary("B",_insPlanSecond,insSubSecond,_insPlanFirst,insSubFirst,new List<Procedure> { MakeProc(patientBen,"Z0001",120,action:actionPlace),MakeProc(patientBen,"Z0002",185.4,"3","O",actionPlace),
				MakeProc(patientBen,"Z0004",240,"17",action:x => { actionPlace(x);x.ProvNum=ProvNumLee;x.ProcDate=DateService.AddDays(1); }) },x => x.ClaimIdentifier="5012/6012-SAMPLE-ID-0001");
			foreach(EnumClaimMedType enumClaimMedType in new[] { EnumClaimMedType.Medical,EnumClaimMedType.Institutional }) {
				Action<Procedure> actionMedical=x => {
					actionPlace(x);
					x.DiagnosticCode="K02.9";
					x.IsPrincDiag=true;
					x.RevCode=enumClaimMedType==EnumClaimMedType.Institutional ? "0999" : "";
				};
				AddSecondary(enumClaimMedType==EnumClaimMedType.Medical ? "C" : "D",_insPlanMedicalSecond,insSubMedicalSecond,_insPlanMedicalFirst,insSubMedicalFirst,new List<Procedure> {
					MakeProc(patientBen,"10001",120,action:actionMedical),MakeProc(patientBen,"ZZ901",185.4,action:x => { actionMedical(x);x.CodeMod1="25"; }),
					MakeProc(patientBen,"ZZ901",240,action:x => { actionMedical(x);x.ProvNum=ProvNumLee;x.ProcDate=DateService.AddDays(1); }) },x => {
						x.MedType=enumClaimMedType;
						x.ClaimIdentifier="5012/6013-SAMPLE-ID-000"+(enumClaimMedType==EnumClaimMedType.Medical ? "2" : "3");
						if(enumClaimMedType==EnumClaimMedType.Institutional) {
							x.UniformBillType="831";
							x.AdmissionTypeCode="3";
							x.AdmissionSourceCode="1";
							x.PatientStatusCode="01";
						}
					});
			}
			AddClaim("T",patientTess,_insPlanFirst,insSubTess,Relat.Self,new List<Procedure> { MakeProc(patientTess,"Z0001",57.25,action:actionPlace) },x => x.PlaceService=PlaceOfService.OutpatHospital);
			AddClaim("Ortho",patientTess,_insPlanFirst,insSubTess,Relat.Self,new List<Procedure> { MakeProc(patientTess,"Z0005",4200,surf:"U") },x => {
				x.IsOrtho=true;
				x.OrthoDate=new DateTime(2025,2,17);
				x.OrthoTotalM=24;
				x.OrthoRemainM=23;
			});
			Action<Procedure> actionReplacement=x => { x.Prosthesis="R";x.DateOriginalProsth=new DateTime(2015,1,20); };
			AddClaim("Prosthesis",patientTess,_insPlanFirst,insSubTess,Relat.Self,new List<Procedure> { MakeProc(patientTess,"Z0003",1234.56,"14",action:actionReplacement) },x => x.IsProsthesis="R");
			AddClaim("Predetermination",patientTess,_insPlanFirst,insSubTess,Relat.Self,new List<Procedure> { MakeProc(patientTess,"Z0003",1234.56,"19",action:x => { x.ProcStatus=ProcStat.TP;x.Prosthesis="I"; }) },x => {
				x.ClaimType="PreAuth";
				x.IsProsthesis="I";
			});
			AddClaim("PreauthAll",patientTess,_insPlanFirst,insSubTess,Relat.Self,new List<Procedure> {
				MakeProc(patientTess,"Z0003",1234.56,"14",action:x => { x.ProcStatus=ProcStat.TP;actionReplacement(x); }),MakeProc(patientTess,"Z0005",4200,surf:"U",action:x => x.ProcStatus=ProcStat.TP) },x => {
					x.ClaimType="PreAuth";
					x.IsProsthesis="R";
					x.PriorDate=new DateTime(2015,1,20);
					x.IsOrtho=true;
					x.OrthoDate=new DateTime(2025,2,17);
					x.OrthoTotalM=24;
					x.OrthoRemainM=23;
					x.AccidentRelated="A";
					x.AccidentDate=new DateTime(2025,1,5);
					x.AccidentST="OR";
				});
			AddClaim("Eleven",patientBen,_insPlanSecond,insSubSecond,child,Enumerable.Range(1,11).Select(x => MakeProc(patientBen,"Z0002",100+x,(x+1).ToString(CultureInfo.InvariantCulture),"O")).ToList(),x => {
				x.ClaimType="S";
				x.PlanNum2=_insPlanFirst.PlanNum;
				x.InsSubNum2=insSubFirst.InsSubNum;
				x.PatRelat2=child;
			});
			AddClaim("Dutch",patientJo,_insPlanFirst,insSubJo,Relat.Self,new List<Procedure> { MakeProc(patientJo,"Z0005",1234.5,surf:"U"),MakeProc(patientJo,"Z0002",0.05,"30","MOD"),MakeProc(patientJo,"Z0800",75) },x => {
				x.AccidentRelated="O";
				x.AccidentDate=new DateTime(2025,1,5);
			});
		}

		///<summary>What the writers read of the practice, so that nothing of the new database's own values is in a file.</summary>
		public static readonly Dictionary<PrefName,string> DictPrefs=new Dictionary<PrefName,string> {
			{ PrefName.PracticeTitle,"Sample Dental" },{ PrefName.PracticeAddress,"100 Example Way" },{ PrefName.PracticeAddress2,"Suite 2" },{ PrefName.PracticeCity,"Sampleton" },{ PrefName.PracticeST,"OR" },
			{ PrefName.PracticeZip,"97000-1234" },{ PrefName.PracticePhone,"5035550100" },{ PrefName.PracticeFax,"5035550101" },{ PrefName.ClaimIdPrefix,"[PatNum]/" },{ PrefName.PracticePayToAddress,"" },{ PrefName.UseBillingAddressOnClaims,"0" },{ PrefName.EclaimsSeparateTreatProv,"0" },
			{ PrefName.EclaimsSubscIDUsesPatID,"0" },{ PrefName.ClaimMedProvTreatmentAsOrdering,"0" },{ PrefName.ClaimCobInsPaidBehavior,((int)EclaimCobInsPaidBehavior.Both).ToString(CultureInfo.InvariantCulture) },
			{ PrefName.EasyNoClinics,"1" },{ PrefName.UseInternationalToothNumbers,"0" },
			{ PrefName.PracticePayToAddress2,"" },{ PrefName.PracticePayToCity,"" },{ PrefName.PracticePayToST,"" },{ PrefName.PracticePayToZip,"" },{ PrefName.PracticeBillingAddress,"" },{ PrefName.PracticeBillingAddress2,"" },
			{ PrefName.PracticeBillingCity,"" },{ PrefName.PracticeBillingST,"" },{ PrefName.PracticeBillingZip,"" },{ PrefName.PracticeBillingPhone,"" },
		};

		private static void SetPrefs() {
			foreach((PrefName prefName,string value) in DictPrefs) {
				Prefs.UpdateString(prefName,value);
			}
			Cache.Refresh(InvalidType.Prefs);
		}

		#region As JSON
		private static JsonNode? ToNode(object value) {
			return value switch {
				DateTime dateTime => dateTime.Year<1880 ? null : JsonValue.Create(dateTime.TimeOfDay==TimeSpan.Zero ? dateTime.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture)
					: dateTime.ToString("yyyy-MM-ddTHH:mm:ss",CultureInfo.InvariantCulture)),
				string text => text=="" ? null : JsonValue.Create(text),
				TimeSpan timeSpan => timeSpan==TimeSpan.Zero ? null : JsonValue.Create(timeSpan.ToString("c",CultureInfo.InvariantCulture)),
				DBNull _ => null,
				IFormattable number => number.ToString(null,CultureInfo.InvariantCulture)=="0" ? null : JsonNode.Parse(number.ToString(null,CultureInfo.InvariantCulture)!),
				_ => JsonValue.Create(value.ToString()),
			};
		}

		///<summary>Every row of the practice: a column that is empty, 0 or without a date is left out.</summary>
		public static string WriteRows() {
			JsonObject jsonObject=new JsonObject { ["Settings"]=new JsonObject(DictPrefs.Where(x => x.Value!="").Select(x => KeyValuePair.Create(x.Key.ToString(),(JsonNode?)JsonValue.Create(x.Value)))),
				["Claims"]=new JsonObject(DictClaims.Select(x => KeyValuePair.Create(x.Key,(JsonNode?)JsonValue.Create(x.Value.ClaimNum)))) };
			foreach(string table in _arrayTables) {
				DataTable dataTable=DataCore.GetTable("SELECT * FROM "+table+" ORDER BY 1");
				List<DataColumn> listColumns=dataTable.Columns.Cast<DataColumn>().Where(x => !_arrayColumnsLeftOut.Contains(x.ColumnName)).ToList();
				JsonArray jsonArray=new JsonArray();
				foreach(DataRow row in dataTable.Rows.Cast<DataRow>().Where(x => Convert.ToInt64(x[0],CultureInfo.InvariantCulture)>=KEY_FIRST)) {
					jsonArray.Add(new JsonObject(listColumns.Select(x => KeyValuePair.Create(x.ColumnName,ToNode(row[x]))).Where(x => x.Value!=null)));
				}
				jsonObject[table]=jsonArray;
			}
			return jsonObject.ToJsonString(Options);
		}

		public static readonly JsonSerializerOptions Options=new JsonSerializerOptions { WriteIndented=true,Encoder=System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
		#endregion As JSON
	}
}
