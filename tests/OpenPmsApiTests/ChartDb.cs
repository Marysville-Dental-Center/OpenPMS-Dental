// READS-CHART (docs/port-notes/READS-CHART.md): patients in a scratch database that have something in every part of the Chart module, and the answers of getChartModule about them: the rows as they are
// stored, and the facts (who paid, what is on a claim, which laboratory is gone) worked out here by themselves, not by the program. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Text.Json.Nodes;
using System.Threading;
using CodeBase;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Rows;
using B=OpenPmsDentalBusiness;
using Crud=OpenPmsDentalBusiness.Crud;

namespace OpenPmsApi.Tests {
	internal sealed class ChartDb {
		public const string FIELD="School";
		public static readonly DateTime DateDone=new DateTime(2026,3,2);
		///<summary>With everything.</summary>
		public B.Patient Anna=null!;
		///<summary>A child of the family, with a little.</summary>
		public B.Patient Ben=null!;
		///<summary>Of another family of the super family, with nothing.</summary>
		public B.Patient Dora=null!;
		///<summary>A clone of Anna.</summary>
		public B.Patient Clone=null!;
		public long ProcNumPlan;
		public long ProcNumDone;
		public long ProcNumLocked;
		public long ProcNumDeleted;
		public long AptNumPlanned;
		public long SheetNum;
		public long PriorityHigh;
		public long PriorityLow;
		private readonly Dictionary<string,long> _dictCodeNums=new Dictionary<string,long>();
		private long _provNum;
		private long _userNum;

		public IEnumerable<B.Patient> All => new[] { Anna,Ben,Dora,Clone };

		#region Filling
		///<summary>In the database that is connected now, whose lists are in memory.</summary>
		public static ChartDb Fill() {
			ChartDb chartDb=new ChartDb();
			chartDb.FillAll();
			return chartDb;
		}

		private B.Patient AddPatient(string fName,string lName,DateTime birthdate,Action<B.Patient>? action=null) {
			B.Patient patient=new B.Patient { LName=lName,FName=fName,PatStatus=B.PatientStatus.Patient,PriProv=_provNum,Birthdate=birthdate,ImageFolder=lName+fName,
				BillingType=B.Defs.GetDefsForCategory(B.DefCat.BillingTypes,true)[0].DefNum };
			action?.Invoke(patient);
			patient.PatNum=Crud.PatientCrud.Insert(patient);
			if(patient.Guarantor==0) {
				patient.Guarantor=patient.PatNum;
			}
			Crud.PatientCrud.Update(patient);
			return patient;
		}

		private void AddCode(string procCode,string descript,B.TreatmentArea treatmentArea) {
			long codeNum=B.PIn.Long(B.DataCore.GetScalar("SELECT COALESCE(MAX(CodeNum),0) FROM procedurecode WHERE ProcCode='"+procCode+"'"));
			if(codeNum==0) {
				codeNum=Crud.ProcedureCodeCrud.Insert(new B.ProcedureCode { ProcCode=procCode,Descript=descript,AbbrDesc=descript,TreatArea=treatmentArea,ProcCat=B.Defs.GetDefsForCategory(B.DefCat.ProcCodeCats,true)[0].DefNum });
			}
			_dictCodeNums[procCode]=codeNum;
		}

		private long AddProc(B.Patient patient,string procCode,B.ProcStat procStat,DateTime date,Action<B.Procedure>? action=null,params (string note,bool isSigned,int minutes)[] arrayNotes) {
			B.Procedure procedure=new B.Procedure { PatNum=patient.PatNum,CodeNum=_dictCodeNums[procCode],ProcStatus=procStat,ProcDate=date,DateTP=date.AddDays(-30),DateEntryC=date,ProvNum=_provNum,ProcFee=120.5,
				UnitQty=1 };
			action?.Invoke(procedure);
			procedure.ProcNum=Crud.ProcedureCrud.Insert(procedure);
			foreach((string note,bool isSigned,int minutes) in arrayNotes) {
				long procNoteNum=Crud.ProcNoteCrud.Insert(new B.ProcNote { PatNum=patient.PatNum,ProcNum=procedure.ProcNum,Note=note,UserNum=_userNum,Signature=isSigned ? "sample" : "" });
				B.DataCore.NonQ("UPDATE procnote SET EntryDateTime="+B.POut.DateT(date.AddHours(12).AddMinutes(minutes))+" WHERE ProcNoteNum="+procNoteNum);
			}
			return procedure.ProcNum;
		}

		private long AddApt(B.Patient patient,B.ApptStatus apptStatus,DateTime dateTime,Action<B.Appointment>? action=null) {
			B.Appointment appointment=new B.Appointment { PatNum=patient.PatNum,AptStatus=apptStatus,AptDateTime=dateTime,ProvNum=_provNum,Pattern="//XXXX//",ProcDescript="#3-MO",Note="Sample "+apptStatus };
			action?.Invoke(appointment);
			return Crud.AppointmentCrud.Insert(appointment);
		}

		private void AddDisplayFields() {
			List<B.DisplayField> listDisplayFields=B.DisplayFields.GetDefaultList(B.DisplayFieldCategory.ChartPatientInformation);
			foreach(string name in B.DisplayFields.GetAllAvailableList(B.DisplayFieldCategory.ChartPatientInformation).Select(x => x.InternalName).Concat(new[] { "Tobacco Use","Specialty","Discharge Date",
				"Broken Appts","Pat Restrictions","Payor Types","Super Head","Referred From","PatFields" }).Distinct())
			{
				if(name!="" && listDisplayFields.TrueForAll(x => x.InternalName!=name)) {
					listDisplayFields.Add(new B.DisplayField { InternalName=name,Category=B.DisplayFieldCategory.ChartPatientInformation });
				}
			}
			for(int i=0;i<listDisplayFields.Count;i++) {
				listDisplayFields[i].ItemOrder=i;
				Crud.DisplayFieldCrud.Insert(listDisplayFields[i]);
			}
		}

