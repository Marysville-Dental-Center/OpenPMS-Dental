// The patients and family area (docs/specs/api-patients.md; port note MA-ROUTE-PAT): what belongs to patients beside the family (PatientsActions).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.PatientsArea;
using UnitTestsCore;
using UnitTestsWeb;
using static ApiTrialTests.WindowParts;

namespace ApiTrialTests.Actions {
	///<summary>What belongs to patients beside the family: employers, referrals, reactivations, payor types, races, statuses, and the tools for many patients at once.</summary>
	public static class PatientsListsActions {
		private const string FIELD_PRE_APPROVAL="Example Pre-Approval Amount";
		private const string FIELD_CREDIT="Example Available Credit";
		private static readonly DateTime _dateOfVisit=DateTime.Today.AddDays(-30);

		public static readonly TrialAction[] Actions=new[] {
			#region Employers and referrals
			new TrialAction("An employer is typed in an insurance plan",x => { },x => x.SayKey("The employer","employer",Employers.GetEmployerNum("Synthetic Tools"))),
			new TrialAction("An employer that is there is typed in an insurance plan",ArrangeEmployer,x => x.SayKey("The employer","employer",Employers.GetEmployerNum("Example Bakery"))) { ChangesNothing="the employer is there, only its number is asked for" },
			new TrialAction("An employer is added in the list of employers",x => { },x => {
				Employer employer=new Employer { EmpName="Example Hardware",Address="200 Sample Ave",City="Salem",State="OR",Zip="97301",Phone="(503)555-0161" };
				Employers.Insert(employer);
				Employers.MakeLog(employer);
				x.SayKey("The employer","employer",employer.EmployerNum);
				DataValid.SetInvalid(InvalidType.Employers);//as the list when it is closed
			}),
			new TrialAction("An employer's name is changed",ArrangeEmployer,x => {
				Employer employerOld=Employers.GetEmployer(x.Keys["employer"]);
				Employer employer=employerOld.Copy();
				employer.EmpName="Example Bakery and Cafe";
				Employers.Update(employer,employerOld);
				DataValid.SetInvalid(InvalidType.Employers);//the list of employers does, when it is closed; so do the next two
			}),
			new TrialAction("An employer is deleted",ArrangeEmployer,x => {
				Employers.Delete(Employers.GetEmployer(x.Keys["employer"]));
				DataValid.SetInvalid(InvalidType.Employers);
			}),
			new TrialAction("Two employers are combined",x => {
				ArrangeEmployer(x);
				x.Keys["second"]=AddEmployer("Example Bakery Inc.");
				Patient patientOld=GetPatient(x);
				Patient patient=patientOld.Copy();
				patient.EmployerNum=x.Keys["second"];
				Patients.Update(patient,patientOld);
			},x => {
				Employers.Combine(new List<long> { x.Keys["employer"],x.Keys["second"] });
				DataValid.SetInvalid(InvalidType.Employers);
			}),
			new TrialAction("A referral source is added",x => { },x => {
				Referral referral=new Referral { LName="Sample",FName="Casey",NotPerson=false,Telephone="5035550150",Note="Sends families." };
				Referrals.Save(referral,null,new List<long>(),new List<long>(),new List<Commlog>(),false,() => true);
				x.SayKey("The referral","referral",referral.ReferralNum);
			}) { Permission=EnumPermType.ReferralAdd },
			new TrialAction("A referral source is changed",ArrangeReferral,x => {
				Referral referralOld=Referrals.GetReferral(x.Keys["referral"]);
				Referral referral=referralOld.Copy();
				referral.Note="Sends families from the school.";
				referral.IsPreferred=true;
				Referrals.Save(referral,referralOld,null,new List<long>(),new List<Commlog>(),false,() => true);
			}) { Permission=EnumPermType.ReferralEdit },
			new TrialAction("A referral source is deleted",ArrangeReferral,x => Referrals.DeleteWithCommlogs(Referrals.GetReferral(x.Keys["referral"]))) {
				Permission=EnumPermType.ReferralEdit },
			new TrialAction("Two referral sources are merged",x => {
				ArrangeReferral(x);
				x.Keys["second"]=ReferralT.CreateReferralWithoutRefAttach(0,fName:"C.",lName:"Sample").ReferralNum;
				Attach(x,"second",0);
			},x => {
				string logText="Referral Merge from "+Referrals.GetNameLF(x.Keys["second"])+" to "+Referrals.GetNameLF(x.Keys["referral"])+"\r\nPatients attached to this referral: "
					+Referrals.CountReferralAttach(x.Keys["second"]);
				x.Say("Merged",Referrals.MergeReferrals(x.Keys["referral"],x.Keys["second"]));
				if(PatientCalls.IsDirect()) {//as Merge Referrals; the API writes the line itself
					SecurityLogs.MakeLogEntry(EnumPermType.ReferralMerge,0,logText);
				}
			}) { User=TrialUser.Administrator,Permission=EnumPermType.ReferralMerge },
			new TrialAction("A patient's referrals trade places",x => {
				ArrangeReferral(x);
				x.Keys["second"]=ReferralT.CreateReferralWithoutRefAttach(0,fName:"Drew",lName:"Sample").ReferralNum;
				Attach(x,"referral",0);
				Attach(x,"second",1);
			},x => {
				List<RefAttach> listRefAttaches=RefAttaches.Refresh(x.Keys["patient"]).OrderBy(y => y.ItemOrder).ToList();
				x.Say("Done",RefAttaches.SwapOrder(listRefAttaches[1],listRefAttaches[0]));
			}) { Permission=EnumPermType.RefAttachAdd },
			#endregion Employers and referrals

			#region Reactivation, payor type, race, health questions
			new TrialAction("A reactivation is added",Arrange,x => {
				Reactivation reactivation=new Reactivation { PatNum=x.Keys["patient"],ReactivationNote="Call in the spring." };
				Reactivations.Insert(reactivation);
				x.SayKey("The reactivation","reactivation",reactivation.ReactivationNum);
			}) { Permission=EnumPermType.AppointmentsModule },
			new TrialAction("A reactivation is changed",ArrangeReactivation,x => {
				Reactivation reactivation=Reactivations.GetOne(x.Keys["reactivation"]);
				reactivation.DoNotContact=true;
				Reactivations.Update(reactivation);
			}) { Permission=EnumPermType.AppointmentsModule },
			new TrialAction("A reactivation is deleted",ArrangeReactivation,x => Reactivations.Delete(x.Keys["reactivation"])) { Permission=EnumPermType.AppointmentsModule },
			new TrialAction("The Reactivation list gives two patients a status",x => {
				ArrangeReactivation(x);
				x.Keys["second"]=Rows.NewPatient(fName:"Jamie").PatNum;
			},x => Reactivations.SetStatuses(new List<(long,long)> { (x.Keys["patient"],x.Keys["reactivation"]),(x.Keys["second"],0) },
				Defs.GetDefsForCategory(DefCat.RecallUnschedStatus,true).First().DefNum)) { Permission=EnumPermType.AppointmentsModule },
			new TrialAction("A payor type is added",Arrange,x => {
				PayorType payorType=new PayorType { PatNum=x.Keys["patient"],DateStart=DateTime.Today,SopCode="5",Note="Commercial" };
				PayorTypes.Insert(payorType);
				x.SayKey("The payor type","payortype",payorType.PayorTypeNum);
			}) { Permission=EnumPermType.FamilyModule },
			new TrialAction("A payor type is changed",ArrangePayorType,x => {
				PayorType payorType=PayorTypes.GetOne(x.Keys["payortype"]);
				PayorType payorTypeOld=payorType.Clone();
				payorType.Note="Until the summer";
				PayorTypes.Update(payorType,payorTypeOld);
			}) { Permission=EnumPermType.FamilyModule },
			new TrialAction("A payor type is deleted",ArrangePayorType,x => PayorTypes.Delete(x.Keys["payortype"])) { Permission=EnumPermType.FamilyModule },
			new TrialAction("The races of a patient are changed",x => {
				Arrange(x);
				PatientRaces.Reconcile(x.Keys["patient"],new List<PatientRace> { new PatientRace(x.Keys["patient"],"2106-3") });
			},x => PatientRaces.Reconcile(x.Keys["patient"],new List<PatientRace> { new PatientRace(x.Keys["patient"],"2028-9"),new PatientRace(x.Keys["patient"],"2186-5") })) { Permission=EnumPermType.PatientEdit },
			new TrialAction("A patient lets a vaccine registry know",Arrange,x => {
				EhrPatient ehrPatient=EhrPatients.Refresh(x.Keys["patient"]);
				EhrPatient ehrPatientOld=ehrPatient.Clone();
				ehrPatient.VacShareOk=YN.Yes;
				EhrPatients.Update(ehrPatient,ehrPatientOld);
			}) { Permission=EnumPermType.FamilyModule },
			new TrialAction("An answer of an old health questionnaire is changed",ArrangeQuestion,x => {
				Question question=Questions.Refresh(x.Keys["patient"]).Single();
				Question questionOld=SetupListsL.Copy(question);
				question.Answer="Yes, in the spring";
				Questions.Update(question,questionOld);
			}) { Permission=EnumPermType.ChartModule },
			new TrialAction("An old health questionnaire is deleted",ArrangeQuestion,x => FormPats.Delete(x.Keys["formpat"])) { Permission=EnumPermType.ChartModule },
			#endregion Reactivation, payor type, race, health questions

			#region The ortho chart's lock, the folder of an imaging program
			new TrialAction("The ortho chart is taken over",x => {
				Arrange(x);
				PatientNotes.Refresh(x.Keys["patient"],x.Keys["patient"]);//the open chart has made the row
			},x => x.Say("Locked by",PatientNotes.SetUserNumOrthoLocked(x.Keys["patient"],Security.CurUser.UserNum))) { Permission=EnumPermType.ChartModule },
			new TrialAction("The ortho chart is let go",x => {
				Arrange(x);
				PatientNotes.Refresh(x.Keys["patient"],x.Keys["patient"]);
				PatientNotes.SetUserNumOrthoLocked(x.Keys["patient"],Security.CurUser.UserNum);
			},x => {
				x.Say("Locked by",PatientNotes.GetUserNumOrthoLocked(x.Keys["patient"]));
				x.Say("Locked by",PatientNotes.SetUserNumOrthoLocked(x.Keys["patient"],0));
			}) { Permission=EnumPermType.ChartModule },
			new TrialAction("An imaging program names the patient's folder",x => {
				Arrange(x);
				DataCore.NonQ("UPDATE program SET Enabled=1 WHERE ProgName='"+nameof(ProgramName.TrophyEnhanced)+"'");//its button is there only then, and the service asks for it
			},x => x.Say("Folder",Patients.SetTrophyFolder(GetPatient(x),"S0001"))),
			#endregion The ortho chart's lock, the folder of an imaging program

			#region Statuses, and many patients at once
			new TrialAction("An appointment makes a prospective patient a patient",x => {
				Arrange(x);
				ChangeDirect(x,y => y.PatStatus=PatientStatus.Prospective);
			},x => Patients.SaveStatusOfAppointment(GetPatient(x),PatientStatus.Patient,PatientStatusReason.OtherAppointments)) { Permission=EnumPermType.AppointmentsModule },
			new TrialAction("A deleted patient gets an appointment",x => {
				Arrange(x);
				Patients.Delete(GetPatient(x));
			},x => x.Say("Archived",Patients.ArchiveDeletedPatient(x.Keys["patient"]))) { Permission=EnumPermType.AppointmentsModule },
			new TrialAction("The Patient Status tool makes two patients inactive",x => {
				Arrange(x);
				x.Keys["second"]=Rows.NewPatient(fName:"Jamie").PatNum;
			},x => {
				PatientStatusChangeResult patientStatusChangeResult=Patients.ChangeStatuses(new List<Patient> { GetPatient(x),Patients.GetPat(x.Keys["second"]) },PatientStatus.Inactive,
					"Patient Status Tool","Patient status changed from Patient to Inactive by the Patient Status Setter tool.");
				x.Say("Changed",patientStatusChangeResult.ListPatientsChanged.Count);
			}) { User=TrialUser.Administrator,Permission=EnumPermType.Setup },
			new TrialAction("The patients of a provider go to another one",ArrangeProviders,x => {
				Patients.ChangePrimaryProviders(x.Keys["provider"],x.Keys["second"]);
				if(PatientCalls.IsDirect()) {//as Provider Setup; the API writes the line itself
					SecurityLogs.MakeLogEntry(EnumPermType.PatPriProvEdit,0,"Primary provider changed for 1 patients from "+Providers.GetLongDesc(x.Keys["provider"])+" to "+Providers.GetLongDesc(x.Keys["second"])+".");
				}
			}) {
				User=TrialUser.Administrator,Permission=EnumPermType.Setup },
			new TrialAction("The patients of a hygienist go to another one",ArrangeProviders,x => Patients.ChangeSecondaryProviders(x.Keys["provider"],x.Keys["second"])) {
				User=TrialUser.Administrator,Permission=EnumPermType.Setup },
			new TrialAction("Two patients get the provider they see most",ArrangeProviders,x => {
				if(PatientCalls.IsDirect()) {//as Provider Setup
					Patients.UpdateProv(x.Keys["patient"],x.Keys["second"]);
					return;
				}
				Patients.ReassignPrimaryProviders(new List<(long,long,long)> { (x.Keys["patient"],x.Keys["provider"],x.Keys["second"]) },System.Threading.CancellationToken.None);
			}) {
				User=TrialUser.Administrator,Permission=EnumPermType.Setup },
			new TrialAction("The index of phone numbers is made anew",Arrange,x => PhoneNumbers.SyncAllPats()) { User=TrialUser.Administrator,Permission=EnumPermType.Setup },
			#endregion Statuses, and many patients at once

			#region Clones and customers
			new TrialAction("The clones of a patient are synchronized",x => {
				Arrange(x);
				Patient patient=GetPatient(x);
				x.Keys["clone"]=Patients.AddClone(patient,Patients.GetFamily(patient.PatNum),new List<InsPlan>(),new List<InsSub>(),new List<Benefit>(),patient.PriProv,patient.ClinicNum)!.PatNum;
				ChangeDirect(x,y => y.City="Springfield");
			},x => {
				Patient patient=GetPatient(x);
				x.Say("Done",Patients.SynchronizeClones(patient,Patients.GetFamily(patient.PatNum),new List<InsPlan>(),new List<InsSub>(),new List<Benefit>(),new List<PatPlan>(),out string result,
					new List<long> { x.Keys["patient"],x.Keys["clone"] }));//as the Family module hands them over
				x.Say("Told",result);
			}) { Permission=EnumPermType.PatientEdit },
			new TrialAction("A card processor's customer is kept",Arrange,
				x => PatientLinks.Insert(new PatientLink { PatNumFrom=x.Keys["patient"],PatNumTo=5550101,LinkType=PatientLinkType.PaySimple,DateTimeLink=DateTime.Now })) { Permission=EnumPermType.AccountModule },
			new TrialAction("A card processor no longer knows a customer",x => {
				Arrange(x);
				PatientLinks.Insert(new PatientLink { PatNumFrom=x.Keys["patient"],PatNumTo=5550102,LinkType=PatientLinkType.PaySimple,DateTimeLink=DateTime.Now });
			},x => PatientLinks.DeletePatNumTos(5550102,PatientLinkType.PaySimple)) { Permission=EnumPermType.AccountModule },
			#endregion Clones and customers

			#region Many, and what is only looked at
			new TrialAction("A family of two is added at once",x => { },x => {
				FrmPatientAddAll frmPatientAddAll=new FrmPatientAddAll();
				x.Windows[nameof(FrmPatientAddAll)]=form => {
					for(int i=1;i<=2;i++) {
						SetText(frmPatientAddAll,"textLName"+i,"Example");
						SetText(frmPatientAddAll,"textFName"+i,i==1 ? "Robin" : "Kim");
						SetText(frmPatientAddAll,"textBirthdate"+i,DateTime.Today.AddYears(i==1 ? -40 : -8).ToShortDateString());
					}
					for(int i=1;i<=5;i++) {//the window asks for one in each line, the empty ones too
						object comboClinic=Get<object>(frmPatientAddAll,"comboClinic"+i);
						comboClinic.GetType().GetProperty("ClinicNumSelected")!.SetValue(comboClinic,Rows.CLINIC);
					}
					SetText(frmPatientAddAll,"textAddress","1 First Street");
					SetText(frmPatientAddAll,"textCity","Salem");
					SetText(frmPatientAddAll,"textState","OR");
					SetText(frmPatientAddAll,"textZip","97301");
					Press(frmPatientAddAll,"butSave_Click");
				};
				frmPatientAddAll.ShowDialog();
				x.Say("Saved",frmPatientAddAll.IsDialogOK);
			}) { Permission=EnumPermType.PatientEdit },
			new TrialAction("A person is added to the family in an eForm's list of patients",x => {
				Arrange(x);
				x.Keys["eform"]=EForms.Insert(new EForm { PatNum=x.Keys["patient"],Description="Insurance",DateTimeShown=_dateOfVisit });
			},x => x.SayKey("The person","person",EFormInsPick.AddFamilyMember(x.Keys["patient"],"Robin","Sample",new DateTime(1981,6,5),x.Keys["eform"]).PatNum)) {
				Permission=EnumPermType.PatientEdit },
			new TrialAction("The answers of an eForm go into the chart",x => {
				Arrange(x);
				x.Keys["eform"]=EForms.Insert(new EForm { PatNum=x.Keys["patient"],Description="New address",DateTimeShown=_dateOfVisit });
				//The form's answers are stored before they are imported, and the Audit Trail's line follows their order.
				EFormFields.Insert(new EFormField { PatNum=x.Keys["patient"],EFormNum=x.Keys["eform"],DbLink="City",ValueString="Testville",ValueLabel="City",FieldType=EnumEFormFieldType.TextField,AutoImport=true,ItemOrder=0 });
				EFormFields.Insert(new EFormField { PatNum=x.Keys["patient"],EFormNum=x.Keys["eform"],DbLink="WirelessPhone",ValueString="(503)555-0107",ValueLabel="Phone",FieldType=EnumEFormFieldType.TextField,AutoImport=true,ItemOrder=1 });
			},x => {
				EForm eForm=EForms.GetEForm(x.Keys["eform"]);
				x.Say("Changed",string.Join("; ",EFormImport.ImportAutoFields(eForm,out List<string> listNotImported)));
				x.Say("Not imported",string.Join("; ",listNotImported));
			}) { Permission=EnumPermType.FamilyModule },
			new TrialAction("The patient fields of an eForm are imported: one filled, one changed, one emptied",x => {
				Arrange(x);
				foreach(string fieldName in new[] { "Sport","Color","School" }) {
					PatFieldDefT.UpsertPatFieldDef(fieldName,PatFieldType.Text);
				}
				PatFields.Insert(new PatField { PatNum=x.Keys["patient"],FieldName="Color",FieldValue="Green" });
				PatFields.Insert(new PatField { PatNum=x.Keys["patient"],FieldName="School",FieldValue="Example School" });
				x.Keys["eform"]=EForms.Insert(new EForm { PatNum=x.Keys["patient"],Description="About you",DateTimeShown=_dateOfVisit });
				InsertPatFieldAnswer(x,"Sport","Tennis",0);
				InsertPatFieldAnswer(x,"Color","Blue",1);
				InsertPatFieldAnswer(x,"School","",2);
			},x => {//as the import window; the program writes a line of its own for each field
				EForm eForm=EForms.GetEForm(x.Keys["eform"]);
				eForm.ListEFormFields=EFormFields.GetForForm(eForm.EFormNum);
				x.Say("Changed",string.Join("; ",EFormPatFields.Import(x.Keys["patient"],EFormPatFields.GetImports(eForm),"eForm #"+eForm.EFormNum+" ("+eForm.Description+")")));
			}) { Permission=EnumPermType.FamilyModule,OpenToAnybody=new[] { "createPatField","updatePatField","deletePatField" } },//the import opens from the main menu
			new TrialAction("CareCredit's own patient fields are filled",ArrangeCareCredit,x => CareCreditWebResponses.UpsertPreApprovalAmt(1500,x.Keys["patient"])),
			new TrialAction("CareCredit's own patient fields are changed, for which the program writes no line",x => {
				ArrangeCareCredit(x);
				PatFields.Insert(new PatField { PatNum=x.Keys["patient"],FieldName=FIELD_PRE_APPROVAL,FieldValue="$1,500.00" });
				PatFields.Insert(new PatField { PatNum=x.Keys["patient"],FieldName=FIELD_CREDIT,FieldValue="N/A" });
			},x => CareCreditWebResponses.UpsertAvailableCredit(800,x.Keys["patient"])) { Permission=EnumPermType.AppointmentsModule },
			new TrialAction("The patients of a clinic go to another clinic",x => {
				Arrange(x);
				x.Keys["clinic"]=ClinicT.CreateClinic("Clinic that closes").ClinicNum;
				DataCore.NonQ("UPDATE patient SET ClinicNum="+POut.Long(x.Keys["clinic"])+" WHERE PatNum="+POut.Long(x.Keys["patient"]));
			},x => {
				Patients.ChangeClinicsForAll(x.Keys["clinic"],Rows.CLINIC);
				if(PatientCalls.IsDirect()) {//as the list of clinics
					SecurityLogs.MakeLogEntry(EnumPermType.PatientEdit,0,"Clinic changed for 1 patients from "+Clinics.GetAbbr(x.Keys["clinic"])+" to "+Clinics.GetAbbr(Rows.CLINIC)+".");
				}
			}) { User=TrialUser.Administrator,Permission=EnumPermType.Setup },
			new TrialAction("One patient may not schedule",Arrange,x => {
				x.SayKey("Restricted","patrestriction",PatRestrictions.Upsert(x.Keys["patient"],PatRestrict.ApptSchedule));
				PatRestrictions.InsertPatRestrictApptChangeSecurityLog(x.Keys["patient"],isPatRestrictedOld:false,isPatRestrictedNew:true);//as Edit Patient
			}) { Permission=EnumPermType.PatientApptRestrict,User=TrialUser.Administrator },
			new TrialAction("A masked Social Security number is shown",Arrange,x => Patients.LogSsnView(x.Keys["patient"],PatientImports.FieldViewPlace.FamilyModule)) {
				User=TrialUser.Administrator,Permission=EnumPermType.PatientSSNView },
			new TrialAction("A masked birth date is shown",Arrange,x => Patients.LogBirthdateView(x.Keys["patient"],PatientImports.FieldViewPlace.ChartModule)) {
				User=TrialUser.Administrator,Permission=EnumPermType.PatientDOBView },
			new TrialAction("A patient's folder for images gets its name",Arrange,x => {
				Patient patient=GetPatient(x);
				string folder=OpenPmsDentalBusiness.ImageStore.GetNewImageFolderName(patient);
				x.Say("Has a folder",folder!="");
				if(PatientCalls.IsDirect()) {//as ImageStore.GetPatientFolder, without making the folder
					Patient patientOld=patient.Copy();
					patient.ImageFolder=folder;
					Patients.Update(patient,patientOld);
				}
			}),
			new TrialAction("All phone numbers are written alike",x => {
				Arrange(x);
				DataCore.NonQ("UPDATE patient SET HmPhone='5035550103',WirelessPhone='503-555-0104' WHERE PatNum="+POut.Long(x.Keys["patient"]));
			},x => {
				x.Windows[nameof(FormTelephone)]=form => Press(form,"butReformat_Click");
				using FormTelephone formTelephone=new FormTelephone();
				formTelephone.ShowDialog();
			}) { User=TrialUser.Administrator,Permission=EnumPermType.Setup },
			#endregion Many, and what is only looked at
		};