		private void FillAll() {
			B.Prefs.UpdateBoolNoCache(B.PrefName.EasyNoClinics,true);
			B.Prefs.UpdateBoolNoCache(B.PrefName.ShowFeatureSuperfamilies,true);
			B.Prefs.UpdateBoolNoCache(B.PrefName.ShowFeaturePatientClone,true);
			B.Prefs.UpdateBoolNoCache(B.PrefName.PatientSSNMasked,false);
			B.Prefs.UpdateBoolNoCache(B.PrefName.PatientDOBMasked,false);
			B.Prefs.UpdateBoolNoCache(B.PrefName.UseProviderColorsInChart,true);
			B.Prefs.UpdateBoolNoCache(B.PrefName.ShowFeatureEhr,true);//the patient information shows the tobacco use only then
			B.Prefs.UpdateBoolNoCache(B.PrefName.EasyHideHospitals,false);//and the discharge date
			_provNum=Crud.ProviderCrud.Insert(new B.Provider { Abbr="DocS",LName="Sample",FName="Dana",ProvColor=Color.SeaGreen });
			PriorityHigh=Crud.DefCrud.Insert(new B.Def { Category=B.DefCat.TxPriorities,ItemName="First",ItemOrder=1,ItemColor=Color.White,ItemValue="" });
			PriorityLow=Crud.DefCrud.Insert(new B.Def { Category=B.DefCat.TxPriorities,ItemName="Later",ItemOrder=2,ItemColor=Color.LightYellow,ItemValue="" });
			long defNumSpecialty=Crud.DefCrud.Insert(new B.Def { Category=B.DefCat.ClinicSpecialty,ItemName="Ortho",ItemValue="" });
			Crud.PatFieldDefCrud.Insert(new B.PatFieldDef { FieldName=FIELD,FieldType=B.PatFieldType.Text });
			B.Cache.Refresh(B.InvalidType.AllLocal);
			AddDisplayFields();
			AddCode("D2150","amalgam, two surfaces",B.TreatmentArea.Surf);
			AddCode("D2391","composite, one surface",B.TreatmentArea.Surf);
			AddCode("D7140","extraction",B.TreatmentArea.Tooth);
			AddCode("D0120","periodic exam",B.TreatmentArea.Mouth);
			AddCode("D1206","fluoride varnish",B.TreatmentArea.Mouth);
			AddCode("D9986","missed appointment",B.TreatmentArea.Mouth);
			AddCode(B.ProcedureCodes.GroupProcCode,"group note",B.TreatmentArea.Mouth);
			B.Cache.Refresh(B.InvalidType.AllLocal);
			_userNum=B.Userods.GetFirstOrDefault(x => !x.IsHidden).UserNum;
			Anna=AddPatient("Anna","Sampleton",new DateTime(1984,10,12),x => { x.SSN="123456789";x.MedUrgNote="Sample urgent note";x.Premed=true; });
			Anna.SuperFamily=Anna.PatNum;
			Crud.PatientCrud.Update(Anna);
			Ben=AddPatient("Ben","Sampleton",new DateTime(DateTime.Today.Year-9,10,11),x => { x.Guarantor=Anna.PatNum;x.SuperFamily=Anna.PatNum;x.Position=B.PatientPosition.Child; });
			Dora=AddPatient("Dora","Example",new DateTime(1970,12,10),x => x.SuperFamily=Anna.PatNum);
			Clone=AddPatient("ANNA","SAMPLETON",new DateTime(1984,10,12));
			Crud.PatientLinkCrud.Insert(new B.PatientLink { PatNumFrom=Anna.PatNum,PatNumTo=Clone.PatNum,LinkType=B.PatientLinkType.Clone });
			Crud.DefLinkCrud.Insert(new B.DefLink { DefNum=defNumSpecialty,FKey=Anna.PatNum,LinkType=B.DefLinkType.Patient });
			FillAppointmentsAndProcs();
			FillOtherRows();
			FillInformation();
			B.Cache.Refresh(B.InvalidType.AllLocal);
			foreach(B.Patient patient in All) {
				B.PatientNotes.Refresh(patient.PatNum,patient.Guarantor);
				B.EhrPatients.Refresh(patient.PatNum);
				B.TreatPlans.AuditPlans(patient.PatNum,B.TreatPlanType.Insurance);
			}
			B.DataCore.NonQ("UPDATE patientnote SET Treatment='Sample treatment note',MedicalComp='Sample medical note',Service='Sample service note' WHERE PatNum="+Anna.PatNum);
			B.DataCore.NonQ("UPDATE ehrpatient SET DischargeDate='2026-04-05' WHERE PatNum="+Anna.PatNum);
		}

		private void FillAppointmentsAndProcs() {
			long aptNumDone=AddApt(Anna,B.ApptStatus.Complete,DateDone.AddHours(9));
			AptNumPlanned=AddApt(Anna,B.ApptStatus.Planned,DateTime.MinValue,x => { x.ItemOrderPlanned=1;x.ProcDescript="#3-MO, #14-B"; });
			long aptNumPlannedOpen=AddApt(Anna,B.ApptStatus.Planned,DateTime.MinValue,x => { x.ItemOrderPlanned=2;x.Note="Sample second visit"; });
			AddApt(Anna,B.ApptStatus.Scheduled,DateTime.Today.AddDays(5).AddHours(10),x => x.NextAptNum=AptNumPlanned);
			AddApt(Anna,B.ApptStatus.Broken,new DateTime(2026,2,3,14,30,0));
			AddApt(Anna,B.ApptStatus.UnschedList,DateTime.MinValue);
			AddApt(Ben,B.ApptStatus.Scheduled,DateTime.Today.AddDays(7).AddHours(8));
			ProcNumPlan=AddProc(Anna,"D2150",B.ProcStat.TP,DateDone.AddDays(1),x => { x.ToothNum="3";x.Surf="MO";x.Priority=PriorityHigh;x.PlannedAptNum=AptNumPlanned;x.ProvNum=_provNum; });
			AddProc(Anna,"D2391",B.ProcStat.TP,DateDone.AddDays(1),x => { x.ToothNum="14";x.Surf="B";x.Priority=PriorityLow;x.PlannedAptNum=aptNumPlannedOpen; });
			ProcNumDone=AddProc(Anna,"D2391",B.ProcStat.C,DateDone,x => { x.ToothNum="19";x.Surf="L";x.AptNum=aptNumDone;x.ProcTime=new TimeSpan(9,15,0); },("The first version.",false,1),("Sample note of what was done.",true,2));
			B.DataCore.NonQ("INSERT INTO proclingualclassv (ProcNum) VALUES ("+ProcNumDone+")");
			ProcNumLocked=AddProc(Anna,"D0120",B.ProcStat.C,DateDone,x => { x.AptNum=aptNumDone;x.IsLocked=true; },("Sample exam note.",false,1));
			AddProc(Anna,"D1206",B.ProcStat.D,DateDone,x => x.IsLocked=true,("An invalid one still shows.",false,1));
			ProcNumDeleted=AddProc(Anna,"D1206",B.ProcStat.D,DateDone.AddDays(-10));
			AddProc(Anna,"D7140",B.ProcStat.EO,new DateTime(2019,5,6),x => x.ToothNum="1");
			AddProc(Anna,"D2150",B.ProcStat.EC,new DateTime(2024,5,6),x => { x.ToothNum="30";x.Surf="DO";x.HideGraphics=true; });
			AddProc(Anna,"D7140",B.ProcStat.R,DateDone.AddDays(-3),x => x.ToothNum="16");
			AddProc(Anna,"D2391",B.ProcStat.Cn,DateDone.AddDays(-3),x => { x.ToothNum="8";x.Surf="F"; });
			AddProc(Anna,"D9986",B.ProcStat.C,new DateTime(2026,2,3));
			AddProc(Anna,"D9986",B.ProcStat.D,new DateTime(2026,1,3));
			AddProc(Ben,"D0120",B.ProcStat.C,DateDone,null,("Sample note of a child.",false,1));
			long procNumGroup=AddProc(Anna,B.ProcedureCodes.GroupProcCode,B.ProcStat.EC,DateDone,null,("Sample note of the visit.",false,3));
			foreach(long procNum in new[] { ProcNumDone,ProcNumLocked }) {
				Crud.ProcGroupItemCrud.Insert(new B.ProcGroupItem { GroupNum=procNumGroup,ProcNum=procNum });
			}
			Crud.ProcMultiVisitCrud.Insert(new B.ProcMultiVisit { PatNum=Anna.PatNum,GroupProcMultiVisitNum=1,ProcNum=ProcNumDone,ProcStatus=B.ProcStat.C,IsInProcess=true });
			Crud.ProcMultiVisitCrud.Insert(new B.ProcMultiVisit { PatNum=Anna.PatNum,GroupProcMultiVisitNum=1,ProcNum=ProcNumPlan,ProcStatus=B.ProcStat.TP,IsInProcess=true });
			long payNum=Crud.PaymentCrud.Insert(new B.Payment { PatNum=Anna.PatNum,PayAmt=20,PayDate=DateDone,PayType=B.Defs.GetDefsForCategory(B.DefCat.PaymentTypes,true)[0].DefNum });
			Crud.PaySplitCrud.Insert(new B.PaySplit { PayNum=payNum,PatNum=Anna.PatNum,ProcNum=ProcNumDone,SplitAmt=20,DatePay=DateDone,ProvNum=_provNum });
			Crud.ClaimProcCrud.Insert(new B.ClaimProc { PatNum=Anna.PatNum,ProcNum=ProcNumLocked,ClaimNum=71,Status=B.ClaimProcStatus.NotReceived,ProvNum=_provNum });
			Crud.ClaimProcCrud.Insert(new B.ClaimProc { PatNum=Anna.PatNum,ProcNum=ProcNumPlan,ClaimNum=72,Status=B.ClaimProcStatus.Preauth,ProvNum=_provNum });
		}

		private void FillOtherRows() {
			long commType=B.Defs.GetDefsForCategory(B.DefCat.CommLogTypes,true)[0].DefNum;
			foreach((B.Patient patient,string note) in new[] { (Anna,"Sample call of the mother"),(Ben,"Sample call for the child"),(Dora,"Sample call of the other family") }) {
				Crud.CommlogCrud.Insert(new B.Commlog { PatNum=patient.PatNum,CommDateTime=DateDone.AddHours(15),DateTimeEnd=DateDone.AddHours(15.25),CommType=commType,Note=note,UserNum=_userNum,
					Signature=patient==Anna ? "sample" : "" });
			}
			Crud.FormPatCrud.Insert(new B.FormPat { PatNum=Anna.PatNum,FormDateTime=DateDone.AddHours(8) });
			Crud.RxPatCrud.Insert(new B.RxPat { PatNum=Anna.PatNum,RxDate=DateDone,Drug="Samplicillin 500 mg",Disp="21",Notes="Sample prescription note",ProvNum=_provNum,UserNum=_userNum });
			long laboratoryNum=Crud.LaboratoryCrud.Insert(new B.Laboratory { Description="Example Lab",Phone="(555)555-0143" });
			Crud.LabCaseCrud.Insert(new B.LabCase { PatNum=Anna.PatNum,LaboratoryNum=laboratoryNum,DateTimeCreated=DateDone.AddHours(10),DateTimeDue=DateDone.AddDays(9),DateTimeSent=DateDone.AddDays(1),
				Instructions="Sample instructions",ProvNum=_provNum });
			Crud.LabCaseCrud.Insert(new B.LabCase { PatNum=Anna.PatNum,LaboratoryNum=laboratoryNum+100,DateTimeCreated=DateDone.AddDays(-5).AddHours(10),Instructions="Of a laboratory that is gone",ProvNum=_provNum });
			long taskListParent=Crud.TaskListCrud.Insert(new B.TaskList { Descript="Front desk" });
			long taskListNum=Crud.TaskListCrud.Insert(new B.TaskList { Descript="Calls",Parent=taskListParent });
			long taskNum=Crud.TaskCrud.Insert(new B.Task { TaskListNum=taskListNum,KeyNum=Anna.PatNum,ObjectType=B.TaskObjectType.Patient,Descript="Sample task",TaskStatus=B.TaskStatusEnum.New,UserNum=_userNum,
				DateTimeEntry=DateDone.AddHours(11) });
			Crud.TaskNoteCrud.Insert(new B.TaskNote { TaskNum=taskNum,UserNum=_userNum,DateTimeNote=DateDone.AddHours(11.5),Note="Sample note of a task" });
			Crud.TaskAttachmentCrud.Insert(new B.TaskAttachment { TaskNum=taskNum,Description="Sample",TextValue="Sample" });
			long taskNumDue=Crud.TaskCrud.Insert(new B.Task { TaskListNum=taskListNum,KeyNum=AptNumPlanned,ObjectType=B.TaskObjectType.Appointment,Descript="Sample task of a visit",TaskStatus=B.TaskStatusEnum.Done,
				UserNum=_userNum,DateTimeEntry=DateDone.AddHours(11),DateTask=DateDone.AddDays(2) });
			B.DataCore.NonQ("UPDATE task SET DateTimeEntry="+B.POut.DateT(DateDone.AddHours(11))+" WHERE TaskNum IN("+taskNum+","+taskNumDue+")");
			Crud.EmailMessageCrud.Insert(new B.EmailMessage { PatNum=Anna.PatNum,MsgDateTime=DateDone.AddHours(16),Subject="Sample subject",BodyText="Sample body",ToAddress="anna@example.com",FromAddress="office@example.com",
				SentOrReceived=B.EmailSentOrReceived.Sent,UserNum=_userNum });
			SheetNum=AddSheet(Anna,"Sample consent",false,"sample","");
			AddSheet(Anna,"Sample deleted form",true);
			AddSheet(Clone,"Sample form of the clone",false,"sample");
			long eFormNum=Crud.EFormCrud.Insert(new B.EForm { PatNum=Anna.PatNum,Description="Sample history",DateTimeShown=DateDone.AddHours(8.5),FormType=B.EnumEFormType.PatientForm });
			Crud.EFormFieldCrud.Insert(new B.EFormField { EFormNum=eFormNum,PatNum=Anna.PatNum,FieldType=B.EnumEFormFieldType.SigBox,ValueString="sample" });
			B.Def defImageCat=B.Defs.GetDefsForCategory(B.DefCat.ImageCats,true)[0];
			defImageCat.ItemValue+="X";//one that the Chart shows
			Crud.DefCrud.Update(defImageCat);
			B.Defs.RefreshCache();
			long imageCat=defImageCat.DefNum;
			long docNum=Crud.DocumentCrud.Insert(new B.Document { PatNum=Anna.PatNum,DocCategory=imageCat,FileName="letter.docx",Description="Sample letter",DateCreated=DateDone.AddHours(17),ProvNum=_provNum,UserNum=_userNum });
			B.DataCore.NonQ("UPDATE document SET ChartLetterStatus="+(int)B.EnumChartLetterStatus.Current+",Signature='sample' WHERE DocNum="+docNum);
		}

		private long AddSheet(B.Patient patient,string description,bool isDeleted,params string[] arraySignatures) {
			long sheetNum=Crud.SheetCrud.Insert(new B.Sheet { PatNum=patient.PatNum,Description=description,SheetType=B.SheetTypeEnum.Consent,DateTimeSheet=DateDone.AddHours(8.25),IsDeleted=isDeleted,FontName="Segoe UI",
				FontSize=9,SheetDefNum=55 });
			foreach(string signature in arraySignatures) {
				Crud.SheetFieldCrud.Insert(new B.SheetField { SheetNum=sheetNum,FieldType=B.SheetFieldType.SigBox,FieldValue=signature,FieldName="",FontName="" });
			}
			return sheetNum;
		}