		///<summary>Types into a box of a WPF window.</summary>
		private static void SetText(object window,string control,string text) {
			object textBox=Get<object>(window,control);
			textBox.GetType().GetProperty("Text")!.SetValue(textBox,text);
		}

		private static Patient GetPatient(TrialContext trialContext) {
			return Patients.GetPat(trialContext.Keys["patient"]);
		}

		private static void ChangeDirect(TrialContext trialContext,Action<Patient> action) {
			Patient patientOld=GetPatient(trialContext);
			Patient patient=patientOld.Copy();
			action(patient);
			Patients.Update(patient,patientOld);
		}

		private static void Arrange(TrialContext trialContext) {
			trialContext.Keys["patient"]=Rows.NewPatient().PatNum;
		}

		///<summary>An answer to a field of the form that is linked to a patient field.</summary>
		private static void InsertPatFieldAnswer(TrialContext trialContext,string fieldName,string value,int itemOrder) {
			EFormFields.Insert(new EFormField { PatNum=trialContext.Keys["patient"],EFormNum=trialContext.Keys["eform"],DbLink=EFormPatFields.PREFIX+fieldName,ValueString=value,
				ValueLabel=fieldName,FieldType=EnumEFormFieldType.TextField,ItemOrder=itemOrder });
		}

		///<summary>The office has named the two patient fields that CareCredit's amounts go into.</summary>
		private static void ArrangeCareCredit(TrialContext trialContext) {
			Arrange(trialContext);
			SetCareCreditField(ProgramProperties.PropertyDescs.CareCredit.CareCreditPatFieldPreApprovalAmt,PatFieldDefT.UpsertPatFieldDef(FIELD_PRE_APPROVAL,PatFieldType.CareCreditPreApprovalAmt));
			SetCareCreditField(ProgramProperties.PropertyDescs.CareCredit.CareCreditPatFieldAvailableCredit,PatFieldDefT.UpsertPatFieldDef(FIELD_CREDIT,PatFieldType.CareCreditAvailableCredit));
			ProgramProperties.RefreshCache();
		}