		private void FillInformation() {
			Crud.ToothInitialCrud.Insert(new B.ToothInitial { PatNum=Anna.PatNum,ToothNum="17",InitialType=B.ToothInitialType.Missing });
			Crud.ToothInitialCrud.Insert(new B.ToothInitial { PatNum=Anna.PatNum,ToothNum="8",InitialType=B.ToothInitialType.ShiftM,Movement=2 });
			Crud.OrthoHardwareCrud.Insert(new B.OrthoHardware { PatNum=Anna.PatNum,DateExam=DateDone,OrthoHardwareType=B.EnumOrthoHardwareType.Bracket,ToothRange="8",Note="",
				OrthoHardwareSpecNum=Crud.OrthoHardwareSpecCrud.Insert(new B.OrthoHardwareSpec { Description="Sample bracket",OrthoHardwareType=B.EnumOrthoHardwareType.Bracket,ItemColor=Color.Gray }) });
			long orthoChartRowNum=Crud.OrthoChartRowCrud.Insert(new B.OrthoChartRow { PatNum=Anna.PatNum,DateTimeService=DateDone.AddHours(9),ProvNum=_provNum,UserNum=_userNum });
			Crud.OrthoChartCrud.Insert(new B.OrthoChart { OrthoChartRowNum=orthoChartRowNum,PatNum=Anna.PatNum,DateService=DateDone,FieldName="Upper",FieldValue="16 NiTi",ProvNum=_provNum,UserNum=_userNum });
			Crud.PatFieldCrud.Insert(new B.PatField { PatNum=Anna.PatNum,FieldName=FIELD,FieldValue="Sample school" });
			Crud.PatRestrictionCrud.Insert(new B.PatRestriction { PatNum=Anna.PatNum,PatRestrictType=B.PatRestrict.ApptSchedule });
			Crud.PayorTypeCrud.Insert(new B.PayorType { PatNum=Anna.PatNum,DateStart=new DateTime(2026,1,2),SopCode="5",Note="" });
			long referralNum=Crud.ReferralCrud.Insert(new B.Referral { LName="Referrer",FName="Rae",IsDoctor=true });
			Crud.RefAttachCrud.Insert(new B.RefAttach { PatNum=Anna.PatNum,ReferralNum=referralNum,RefDate=new DateTime(2026,2,3),RefType=B.ReferralType.RefFrom,ItemOrder=1,Note="" });
			long allergyDefNum=Crud.AllergyDefCrud.Insert(new B.AllergyDef { Description="Samplicillin" });
			Crud.AllergyCrud.Insert(new B.Allergy { PatNum=Anna.PatNum,AllergyDefNum=allergyDefNum,Reaction="Rash",StatusIsActive=true });
			Crud.AllergyCrud.Insert(new B.Allergy { PatNum=Anna.PatNum,AllergyDefNum=allergyDefNum+100,Reaction="Unknown",StatusIsActive=true });
			long diseaseDefNum=Crud.DiseaseDefCrud.Insert(new B.DiseaseDef { DiseaseName="Sample condition" });
			Crud.DiseaseCrud.Insert(new B.Disease { PatNum=Anna.PatNum,DiseaseDefNum=diseaseDefNum,PatNote="Since childhood",ProbStatus=B.ProblemStatus.Active });
			long medicationNum=Crud.MedicationCrud.Insert(new B.Medication { MedName="Samplolol" });
			B.DataCore.NonQ("UPDATE medication SET GenericNum=MedicationNum WHERE MedicationNum="+medicationNum);
			Crud.MedicationPatCrud.Insert(new B.MedicationPat { PatNum=Anna.PatNum,MedicationNum=medicationNum,PatNote="Once a day" });
			Crud.MedicationPatCrud.Insert(new B.MedicationPat { PatNum=Anna.PatNum,MedDescript="Sample drops",PatNote="" });
			Crud.EhrMeasureEventCrud.Insert(new B.EhrMeasureEvent { PatNum=Anna.PatNum,EventType=B.EhrMeasureEventType.TobaccoUseAssessed,DateTEvent=DateDone,MoreInfo="Sample",CodeValueResult="266919005",CodeSystemResult="SNOMEDCT" });
			B.DataCore.NonQ("INSERT INTO snomed (SnomedCode,Description) VALUES ('266919005','Never smoked')");
			AddInsurance(1,"Fictional Dental");
			AddInsurance(2,"Sample Mutual");
			Crud.PopupCrud.Insert(new B.Popup { PatNum=Anna.PatNum,Description="Sample pop-up",PopupLevel=B.EnumPopupLevel.Patient,DateTimeEntry=new DateTime(2026,1,2) });
			Crud.ProcButtonQuickCrud.Insert(new B.ProcButtonQuick { Description="Exam",CodeValue="D0120",Surf="",YPos=0,ItemOrder=0 });
			Crud.TreatPlanCrud.Insert(new B.TreatPlan { PatNum=Anna.PatNum,Heading="Active Treatment Plan",Note="Sample plan note",TPStatus=B.TreatPlanStatus.Active });
		}

		private void AddInsurance(byte ordinal,string carrierName) {
			long carrierNum=Crud.CarrierCrud.Insert(new B.Carrier { CarrierName=carrierName,Phone="(555)555-0142" });
			long planNum=Crud.InsPlanCrud.Insert(new B.InsPlan { CarrierNum=carrierNum,GroupName="Example Group",GroupNum="G"+ordinal });
			long insSubNum=Crud.InsSubCrud.Insert(new B.InsSub { PlanNum=planNum,Subscriber=Anna.PatNum,SubscriberID="SUB"+ordinal });
			Crud.PatPlanCrud.Insert(new B.PatPlan { PatNum=Anna.PatNum,Ordinal=ordinal,InsSubNum=insSubNum,Relationship=B.Relat.Self });
			Crud.BenefitCrud.Insert(new B.Benefit { PlanNum=planNum,BenefitType=B.InsBenefitType.Limitations,Percent=-1,MonetaryAmt=1500,TimePeriod=B.BenefitTimePeriod.CalendarYear,CoverageLevel=B.BenefitCoverageLevel.Individual });
		}
		#endregion Filling

		#region The answer
		private static List<DataRow> Read(string command) {
			return B.DataCore.GetTable(command).Rows.Cast<DataRow>().ToList();
		}

		private static long? Num(object value) {
			long num=B.PIn.Long(value.ToString());
			return num==0 ? (long?)null : num;
		}

		private static bool? Flag(bool isTrue) => isTrue ? true : (bool?)null;

		private static DateOnly? Day(DateTime date) => date.Year<1880 ? (DateOnly?)null : DateOnly.FromDateTime(date);

		private static DateTime When(object value) => B.PIn.DateT(value.ToString());

		private static JsonObject ToJson<T>(T row) where T:B.TableBase => ApiRowValues.ToJson(ApiRowTables.Get<T>(),row);

		private static JsonArray ToArray<T>(IEnumerable<T> listRows) where T:B.TableBase => ScreenPractice.ToArray(listRows.Select(ToJson));

		private static JsonArray ToFacts(IEnumerable<object> listFacts) => ScreenPractice.ToArray(listFacts.Select(ScreenPractice.ToNode));

		private static ChartModuleRow MakeRow(string kind,object num,DateTime dateTime,object patNumRow,long patNum) {
			return new ChartModuleRow { ObjectType=kind,ObjectNum=B.PIn.Long(num.ToString()),Date=Day(dateTime),Time=dateTime.TimeOfDay==TimeSpan.Zero ? null : dateTime.ToString("HH:mm:ss",CultureInfo.InvariantCulture),
				PatNum=Num(patNumRow)==patNum ? null : Num(patNumRow) };
		}

		private static List<ChartModuleRow> ReadProcs(long patNum,bool isAudit) {
			List<ChartModuleRow> listRows=new List<ChartModuleRow>();
			HashSet<long> setLingual=Read("SELECT ProcNum FROM proclingualclassv").Select(x => Num(x[0])!.Value).ToHashSet();
			foreach(B.Procedure procedure in Crud.ProcedureCrud.SelectMany("SELECT * FROM procedurelog WHERE PatNum="+patNum+(isAudit ? "" : " AND (ProcStatus<>6 OR IsLocked=1)")+" ORDER BY ProcDate,ProcNum")) {
				ChartModuleRow row=MakeRow("Procedure",procedure.ProcNum,procedure.ProcDate.Date+procedure.ProcTime,patNum,patNum);
				row.ProvNum=Num(procedure.ProvNum);
				row.ClinicNum=Num(procedure.ClinicNum);
				B.Appointment? appointment=procedure.AptNum==0 ? null : Crud.AppointmentCrud.SelectOne(procedure.AptNum);
				List<B.ProcNote> listNotes=Crud.ProcNoteCrud.SelectMany("SELECT * FROM procnote WHERE ProcNum="+procedure.ProcNum+" ORDER BY EntryDateTime DESC,ProcNoteNum DESC");
				List<DataRow> listClaimProcs=Read("SELECT ClaimNum,Status FROM claimproc WHERE ClaimNum<>0 AND ProcNum="+procedure.ProcNum);
				List<long> listPreauths=listClaimProcs.Where(x => Num(x["Status"])==(int)B.ClaimProcStatus.Preauth).Select(x => Num(x["ClaimNum"])!.Value).ToList();
				B.ProcMultiVisit? procMultiVisit=Crud.ProcMultiVisitCrud.SelectMany("SELECT * FROM procmultivisit WHERE ProcNum="+procedure.ProcNum).FirstOrDefault();
				List<long> listGroup=Read("SELECT ProcNum FROM procgroupitem WHERE GroupNum="+procedure.ProcNum).Select(x => Num(x[0])!.Value).ToList();
				bool isDeletable=!procedure.ProcStatus.In(B.ProcStat.C,B.ProcStat.EC,B.ProcStat.EO,B.ProcStat.D) && !procedure.IsLocked;
				row.Procedure=new ChartModuleProcedure { ETag=isDeletable ? "\"procedure"+procedure.ProcNum+"\"" : null,CodeNum=procedure.CodeNum,ProcStatus=procedure.ProcStatus.ToString(),Surf=procedure.Surf=="" ? null : procedure.Surf,ToothNum=procedure.ToothNum=="" ? null : procedure.ToothNum,
					ToothRange=procedure.ToothRange=="" ? null : procedure.ToothRange,ProcFee=procedure.ProcFee==0 ? (decimal?)null : (decimal)procedure.ProcFee,UnitQty=procedure.UnitQty,
					BaseUnits=procedure.BaseUnits==0 ? (int?)null : procedure.BaseUnits,Priority=Num(procedure.Priority),Dx=Num(procedure.Dx),Prognosis=Num(procedure.Prognosis),DateTP=Day(procedure.DateTP),
					DateEntryC=Day(procedure.DateEntryC),ProcNumLab=Num(procedure.ProcNumLab),AptNum=Num(procedure.AptNum),PlannedAptNum=Num(procedure.PlannedAptNum),
					AptDateTime=appointment!=null && appointment.AptStatus.In(B.ApptStatus.Scheduled,B.ApptStatus.Broken,B.ApptStatus.Complete) ? PracticeClock.ToApi(appointment.AptDateTime) : null,
					IsLocked=Flag(procedure.IsLocked),HideGraphics=Flag(procedure.HideGraphics),IsLingualClassV=Flag(setLingual.Contains(procedure.ProcNum)),
					Notes=listNotes.Count==0 ? null : listNotes.Take(isAudit ? int.MaxValue : 1).Select(x => new ChartModuleProcNote { ProcNoteNum=x.ProcNoteNum,EntryDateTime=PracticeClock.ToApi(x.EntryDateTime),
						UserNum=Num(x.UserNum),Note=x.Note,IsSigned=Flag(x.Signature!=""),UserNum2=Num(x.UserNum2),IsSigned2=Flag(x.Signature2!="") }).ToList(),
					GroupProcNums=listGroup.Count==0 ? null : listGroup,
					HasPaySplits=Flag(Read("SELECT 1 FROM paysplit WHERE ProcNum="+procedure.ProcNum).Count>0),HasAdjustments=Flag(Read("SELECT 1 FROM adjustment WHERE ProcNum="+procedure.ProcNum).Count>0),
					IsOnClaim=Flag(listClaimProcs.Count>listPreauths.Count),PreauthClaimNums=listPreauths.Count==0 ? null : listPreauths,
					MultiVisit=procMultiVisit==null ? null : new ProcedureMultiVisit { GroupProcMultiVisitNum=procMultiVisit.GroupProcMultiVisitNum,IsInProcess=procMultiVisit.IsInProcess } };
				listRows.Add(row);
			}
			return listRows;
		}

		private static string? GetSigned(long table,string fieldTable,string key,string column,int fieldType) {
			List<DataRow> listFields=Read("SELECT "+column+" FROM "+fieldTable+" WHERE "+key+"="+table+" AND FieldType="+fieldType);
			int count=listFields.Count(x => x[0].ToString()!="");
			return count==0 ? null : count==listFields.Count ? "Yes" : "Partly";
		}