		private static void SetCareCreditField(string propertyDesc,PatFieldDef patFieldDef) {
			long countRows=DataCore.NonQ("UPDATE programproperty SET PropertyValue='"+POut.Long(patFieldDef.PatFieldDefNum)+"' WHERE PropertyDesc='"+POut.String(propertyDesc)+"'");
			if(countRows==0) {
				throw new InvalidOperationException("The start has no property "+propertyDesc+" of CareCredit.");
			}
		}

		private static void ArrangeEmployer(TrialContext trialContext) {
			Arrange(trialContext);
			trialContext.Keys["employer"]=AddEmployer("Example Bakery");
		}

		private static long AddEmployer(string name) {
			long employerNum=Employers.Insert(new Employer { EmpName=name,Phone="(503)555-0160" });
			Employers.RefreshCache();
			return employerNum;
		}

		private static void ArrangeReferral(TrialContext trialContext) {
			Arrange(trialContext);
			trialContext.Keys["referral"]=ReferralT.CreateReferralWithoutRefAttach(0,fName:"Casey",lName:"Sample").ReferralNum;
		}

		private static void Attach(TrialContext trialContext,string referral,int itemOrder) {
			RefAttaches.Insert(new RefAttach { PatNum=trialContext.Keys["patient"],ReferralNum=trialContext.Keys[referral],RefType=ReferralType.RefFrom,RefDate=_dateOfVisit,ItemOrder=itemOrder });
		}