		///<summary>As the API sends them, except that they are in no order between their kinds.</summary>
		private JsonArray ReadProgNotes(B.Patient patient,bool isAudit,bool isSuperFamily) {
			long patNum=patient.PatNum;
			List<ChartModuleRow> listRows=ReadProcs(patNum,isAudit);
			string family="SELECT PatNum FROM patient WHERE Guarantor="+patient.Guarantor;
			foreach(DataRow x in Read("SELECT * FROM appointment WHERE PatNum="+patNum+" ORDER BY AptDateTime,AptNum")) {
				ChartModuleRow row=MakeRow("Appointment",x["AptNum"],When(x["AptDateTime"]),patNum,patNum);
				row.Note=x["Note"].ToString();
				row.Appointment=new ChartModuleRowAppointment { AptStatus=((B.ApptStatus)Num(x["AptStatus"])!.Value).ToString(),NextAptNum=Num(x["NextAptNum"]),Pattern=x["Pattern"].ToString(),ProcDescript=x["ProcDescript"].ToString() };
				listRows.Add(row);
			}
			foreach(DataRow x in Read("SELECT * FROM commlog WHERE PatNum IN("+family+(isSuperFamily ? " OR (SuperFamily>0 AND SuperFamily="+patient.SuperFamily+")" : "")+") ORDER BY CommDateTime,CommlogNum")) {
				ChartModuleRow row=MakeRow("Commlog",x["CommlogNum"],When(x["CommDateTime"]),x["PatNum"],patNum);
				row.Note=x["Note"].ToString();
				row.UserNum=Num(x["UserNum"]);
				row.Signed=x["Signature"].ToString()=="" ? null : "Yes";
				row.Commlog=new ChartModuleRowCommlog { CommType=Num(x["CommType"]),DateTimeEnd=PracticeClock.ToApi(When(x["DateTimeEnd"])) };
				listRows.Add(row);
			}
			foreach(DataRow x in Read("SELECT * FROM formpat WHERE PatNum="+patNum)) {
				listRows.Add(MakeRow("Questionnaire",x["FormPatNum"],When(x["FormDateTime"]),patNum,patNum));
			}
			foreach(DataRow x in Read("SELECT * FROM rxpat WHERE PatNum="+patNum)) {
				ChartModuleRow row=MakeRow("Rx",x["RxNum"],When(x["RxDate"]),patNum,patNum);
				row.Note=x["Notes"].ToString();
				row.ProvNum=Num(x["ProvNum"]);
				row.UserNum=Num(x["UserNum"]);
				row.Rx=new ChartModuleRowRx { Drug=x["Drug"].ToString(),Disp=x["Disp"].ToString(),RxType=((B.RxTypes)B.PIn.Long(x["RxType"].ToString())).ToString() };
				listRows.Add(row);
			}
			foreach(DataRow x in Read("SELECT labcase.*,Description,Phone FROM labcase LEFT JOIN laboratory ON laboratory.LaboratoryNum=labcase.LaboratoryNum WHERE PatNum="+patNum+" ORDER BY DateTimeCreated")) {
				ChartModuleRow row=MakeRow("LabCase",x["LabCaseNum"],When(x["DateTimeCreated"]),patNum,patNum);
				row.Note=x["Instructions"].ToString();
				row.LabCase=new ChartModuleRowLabCase { LaboratoryNum=Num(x["LaboratoryNum"])??0,LaboratoryName=x["Description"].ToString()!,LaboratoryPhone=x["Phone"].ToString(),DateTimeDue=PracticeClock.ToApi(When(x["DateTimeDue"])),
					DateTimeSent=PracticeClock.ToApi(When(x["DateTimeSent"])),DateTimeRecd=PracticeClock.ToApi(When(x["DateTimeRecd"])),DateTimeChecked=PracticeClock.ToApi(When(x["DateTimeChecked"])) };
				listRows.Add(row);
			}
			foreach(DataRow x in Read("SELECT task.*,COALESCE(appointment.PatNum,task.KeyNum) PatNumOf FROM task LEFT JOIN appointment ON ObjectType="+(int)B.TaskObjectType.Appointment+" AND AptNum=KeyNum "
				+"WHERE ObjectType IN("+(int)B.TaskObjectType.Patient+","+(int)B.TaskObjectType.Appointment+") HAVING PatNumOf IN("+family+") ORDER BY DateTimeEntry,TaskNum"))
			{
				DateTime dateDue=When(x["DateTask"]);
				ChartModuleRow row=MakeRow("Task",x["TaskNum"],dateDue.Year<1880 ? When(x["DateTimeEntry"]) : dateDue,x["PatNumOf"],patNum);
				row.Note=x["Descript"].ToString();
				row.UserNum=Num(x["UserNum"]);
				List<B.TaskNote> listTaskNotes=Crud.TaskNoteCrud.SelectMany("SELECT * FROM tasknote WHERE TaskNum="+x["TaskNum"]+" ORDER BY DateTimeNote");
				row.Task=new ChartModuleRowTask { TaskStatus=((B.TaskStatusEnum)B.PIn.Long(x["TaskStatus"].ToString())).ToString(),TaskListNum=Num(x["TaskListNum"]),TaskListPath="Front desk/Calls",
					AttachmentCount=Read("SELECT 1 FROM taskattachment WHERE TaskNum="+x["TaskNum"]).Count,
					Notes=listTaskNotes.Select(y => new ChartModuleRowTaskNotesItem { TaskNoteNum=y.TaskNoteNum,UserNum=Num(y.UserNum),DateTimeNote=PracticeClock.ToApi(y.DateTimeNote),Note=y.Note }).ToList() };
				listRows.Add(row);
			}
			foreach(DataRow x in Read("SELECT * FROM emailmessage WHERE PatNum="+patNum)) {
				ChartModuleRow row=MakeRow("Email",x["EmailMessageNum"],When(x["MsgDateTime"]),patNum,patNum);
				row.Note=x["BodyText"].ToString();
				row.UserNum=Num(x["UserNum"]);
				row.Email=new ChartModuleRowEmail { SentOrReceived=((B.EmailSentOrReceived)B.PIn.Long(x["SentOrReceived"].ToString())).ToString(),Subject=x["Subject"].ToString() };
				listRows.Add(row);
			}
			string clones=string.Join(",",new[] { patNum }.Concat(patNum==Anna.PatNum ? new[] { Clone.PatNum } : patNum==Clone.PatNum ? new[] { Anna.PatNum } : new long[0]));
			foreach(DataRow x in Read("SELECT * FROM sheet WHERE PatNum IN("+clones+")"+(isAudit ? "" : " AND IsDeleted=0")+" ORDER BY DateTimeSheet,SheetNum")) {
				ChartModuleRow row=MakeRow("Sheet",x["SheetNum"],When(x["DateTimeSheet"]),x["PatNum"],patNum);
				row.Signed=GetSigned(Num(x["SheetNum"])!.Value,"sheetfield","SheetNum","FieldValue",(int)B.SheetFieldType.SigBox);
				row.Sheet=new ChartModuleRowSheet { Description=x["Description"].ToString(),DocNum=Num(x["DocNum"]),IsDeleted=Flag(x["IsDeleted"].ToString()!="0"),SheetType=((B.SheetTypeEnum)B.PIn.Long(x["SheetType"].ToString())).ToString() };
				listRows.Add(row);
			}
			foreach(DataRow x in Read("SELECT * FROM eform WHERE PatNum IN("+clones+")")) {
				ChartModuleRow row=MakeRow("EForm",x["EFormNum"],When(x["DateTimeShown"]),x["PatNum"],patNum);
				row.Signed=GetSigned(Num(x["EFormNum"])!.Value,"eformfield","EFormNum","ValueString",(int)B.EnumEFormFieldType.SigBox);
				row.EForm=new ChartModuleRowEForm { Description=x["Description"].ToString(),Status=((B.EnumEFormStatus)B.PIn.Long(x["Status"].ToString())).ToString() };
				listRows.Add(row);
			}
			foreach(DataRow x in Read("SELECT * FROM document WHERE ChartLetterStatus>0 AND PatNum="+patNum)) {
				ChartModuleRow row=MakeRow("ChartLetter",x["DocNum"],When(x["DateCreated"]),patNum,patNum);
				row.ProvNum=Num(x["ProvNum"]);
				row.UserNum=Num(x["UserNum"]);
				row.Signed=x["Signature"].ToString()=="" ? null : "Yes";
				row.ChartLetter=new ChartModuleRowChartLetter { ChartLetterStatus=((B.EnumChartLetterStatus)Num(x["ChartLetterStatus"])!.Value).ToString(),Description=x["Description"].ToString() };
				listRows.Add(row);
			}
			JsonArray jsonArray=ToFacts(listRows.OrderBy(x => x.Date??DateOnly.MinValue));
			HashSet<long> setLaboratories=Read("SELECT LaboratoryNum FROM laboratory").Select(x => Num(x[0])!.Value).ToHashSet();
			foreach(JsonObject jsonObject in jsonArray.OfType<JsonObject>()) {//both are left out otherwise
				if(jsonObject["LabCase"] is JsonObject labCase && !setLaboratories.Contains((long)labCase["LaboratoryNum"]!)) {
					labCase["IsLaboratoryGone"]=true;
				}
				if(jsonObject["Sheet"] is JsonObject sheet) {
					sheet["SheetDefNum"]=55;
				}
			}
			return jsonArray;
		}

		private JsonArray ReadPlanned(long patNum) {
			return ToFacts(Crud.AppointmentCrud.SelectMany("SELECT * FROM appointment WHERE AptStatus="+(int)B.ApptStatus.Planned+" AND PatNum="+patNum+" ORDER BY ItemOrderPlanned").Select(x => {
				B.Appointment? appointment=Crud.AppointmentCrud.SelectMany("SELECT * FROM appointment WHERE NextAptNum="+x.AptNum).FirstOrDefault();
				return (object)new ChartModulePlanned { AptNum=x.AptNum,ItemOrder=x.ItemOrderPlanned,Note=x.Note,Pattern=x.Pattern,ProcDescript=x.ProcDescript,
					Procs=Crud.ProcedureCrud.SelectMany("SELECT * FROM procedurelog WHERE PlannedAptNum="+x.AptNum).Select(y => new ChartModulePlannedProcsItem { ProcNum=y.ProcNum,ProcStatus=y.ProcStatus.ToString() }).ToList(),
					Scheduled=appointment==null ? null : new ChartModulePlannedScheduled { AptNum=appointment.AptNum,AptStatus=appointment.AptStatus.ToString(),AptDateTime=PracticeClock.ToApi(appointment.AptDateTime) } };
			}));
		}

		private JsonArray ReadInsurance(long patNum) {
			return new JsonArray(new JsonObject { ["PatNum"]=patNum,["Items"]=ScreenPractice.ToArray(Crud.PatPlanCrud.SelectMany("SELECT * FROM patplan WHERE PatNum="+patNum+" ORDER BY Ordinal").Select(x => {
				B.InsSub insSub=Crud.InsSubCrud.SelectOne(x.InsSubNum);
				B.InsPlan insPlan=Crud.InsPlanCrud.SelectOne(insSub.PlanNum);
				return new JsonObject { ["PatPlan"]=ToJson(x),["InsSub"]=ToJson(insSub),["InsPlan"]=ToJson(insPlan),["Carrier"]=ToJson(Crud.CarrierCrud.SelectOne(insPlan.CarrierNum)),["Employer"]=null,["Subscriber"]=null };
			})) });
		}

		private PatientMemberFacts MakeFacts(B.Patient patient) {
			DateTime today=DateTime.Today;
			int months=(today.Year-patient.Birthdate.Year)*12+today.Month-patient.Birthdate.Month-(today.Day<patient.Birthdate.Day ? 1 : 0);
			return new PatientMemberFacts { PatNum=patient.PatNum,AgeYears=months/12,AgeMonths=months%12,IsMerged=false,Specialty=null };
		}

		///<summary>With every part. As the database has it now, while the program still reads it there.</summary>
		///<summary>As the service sends it, for this patient.</summary>
		public JsonObject GetAnswer(long patNum,bool isAudit,bool isSuperFamily) {
			return JsonNode.Parse(MakeAnswer(patNum,isAudit,isSuperFamily).ToJsonString())!.AsObject();
		}

		private JsonObject MakeAnswer(long patNum,bool isAudit,bool isSuperFamily) {
			B.Patient patient=Crud.PatientCrud.SelectOne(patNum);
			List<B.Patient> listMembers=Crud.PatientCrud.SelectMany("SELECT * FROM patient WHERE Guarantor="+patient.Guarantor+" ORDER BY Guarantor<>PatNum,Birthdate");
			string ofPatient=" WHERE PatNum="+patNum;
			List<B.PatPlan> listPatPlans=Crud.PatPlanCrud.SelectMany("SELECT * FROM patplan"+ofPatient);
			DateTime dateDischarge=When(Read("SELECT DischargeDate FROM ehrpatient"+ofPatient)[0][0]);
			long? specialty=Read("SELECT DefNum FROM deflink WHERE LinkType="+(int)B.DefLinkType.Patient+" AND FKey="+patNum).Select(x => Num(x[0])).FirstOrDefault();
			B.PayorType? payorType=Crud.PayorTypeCrud.SelectMany("SELECT * FROM payortype"+ofPatient+" ORDER BY DateStart DESC").FirstOrDefault();
			return new JsonObject {
				["PatNum"]=patNum,["Covers"]=new JsonObject { ["PatNums"]=new JsonArray(listMembers.Select(x => (JsonNode)x.PatNum).ToArray()) },["ETags"]=new JsonArray(),
				["Family"]=new JsonObject { ["Guarantor"]=patient.Guarantor,["SuperFamily"]=null,["Members"]=ToArray(listMembers) },
				["MemberFacts"]=ToFacts(listMembers.Select(MakeFacts)),
				["OtherPatients"]=ToFacts(All.Where(x => listMembers.TrueForAll(y => y.PatNum!=x.PatNum)).Select(x => new PatientNames { PatNum=x.PatNum,LName=x.LName,FName=x.FName,MiddleI=x.MiddleI??"",Preferred=x.Preferred??"" })),
				["ProgressNotes"]=ReadProgNotes(patient,isAudit,isSuperFamily),["NotesNext"]=null,
				["ToothInitials"]=ToArray(Crud.ToothInitialCrud.SelectMany("SELECT * FROM toothinitial"+ofPatient)),
				["PlannedAppts"]=ReadPlanned(patNum),
				["Appointments"]=ToArray(Crud.AppointmentCrud.SelectMany("SELECT * FROM appointment"+ofPatient+" ORDER BY AptDateTime")),
				["OrthoHardwares"]=ToArray(Crud.OrthoHardwareCrud.SelectMany("SELECT * FROM orthohardware"+ofPatient)),
				["OrthoChartRows"]=ToFacts(Crud.OrthoChartRowCrud.SelectMany("SELECT * FROM orthochartrow"+ofPatient).Select(x => new ChartModuleOrthoChartRowsItem { OrthoChartRowNum=x.OrthoChartRowNum,PatNum=x.PatNum,
					DateTimeService=PracticeClock.ToApi(x.DateTimeService),ProvNum=x.ProvNum,UserNum=x.UserNum,Signature=x.Signature,Cells=Crud.OrthoChartCrud.SelectMany("SELECT * FROM orthochart WHERE OrthoChartRowNum="+x.OrthoChartRowNum)
						.Select(y => new ApiOrthoChart { OrthoChartNum=y.OrthoChartNum,OrthoChartRowNum=y.OrthoChartRowNum,PatNum=y.PatNum,DateService=Day(y.DateService),FieldName=y.FieldName,FieldValue=y.FieldValue,
							ProvNum=y.ProvNum,UserNum=y.UserNum }).ToList() })),
				["PatientNote"]=ToJson(Crud.PatientNoteCrud.SelectOne(patNum)),
				["Insurance"]=ReadInsurance(patNum),["HasInvalidPatPlans"]=false,["InvalidPatPlans"]=new JsonArray(),
				["Benefits"]=ToArray(listPatPlans.SelectMany(x => Crud.BenefitCrud.SelectMany("SELECT * FROM benefit WHERE PlanNum=(SELECT PlanNum FROM inssub WHERE InsSubNum="+x.InsSubNum+")"))),
				["PatFields"]=ToArray(Crud.PatFieldCrud.SelectMany("SELECT * FROM patfield"+ofPatient)),
				["PatRestrictions"]=ToArray(Crud.PatRestrictionCrud.SelectMany("SELECT * FROM patrestriction"+ofPatient)),
				["RefAttaches"]=ToArray(Crud.RefAttachCrud.SelectMany("SELECT * FROM refattach"+ofPatient)),
				["PayorType"]=payorType==null ? null : ToJson(payorType),
				["DischargeDate"]=dateDischarge.Year<1880 ? null : JsonValue.Create(dateDischarge.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture)),
				["PopUps"]=ToArray(Crud.PopupCrud.SelectMany("SELECT * FROM popup"+ofPatient)),
				["Specialty"]=specialty==null ? null : JsonValue.Create(specialty.Value),
				["TobaccoUses"]=ToFacts(Crud.EhrMeasureEventCrud.SelectMany("SELECT * FROM ehrmeasureevent"+ofPatient).Select(x => new ChartModuleTobaccoUsesItem { EhrMeasureEventNum=x.EhrMeasureEventNum,
					DateTEvent=PracticeClock.ToApi(x.DateTEvent),Description="Never smoked",MoreInfo=x.MoreInfo })),
				["BrokenAppts"]=Read("SELECT 1 FROM procedurelog"+ofPatient+" AND ProcStatus<>"+(int)B.ProcStat.D+" AND CodeNum="+_dictCodeNums["D9986"]).Count,
				["Allergies"]=ToFacts(Crud.AllergyCrud.SelectMany("SELECT * FROM allergy"+ofPatient).Select(x => new ChartModuleAllergiesItem { AllergyNum=x.AllergyNum,AllergyDefNum=x.AllergyDefNum,Reaction=x.Reaction,
					Description=Read("SELECT Description FROM allergydef WHERE AllergyDefNum="+x.AllergyDefNum).FirstOrDefault()?[0].ToString() })),
				["Problems"]=ToFacts(Crud.DiseaseCrud.SelectMany("SELECT * FROM disease"+ofPatient).Select(x => new ChartModuleProblemsItem { DiseaseNum=x.DiseaseNum,DiseaseDefNum=x.DiseaseDefNum,PatNote=x.PatNote })),
				["Medications"]=ToFacts(Crud.MedicationPatCrud.SelectMany("SELECT * FROM medicationpat"+ofPatient).Select(x => new ChartModuleMedicationsItem { MedicationPatNum=x.MedicationPatNum,
					MedicationNum=Num(x.MedicationNum),MedDescript=x.MedDescript,PatNote=x.PatNote })),
				["TreatPlans"]=ToFacts(Crud.TreatPlanCrud.SelectMany("SELECT * FROM treatplan"+ofPatient+" AND TPStatus<>"+(int)B.TreatPlanStatus.Saved+" ORDER BY TPStatus<>"+(int)B.TreatPlanStatus.Active)
					.Select(x => new ChartModuleTreatPlansItem { TreatPlanNum=x.TreatPlanNum,Heading=x.Heading,Note=x.Note,TPStatus=x.TPStatus.ToString(),
						Rows=Crud.TreatPlanAttachCrud.SelectMany("SELECT * FROM treatplanattach WHERE TreatPlanNum="+x.TreatPlanNum).Select(y => new TreatPlanRowBrief { ProcNum=y.ProcNum,Priority=Num(y.Priority) }).ToList() })),
				["Images"]=ToFacts(Crud.DocumentCrud.SelectMany("SELECT * FROM document"+ofPatient+" ORDER BY DateCreated").Select(x => new ChartModuleImagesItem { DocNum=x.DocNum,DocCategory=x.DocCategory,FileName=x.FileName,
					Description=x.Description,DateCreated=PracticeClock.ToApi(x.DateCreated),ImgType=x.ImgType.ToString() })),
				["ProcButtonQuicks"]=ToArray(Crud.ProcButtonQuickCrud.SelectMany("SELECT * FROM procbuttonquick ORDER BY YPos,ItemOrder")),
				["BeforeAndAfter"]=new JsonArray(),//nothing is shared with these patients
			};
		}
		#endregion The answer
	}

	///<summary>getChartModule for the patients of ChartDb, with answers that were made while the program still read the database.</summary>
	internal sealed class ChartPractice:ScreenPractice {
		public const string PATH="/api/v1/chartmodules/";
		private static readonly Dictionary<string,string[]> _dictMembers=new Dictionary<string,string[]> {
			["ProgressNotes"]=new[] { "ProgressNotes","NotesNext" },["ToothChart"]=new[] { "ToothInitials" },["Ortho"]=new[] { "OrthoHardwares" },["OrthoChart"]=new[] { "OrthoChartRows" },
			["Insurance"]=new[] { "Insurance","HasInvalidPatPlans","InvalidPatPlans" },["Referrals"]=new[] { "RefAttaches" },["Discharge"]=new[] { "DischargeDate" },["Tobacco"]=new[] { "TobaccoUses" },
			["Buttons"]=new[] { "ProcButtonQuicks" },
		};
		private static readonly string[] _arrayAlways=new[] { "PatNum","Covers","ETags","Family","MemberFacts","OtherPatients" };
		public readonly Dictionary<(long,bool,bool),JsonObject> DictAnswers=new Dictionary<(long,bool,bool),JsonObject>();
		///<summary>The first answer has the rows from this day on. Null: all.</summary>
		public DateOnly? DateFirst;
		///<summary>Of the older rows; null while they are answered.</summary>
		public volatile bool IsOlderDown;
		public volatile ManualResetEventSlim? HoldOlder;

		public ChartPractice(FakeApiServer fakeApiServer):base(fakeApiServer) {
		}

		public void Read(ChartDb chartDb) {
			foreach(B.Patient patient in chartDb.All) {
				foreach(bool isAudit in new[] { false,true }) {
					foreach(bool isSuperFamily in new[] { false,true }) {
						DictAnswers[(patient.PatNum,isAudit,isSuperFamily)]=chartDb.GetAnswer(patient.PatNum,isAudit,isSuperFamily);
					}
				}
			}
		}

		///<summary>With every part, and nothing in them. Without a database.</summary>
		public static JsonObject MakeEmpty(long patNum) {
			JsonObject jsonObject=new JsonObject { ["PatNum"]=patNum,["Covers"]=new JsonObject { ["PatNums"]=new JsonArray(patNum) },["Family"]=new JsonObject { ["Guarantor"]=patNum,["SuperFamily"]=null,
				["Members"]=new JsonArray(ApiRowValues.ToJson(ApiRowTables.Get<B.Patient>(),PatientsKit.MakePatient(patNum))) },["MemberFacts"]=new JsonArray(ToNode(new PatientMemberFacts { PatNum=patNum })),
				["PatientNote"]=ApiRowValues.ToJson(ApiRowTables.Get<B.PatientNote>(),new B.PatientNote { PatNum=patNum }),["HasInvalidPatPlans"]=false,["BrokenAppts"]=0 };
			foreach(string member in new[] { "NotesNext","PayorType","DischargeDate","Specialty" }) {
				jsonObject[member]=null;
			}
			foreach(string member in new[] { "ETags","OtherPatients","ProgressNotes","ToothInitials","PlannedAppts","Appointments","OrthoHardwares","Insurance","InvalidPatPlans","Benefits","PatFields",
				"PatRestrictions","RefAttaches","PopUps","TobaccoUses","Allergies","Problems","Medications","TreatPlans","ProcButtonQuicks","BeforeAndAfter" })
			{
				jsonObject[member]=new JsonArray();
			}
			return jsonObject;
		}

		///<summary>In every answer about the patient.</summary>
		public void Edit(long patNum,Action<JsonObject> action) {
			lock(DictAnswers) {
				foreach(JsonObject jsonObject in DictAnswers.Where(x => x.Key.Item1==patNum).Select(x => x.Value)) {
					action(jsonObject);
				}
			}
			Change();
		}

		protected override bool IsOfScreen(string path) {
			return path.StartsWith(PATH,StringComparison.Ordinal);
		}

		protected override JsonObject? Make(string path,Dictionary<string,string> dictQuery,JsonObject? jsonObjectSaved) {
			long patNum=long.Parse(path=="" ? dictQuery["PatNum"] : path.Substring(PATH.Length),CultureInfo.InvariantCulture);
			JsonObject jsonObject;
			lock(DictAnswers) {
				if(!DictAnswers.TryGetValue((patNum,dictQuery.ContainsKey("Audit"),dictQuery.ContainsKey("SuperFamilyCommlogs")),out JsonObject? jsonObjectWhole)) {
					return null;
				}
				jsonObject=jsonObjectWhole.DeepClone().AsObject();
			}
			HashSet<string> setMembers=_arrayAlways.Concat(dictQuery["Parts"].Split(',').SelectMany(x => _dictMembers.TryGetValue(x,out string[]? arrayMembers) ? arrayMembers : new[] { x })).ToHashSet();
			foreach(string member in jsonObject.Select(x => x.Key).Where(x => !setMembers.Contains(x)).ToList()) {
				jsonObject.Remove(member);
			}
			if(DateFirst!=null) {
				return dictQuery.TryGetValue("NotesBefore",out string? before) ? MakeOlder(jsonObject,before) : MakeNewer(jsonObject);
			}
			return jsonObject;
		}

		private static string GetDay(JsonNode? jsonNode) => (string?)jsonNode?["Date"]??"";

		private JsonObject MakeNewer(JsonObject jsonObject) {
			string first=DateFirst!.Value.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);
			JsonArray jsonArray=jsonObject["ProgressNotes"]!.AsArray();
			foreach(JsonNode? row in jsonArray.Where(x => string.CompareOrdinal(GetDay(x),first)<0).ToList()) {
				if(row!["Procedure"] is JsonObject procedure) {//always all of them
					if(procedure["Notes"]!=null) {
						procedure["Notes"]=null;
						procedure["IsNoteLeftOut"]=true;
					}
					continue;
				}
				jsonArray.Remove(row);
			}
			jsonObject["NotesNext"]=first;
			return jsonObject;
		}

		private JsonObject? MakeOlder(JsonObject jsonObject,string before) {
			HoldOlder?.Wait(TimeSpan.FromSeconds(20));
			if(IsOlderDown) {
				throw new InvalidOperationException("Not now.");
			}
			JsonArray jsonArray=jsonObject["ProgressNotes"]!.AsArray();
			JsonArray jsonArrayNotes=new JsonArray();
			foreach(JsonNode? row in jsonArray.ToList()) {
				bool isOlder=string.CompareOrdinal(GetDay(row),before)<0;
				if(isOlder && row!["Procedure"]?["Notes"]!=null) {
					jsonArrayNotes.Add(new JsonObject { ["ProcNum"]=(long)row["ObjectNum"]!,["Notes"]=row["Procedure"]!["Notes"]!.DeepClone() });
				}
				if(!isOlder || row!["Procedure"]!=null) {
					jsonArray.Remove(row);
				}
			}
			jsonObject["ProcNotes"]=jsonArrayNotes;
			return jsonObject;
		}
	}
}