		private static void ArrangeReactivation(TrialContext trialContext) {
			Arrange(trialContext);
			trialContext.Keys["reactivation"]=Reactivations.Insert(new Reactivation { PatNum=trialContext.Keys["patient"],ReactivationNote="Call in the spring." });
		}

		private static void ArrangePayorType(TrialContext trialContext) {
			Arrange(trialContext);
			trialContext.Keys["payortype"]=PayorTypes.Insert(new PayorType { PatNum=trialContext.Keys["patient"],DateStart=_dateOfVisit,SopCode="5",Note="Commercial" });
		}

		private static void ArrangeQuestion(TrialContext trialContext) {
			Arrange(trialContext);
			trialContext.Keys["formpat"]=FormPats.Insert(new FormPat { PatNum=trialContext.Keys["patient"],FormDateTime=_dateOfVisit });
			Questions.Insert(new Question { PatNum=trialContext.Keys["patient"],Description="Any allergies?",Answer="Yes",FormPatNum=trialContext.Keys["formpat"] });
		}

		///<summary>Two providers of the trial's own, and a patient of the first one.</summary>
		private static void ArrangeProviders(TrialContext trialContext) {
			Arrange(trialContext);
			trialContext.Keys["provider"]=ProviderT.CreateProvider("TRPA");
			trialContext.Keys["second"]=ProviderT.CreateProvider("TRPB");
			ChangeDirect(trialContext,x => {
				x.PriProv=trialContext.Keys["provider"];
				x.SecProv=trialContext.Keys["provider"];
			});
		}
	}
}
