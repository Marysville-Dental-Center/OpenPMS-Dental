// READS-SETUP (docs/port-notes/READS-SETUP.md): what the setup windows and lists read. Most are the rows of one small table, so there is one read for each table, and it names all methods that ask for it; the
// counts, the uses and the lists of carriers and plans have their own. The answers of the service are tried by OpenPmsApiTests (SetupReadsTests, ListReadsTests).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;
using DataConnectionBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.InsuranceSetup;
using OpenPmsDentalBusiness.Api.PatientsArea;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Bridges;

namespace ApiTrialTests.Reads {
	public static class SetupReads {
		///<summary>No row has it.</summary>
		private const long NONE=999999999;
		///<summary>The records of a table that are asked for one by one.</summary>
		private const int COUNT=5;
		///<summary>Methods with a line for the API that are no read to compare. A run of the Fee Tools changes the fees; the rule about a delete asks nothing itself; and what follows says "in use" in fewer cases through
		///the API, where the save itself refuses for the rest (the port note, "What staff would see differently").</summary>
		public static readonly string[] NotCompared=new[] { "Procedures.GlobalUpdateFees","RecordUseReads.IsAskedByDelete","AppointmentTypes.CheckInUse","DiseaseDefs.IsDiseaseDefInUse","Computers.GetServiceInfo",
			"MiscData.GetDatabaseSize","Userods.GetPasswordStrengths" };

		public static IEnumerable<ReadTrial> Get() {
			#region Rows of one table
			yield return MakeRows<AllergyDef>("AllergyDefs",new[] { "AllergyDefs.GetAll","AllergyDefs.GetOne","AllergyDefs.GetMultAllergyDefs","AllergyDefs.GetDescription","AllergyDefs.GetForName","AllergyDefs.GetAllergyDefFromMedication" },nameof(AllergyDef.Description),x => new[] {
				Ask("all",() => AllergyDefs.GetAll(includeHidden:true)),Ask("not hidden",() => AllergyDefs.GetAll(includeHidden:false)),
				Ask("some",() => AllergyDefs.GetMultAllergyDefs(GetNums(x,"allergydef","AllergyDefNum"))) }
				.Concat(Each(x,"allergydef","AllergyDefNum",y => AllergyDefs.GetOne(y),"one"))
				.Concat(Each(x,"allergydef","AllergyDefNum",y => AllergyDefs.GetDescription(y),"description"))
				.Concat(EachText("SELECT Description FROM allergydef ORDER BY AllergyDefNum",y => AllergyDefs.GetForName(y)))
				.Concat(Each(x,"allergydef","MedicationNum",y => AllergyDefs.GetAllergyDefFromMedication(y),"medication")));
			yield return MakeRows<AutoNote>("AutoNoteProcCodes",new[] { "AutoNoteProcCodes.GetAll" },"",x => new[] { Ask("all",() => AutoNoteProcCodes.GetAll().Select(y => y.AutoNoteNum+" "+y.ProcCodes).ToList()) });
			yield return MakeRows<Cert>("Certs",new[] { "Certs.GetAllForCategory","Certs.GetOne","Certs.GetAll" },nameof(Cert.ItemOrder),x => Each(x,"cert","CertCategoryNum",y => Certs.GetAllForCategory(y))
				.Concat(new[] { Ask("all",() => Certs.GetAll(true)),Ask("not hidden",() => Certs.GetAll(false)) }).Concat(Each(x,"cert","CertNum",y => Certs.GetOne(y),"one")));
			yield return MakeRows<CertEmployee>("CertEmployees",new[] { "CertEmployees.GetAllForCert","CertEmployees.GetAllForEmployee","CertEmployees.GetOne","CertEmployees.GetAll" },"",x => new[] { Ask("all",() => CertEmployees.GetAll()) }
				.Concat(Each(x,"certemployee","CertNum",y => CertEmployees.GetAllForCert(y)).Where(IsOfARecord)).Concat(Each(x,"certemployee","EmployeeNum",y => CertEmployees.GetAllForEmployee(y)))
				.Concat(Each(x,"certemployee","CertNum",y => CertEmployees.GetAllForCert(y).Select(z => CertEmployees.GetOne(y,z.EmployeeNum).CertNum+" "+z.EmployeeNum).ToList(),"one of each").Where(IsOfARecord)));
			yield return MakeRows<SupplySetting>("SupplySettings",new[] { "SupplySettings.GetForSupplies","SupplySettings.GetAll" },"",x => new[] { Ask("all",() => SupplySettings.GetAll()),
				Ask("some",() => SupplySettings.GetForSupplies(GetNums(x,"supplysetting","SupplyNum"))) }.Concat(Each(x,"supplysetting","SupplyNum",y => SupplySettings.GetForSupplies(new List<long> { y }))));
			//Everybody may read the list of users, but only who has the right to the window gets the accounts of others with it, and the window doesn't open for anybody else
			yield return MakeRows<Userod>("Users, with their Windows accounts",new[] { "WindowsAccountList.GetUserods" },"",x => !Security.IsAuthorized(EnumPermType.SecurityAdmin,true) ? Array.Empty<ReadCase>() : new[] {
				Ask("the account of each",() => WindowsAccountList.GetUserods().Select(y => y.UserNum+" "+y.DomainUser).ToList()) });
			yield return MakeRows<OpenPmsDentalBusiness.Dunning>("Dunnings",new[] { "Dunnings.Refresh" },nameof(OpenPmsDentalBusiness.Dunning.ClinicNum)+","+nameof(OpenPmsDentalBusiness.Dunning.BillingType),x => new[] { Ask("all",() => Dunnings.Refresh(null)) }
				.Concat(EachClinic(x,y => Dunnings.Refresh(new List<long> { y,-2 }))));
			yield return MakeRows<Disease>("Diseases, patients of a problem",new[] { "DiseaseDefs.GetPatientCount" },"",x => Each(x,"disease","DiseaseDefNum",y => DiseaseDefs.GetPatientCount(y).ToString()));
			//without the operatories, which the Setup Wizard does not show
			yield return MakeRows<Schedule>("Schedules, two years",new[] { "Schedules.GetTwoYearPeriod" },"",x => new[] { Ask("since a year",() => {
				List<Schedule> listSchedules=Schedules.GetTwoYearPeriod(x.Now.Date.AddYears(-1));
				listSchedules.ForEach(y => y.Ops=new List<long>());
				return listSchedules;
			}) });
			yield return MakeRows<Schedule>("Schedules, holidays",new[] { "Schedules.GetHolidays" },"",x => new[] { 0L }.Concat(GetNums(x,"clinic","ClinicNum")).Select(y => Ask("two years, clinic "+y,() =>
				string.Join(",",Schedules.GetHolidays(x.Now.Date.AddYears(-1),x.Now.Date.AddYears(1),y).OrderBy(z => z).Select(z => z.ToString("yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture))))));
			yield return MakeRows<CDSPermission>("CDSPermissions",new[] { "CDSPermissions.GetAll","CDSPermissions.GetForUser" },"",x => After(() => CDSPermissions.GetAll(),Ask("all",() => CDSPermissions.GetAll()))
				.Concat(Each(x,"cdspermission","UserNum",y => CDSPermissions.GetForUser(y))));
			yield return MakeRows<ComputerPref>("ComputerPrefs",new[] { "ComputerPrefs.GetRows" },"",x => EachText("SELECT ComputerName FROM computerpref GROUP BY ComputerName HAVING COUNT(*)=1 ORDER BY ComputerName",y => ComputerPrefs.GetForComputer(y)));//one without a row would get it
			yield return MakeRows<Contact>("Contacts",new[] { "Contacts.Refresh" },nameof(Contact.LName),x => Each(x,"contact","Category",y => Contacts.Refresh(y)));
			yield return MakeRows<County>("Counties",new[] { "Counties.Refresh","Counties.GetAll","Counties.GetListNames","Counties.GetNameProblem","Counties.DoesExist" },nameof(County.CountyName),x => new[] { Ask("all",() => Counties.GetAll()),
				Ask("names",() => Counties.GetListNames()),Ask("by the start, 1",() => Counties.Refresh("S")),Ask("a new name",() => Counties.GetNameProblem("Sample county that is not there",0)) }
				.Concat(EachText("SELECT CountyName FROM county ORDER BY CountyName",y => Counties.GetNameProblem(y,0)))
				.Concat(EachText("SELECT CountyName FROM county ORDER BY CountyName",y => Counties.DoesExist(y)+", in capitals "+Counties.DoesExist(y.ToUpperInvariant()),"there"))
				.Append(Ask("there, a new name",() => Counties.DoesExist("Sample county that is not there").ToString())));
			yield return MakeRows<DefLink>("DefLinks",new[] { "DefLinks.GetDefLinksByType","DefLinks.GetDefLinksByTypeAndDefs","DefLinks.GetForPatsAndType","DefLinks.GetListByFKeys","DefLinks.GetOne" },"",x => Enum.GetValues<DefLinkType>()
				.Where(y => y!=DefLinkType.Patient && y!=DefLinkType.User).Select(y => Ask("type "+(int)y,() => DefLinks.GetDefLinksByType(y)))
				.Concat(Each(x,"deflink","DefNum",y => DefLinks.GetDefLinksByType(DefLinkType.ClinicSpecialty,y),"definition"))
				.Concat(new[] { Ask("definitions",() => DefLinks.GetDefLinksByTypeAndDefs(DefLinkType.BlockoutType,GetNums(x,"deflink","DefNum"))),
					Ask("patients",() => DefLinks.GetForPatsAndType(GetNums(x,"patient","PatNum"))),Ask("records",() => DefLinks.GetListByFKeys(GetNums(x,"deflink","FKey"),DefLinkType.ClinicSpecialty)) })
				.Concat(Each(x,"deflink","DefLinkNum",y => DefLinks.GetOne(y),"one")));
			yield return MakeRows<DiscountPlan>("DiscountPlans",new[] { "DiscountPlans.GetAll","DiscountPlans.GetAllWithCounts","DiscountPlans.GetDiscountPlansByPlanNum","DiscountPlans.GetPlan","DiscountPlans.GetPlans","DiscountPlans.GetPatCountForPlan" },nameof(DiscountPlan.Description),x => new[] {
				Ask("all",() => DiscountPlans.GetAll(includeHidden:true)),Ask("not hidden",() => DiscountPlans.GetAll(includeHidden:false)),Ask("plans",() => DiscountPlans.GetPlans()),
				Ask("some",() => DiscountPlans.GetDiscountPlansByPlanNum(GetNums(x,"discountplan","DiscountPlanNum"))),
				Ask("counts",() => { DiscountPlans.GetAllWithCounts(includeHidden:true,out List<DiscountPlans.CountPerPlan> listCountPerPlans); return listCountPerPlans.Where(y => y.Count>0).ToDictionary(y => y.DiscountPlanNum,y => y.Count); }) }
				.Concat(Each(x,"discountplan","DiscountPlanNum",y => DiscountPlans.GetPlan(y),"one"))
				.Concat(EachThere(x,"discountplan","DiscountPlanNum",y => DiscountPlans.GetPatCountForPlan(y),"patients")));
			yield return MakeRows<EduResource>("EduResources",new[] { "EduResources.SelectAll" },"",x => new[] { Ask("all",() => EduResources.SelectAll()) });
			yield return MakeRows<EhrProvKey>("EhrProvKeys",new[] { "EhrProvKeys.GetAllKeys","EhrProvKeys.GetKeysByFLName","EhrProvKeys.HasProvHadKey","EhrProvKeys.HasEhrKeys" },"",x => new[] { Ask("all",() => EhrProvKeys.GetAllKeys()),
				Ask("a name",() => EhrProvKeys.GetKeysByFLName("Sampleton","Ann")),Ask("had one",() => EhrProvKeys.HasProvHadKey("Sampleton","Ann")),Ask("any",() => EhrProvKeys.HasEhrKeys()) });
			yield return MakeRows<EhrTrigger>("EhrTriggers",new[] { "EhrTriggers.GetAll" },"",x => new[] { Ask("all",() => EhrTriggers.GetAll()) });
			yield return MakeRows<EvaluationCriterionDef>("EvaluationCriterionDefs",new[] { "EvaluationCriterionDefs.GetAvailableCriterionDefs","EvaluationCriterionDefs.GetAllForEvaluationDef","EvaluationCriterionDefs.GetOne" },nameof(EvaluationCriterionDef.ItemOrder),x => new[] {
				Ask("available",() => EvaluationCriterionDefs.GetAvailableCriterionDefs()) }.Concat(Each(x,"evaluationcriteriondef","EvaluationDefNum",y => EvaluationCriterionDefs.GetAllForEvaluationDef(y)))
				.Concat(Each(x,"evaluationcriteriondef","EvaluationCriterionDefNum",y => EvaluationCriterionDefs.GetOne(y),"one")));
			yield return MakeRows<EvaluationDef>("EvaluationDefs",new[] { "EvaluationDefs.GetAllByCourse","EvaluationDefs.GetOne" },"",x => Each(x,"evaluationdef","SchoolCourseNum",y => EvaluationDefs.GetAllByCourse(y))
				.Append(Ask("all",() => EvaluationDefs.GetAllByCourse(0))).Concat(Each(x,"evaluationdef","EvaluationDefNum",y => EvaluationDefs.GetOne(y),"one")));
			yield return MakeRows<InsPlanPreference>("InsPlanPreferences",new[] { "InsPlanPreferences.GetOne" },"",x => x.GetNums("SELECT DISTINCT PlanNum FROM insplanpreference ORDER BY PlanNum DESC LIMIT 5").SelectMany(planNum =>
				x.GetNums("SELECT FKey FROM insplanpreference WHERE PlanNum="+planNum+" ORDER BY InsPlanPrefNum LIMIT 3").Append(NONE)
					.Select(codeNum => new ReadCase("PlanNum "+planNum+", FKey "+codeNum,() => InsPlanPreferences.GetOne(codeNum,InsPlanPrefFKeyType.ProcCodeNoBillIns,planNum)))));
			yield return MakeRows<Fee>("Fee of a code",new[] { "Fees.GetFeeFromDb" },"",x => x.GetNums("SELECT DISTINCT FeeSched FROM fee WHERE FeeSched>0 ORDER BY FeeSched DESC LIMIT 5").SelectMany(feeSchedNum => {
				long clinicNum=x.GetClinicNums().LastOrDefault();
				return x.GetNums("SELECT DISTINCT CodeNum FROM fee WHERE FeeSched="+feeSchedNum+" ORDER BY CodeNum LIMIT 3").Append(NONE)
					.Select(codeNum => new ReadCase("FeeSched "+feeSchedNum+", CodeNum "+codeNum,() => Fees.GetFeeFromDb(codeNum,feeSchedNum,clinicNum)));
			}));
			yield return MakeRows<Fee>("Fees",new[] { "Fees.GetListForSchedsAndClinics","Fees.GetCountByFeeSchedNum","Fees.GetListExactAllDates" },"",x => Each(x,"fee","FeeSched",y => Fees.GetListForSchedsAndClinics(y))
				.Concat(Each(x,"fee","FeeSched",y => Fees.GetCountByFeeSchedNum(y),"count")).Concat(Each(x,"fee","FeeSched",y => Fees.GetListExactAllDates(y,0,0),"without a clinic")));
			yield return MakeRows<FeeSchedGroup>("FeeSchedGroups",new[] { "FeeSchedGroups.GetAll","FeeSchedGroups.GetAllForFeeSched","FeeSchedGroups.GetListFeeSchedGroups","FeeSchedGroups.GetOneForFeeSchedAndClinic" },"",x => new[] { Ask("all",() => FeeSchedGroups.GetAll()),
				Ask("some",() => FeeSchedGroups.GetListFeeSchedGroups(GetNums(x,"feeschedgroup","FeeSchedNum"))) }.Concat(Each(x,"feeschedgroup","FeeSchedNum",y => FeeSchedGroups.GetAllForFeeSched(y)))
				.Concat(Each(x,"feeschedgroup","FeeSchedNum",y => FeeSchedGroups.GetOneForFeeSchedAndClinic(y,x.GetClinicNums().LastOrDefault()),"clinic")));
			yield return MakeRows<FeeSchedNote>("FeeSchedNotes",new[] { "FeeSchedNotes.GetForFeeSched","FeeSchedNotes.GetOne" },nameof(FeeSchedNote.DateEntry),x => Each(x,"feeschednote","FeeSchedNum",y => FeeSchedNotes.GetForFeeSched(y))
				.Concat(Each(x,"feeschednote","FeeSchedNoteNum",y => FeeSchedNotes.GetOne(y),"one")));
			yield return MakeRows<GradingScale>("GradingScales",new[] { "GradingScales.RefreshList","GradingScales.GetOne","GradingScales.GetMany","GradingScales.IsDupicateDescription" },"",x => new[] { Ask("all",() => GradingScales.RefreshList()),
				Ask("some",() => GradingScales.GetMany(GetNums(x,"gradingscale","GradingScaleNum")).OrderBy(y => y.GradingScaleNum).ToList()),
				Ask("a new name",() => GradingScales.IsDupicateDescription(new GradingScale { Description="Sample scale that is not there" })) }.Concat(Each(x,"gradingscale","GradingScaleNum",y => GradingScales.GetOne(y))));
			yield return MakeRows<GradingScaleItem>("GradingScaleItems",new[] { "GradingScaleItems.Refresh","GradingScaleItems.GetForScales","GradingScaleItems.GetOne" },nameof(GradingScaleItem.GradeNumber),x => Each(x,"gradingscaleitem","GradingScaleNum",y => GradingScaleItems.Refresh(y))
				.Concat(Each(x,"gradingscaleitem","GradingScaleNum",y => GradingScaleItems.GetForScales(new List<long> { y }),"of scales"))
				.Concat(Each(x,"gradingscaleitem","GradingScaleItemNum",y => GradingScaleItems.GetOne(y),"one")));
			yield return MakeRows<HieClinic>("HieClinics",new[] { "HieClinics.Refresh","HieClinics.GetOne","HieClinics.GetAllEnabled" },"",x => new[] { Ask("all",() => HieClinics.Refresh()),Ask("enabled",() => HieClinics.GetAllEnabled()) }
				.Concat(Each(x,"hieclinic","HieClinicNum",y => HieClinics.GetOne(y))));
			yield return MakeRows<HL7Msg>("HL7Msgs",new[] { "HL7Msgs.GetHL7Msgs","HL7Msgs.GetOne" },nameof(HL7Msg.DateTStamp),x => new[] { Ask("30 days",() => HL7Msgs.GetHL7Msgs(x.Now.Date.AddDays(-30),x.Now.Date,0,0)),
				Ask("30 days, status 1",() => HL7Msgs.GetHL7Msgs(x.Now.Date.AddDays(-30),x.Now.Date,0,1)) }.Concat(Each(x,"hl7msg","HL7MsgNum",y => HL7Msgs.GetOne(y))));
			yield return MakeRows<InsBlueBookRule>("InsBlueBookRules",new[] { "InsBlueBookRules.GetAll" },nameof(InsBlueBookRule.ItemOrder),x => new[] { Ask("all",() => InsBlueBookRules.GetAll()) });
			yield return MakeRows<Laboratory>("Laboratories",new[] { "Laboratories.Refresh","Laboratories.GetOne","Laboratories.GetMany" },nameof(Laboratory.Description),x => new[] { Ask("all",() => Laboratories.Refresh()),
				Ask("some",() => Laboratories.GetMany(GetNums(x,"laboratory","LaboratoryNum"))) }.Concat(Each(x,"laboratory","LaboratoryNum",y => Laboratories.GetOne(y))));
			yield return MakeRows<LabTurnaround>("LabTurnarounds",new[] { "LabTurnarounds.GetForLab" },"",x => Each(x,"labturnaround","LaboratoryNum",y => LabTurnarounds.GetForLab(y)));
			//READS-APPT, part 7 c
			yield return MakeRows<LabCase>("LabCases",new[] { "LabCases.GetForApt","LabCases.GetForPlanned","LabCases.GetForPat","LabCases.GetOne" },"",x => Each(x,"labcase","AptNum",y => LabCases.GetForApt(y))
				.Concat(Each(x,"labcase","PlannedAptNum",y => LabCases.GetForPlanned(y))).Concat(Each(x,"labcase","PatNum",y => LabCases.GetForPat(y,isPlanned:false)))
				.Concat(Each(x,"labcase","PatNum",y => LabCases.GetForPat(y,isPlanned:true),"planned")).Concat(Each(x,"labcase","LabCaseNum",y => LabCases.GetOne(y))));
			yield return MakeRows<MedicationPat>("MedicationPats",new[] { "MedicationPats.GetForRxCuis" },"",x => new[] { Ask("codes",() => MedicationPats.GetForRxCuis(GetNums(x,"medicationpat","RxCui").Where(y => y>0).Select(y => y.ToString()).ToList())) });
			yield return MakeRows<OIDInternal>("OIDInternals",new[] { "OIDInternals.GetAll","OIDInternals.GetForType" },"",x => After(() => OIDInternals.GetAll(),Ask("all",() => OIDInternals.GetAll()))
				.Concat(Enum.GetValues<IdentifierType>().Select(y => Ask("type "+(int)y,() => OIDInternals.GetForType(y)))));
			yield return MakeRows<PayPlanTemplate>("PayPlanTemplates",new[] { "PayPlanTemplates.GetAll","PayPlanTemplates.GetMany" },"",x => new[] { Ask("all",() => PayPlanTemplates.GetAll()) }.Concat(EachClinic(x,y => PayPlanTemplates.GetMany(y))));
			yield return MakeRows<PayTerminal>("PayTerminals",new[] { "PayTerminals.Refresh","PayTerminals.GetForIntegration" },nameof(PayTerminal.Name),x => EachClinic(x,y => PayTerminals.Refresh(y))
				.Concat(EachClinic(x,y => PayTerminals.GetForIntegration(y,"PayConnect"),"integration")));
			yield return MakeRows<PharmClinic>("PharmClinics",new[] { "PharmClinics.GetPharmClinicsForPharmacy","PharmClinics.GetPharmClinicsForPharmacies","PharmClinics.GetOneForPharmacyAndClinic" },"",x => Each(x,"pharmclinic","PharmacyNum",y => PharmClinics.GetPharmClinicsForPharmacy(y))
				.Append(Ask("some",() => PharmClinics.GetPharmClinicsForPharmacies(GetNums(x,"pharmclinic","PharmacyNum"))))
				.Concat(Each(x,"pharmclinic","PharmacyNum",y => PharmClinics.GetOneForPharmacyAndClinic(y,x.GetClinicNums().LastOrDefault()),"clinic")));
			yield return MakeRows<ProcButtonQuick>("ProcButtonQuicks",new[] { "ProcButtonQuicks.GetAll" },nameof(ProcButtonQuick.YPos)+","+nameof(ProcButtonQuick.ItemOrder),x => new[] { Ask("all",() => ProcButtonQuicks.GetAll()) });
			yield return MakeRows<MountItemDef>("MountItemDefs, of all mounts",new[] { "MountItemDefs.GetAll" },nameof(MountItemDef.ItemOrder),x => new[] { Ask("all",() => MountItemDefs.GetAll()) });
			yield return MakeRows<MountItemDefGuide>("MountItemDefGuides",new[] { "MountItemDefGuides.GetForMountItemDefs" },"",x => new[] { Ask("some",() => MountItemDefGuides.GetForMountItemDefs(GetNums(x,"mountitemdefguide","MountItemDefNum"))) });
			yield return MakeRows<TaskAttachment>("TaskAttachments, of a document",new[] { "TaskAttachments.GeyManyByDocNum" },"",x => Each(x,"taskattachment","DocNum",y => TaskAttachments.GeyManyByDocNum(y)));
			yield return MakeRows<Document>("Documents, of a patient",new[] { "Documents.GetAllWithPat" },nameof(Document.DateCreated),x => Each(x,"document","PatNum",y => Documents.GetAllWithPat(y).ToList()));
			yield return MakeRows<ProviderClinic>("ProviderClinics",new[] { "ProviderClinics.GetOne","ProviderClinics.GetByProvNums","ProviderClinics.GetByProvNumsAndClinicNum","ProviderClinics.GetByProvNumsAndClinicNums","ProviderClinics.GetListForProvider" },"",x => new[] {
				Ask("some",() => Seen(x,ProviderClinics.GetByProvNums(GetNums(x,"providerclinic","ProvNum")))),
				Ask("some, clinics",() => ProviderClinics.GetByProvNumsAndClinicNums(GetNums(x,"providerclinic","ProvNum"),x.GetClinicNums())) }
				.Concat(EachClinic(x,y => ProviderClinics.GetByProvNumsAndClinicNum(GetNums(x,"providerclinic","ProvNum"),y)))
				.Concat(Each(x,"providerclinic","ProvNum",y => Seen(x,ProviderClinics.GetListForProvider(y)),"provider"))
				.Concat(Each(x,"providerclinic","ProvNum",y => ProviderClinics.GetOne(y,x.GetClinicNums().LastOrDefault()),"provider and clinic")));
			yield return MakeRows<QuestionDef>("QuestionDefs",new[] { "QuestionDefs.Refresh" },nameof(QuestionDef.ItemOrder),x => new[] { Ask("all",() => QuestionDefs.Refresh()) });
			yield return MakeRows<ReferralClinicLink>("ReferralClinicLinks",new[] { "ReferralClinicLinks.GetAllForClinic","ReferralClinicLinks.GetAllForReferral","ReferralClinicLinks.GetReferralNumsOfOtherClinics" },"",x => EachClinic(x,y => ReferralClinicLinks.GetAllForClinic(y))
				.Concat(Each(x,"referralcliniclink","ReferralNum",y => ReferralClinicLinks.GetAllForReferral(y)))
				.Append(Ask("of others",() => ReferralClinicLinks.GetReferralNumsOfOtherClinics(x.GetClinicNums()).OrderBy(y => y).ToList())));
			yield return MakeRows<ReminderRule>("ReminderRules",new[] { "ReminderRules.SelectAll" },"",x => new[] { Ask("all",() => ReminderRules.SelectAll()) });
			yield return MakeRows<ReqNeeded>("ReqNeededs",new[] { "ReqNeededs.GetListFromDb","ReqNeededs.GetReq" },"",x => new[] { Ask("all",() => ReqNeededs.GetListFromDb()) }.Concat(Each(x,"reqneeded","ReqNeededNum",y => ReqNeededs.GetReq(y))));
			yield return MakeRows<ReqStudent>("ReqStudents",new[] { "ReqStudents.GetOne","ReqStudents.InUseBy" },"",x => Each(x,"reqstudent","ReqStudentNum",y => ReqStudents.GetOne(y))
				.Concat(Each(x,"reqstudent","ReqNeededNum",y => ReqStudents.InUseBy(y),"requirement")));
			yield return MakeRows<RxDef>("RxDefs",new[] { "RxDefs.Refresh","RxDefs.GetOne" },nameof(RxDef.Drug),x => new[] { Ask("all",() => RxDefs.Refresh()) }.Concat(Each(x,"rxdef","RxDefNum",y => RxDefs.GetOne(y))));
			yield return MakeRows<SshHostKey>("SshHostKeys",new[] { "SshHostKeys.GetAll","SshHostKeys.GetForServer","SshHostKeys.GetOne" },nameof(SshHostKey.Host)+","+nameof(SshHostKey.Port),x => new[] { Ask("all",() => SshHostKeys.GetAll()),
				Ask("a server",() => SshHostKeys.GetForServer("sftp.example.com",22)) }.Concat(Each(x,"sshhostkey","SshHostKeyNum",y => SshHostKeys.GetOne(y))));
			yield return MakeRows<Supplier>("Suppliers",new[] { "Suppliers.GetAll","Suppliers.GetOne" },nameof(Supplier.Name),x => new[] { Ask("all",() => Suppliers.GetAll()) }.Concat(Each(x,"supplier","SupplierNum",y => Suppliers.GetOne(y))));
			yield return MakeRows<Supply>("Supplies",new[] { "Supplies.GetMany" },"",x => new[] { Ask("some",() => Supplies.GetMany(GetNums(x,"supply","SupplyNum"))) });
			yield return MakeRows<SupplyProcCode>("SupplyProcCodes",new[] { "SupplyProcCodes.GetAll","SupplyProcCodes.GetForCodes","SupplyProcCodes.HasMaterials" },nameof(SupplyProcCode.ItemOrder),x => new[] { Ask("all",() => SupplyProcCodes.GetAll()),
				Ask("some",() => SupplyProcCodes.GetForCodes(GetNums(x,"supplyproccode","CodeNum"))) }.Concat(Each(x,"supplyproccode","CodeNum",y => SupplyProcCodes.HasMaterials(y))));
			yield return MakeRows<PatField>("PatFields, in use",new[] { "PatFields.IsFieldNameInUse" },"",x => EachText("SELECT FieldName FROM patfielddef ORDER BY PatFieldDefNum",y => PatFields.IsFieldNameInUse(y))
				.Append(Ask("a name that is not there",() => PatFields.IsFieldNameInUse("Sample field that is not there"))));
			yield return MakeRows<Commlog>("Commlogs, of a referral source",new[] { "Commlogs.GetForReferral" },nameof(Commlog.CommDateTime),x => Each(x,"commlog","ReferralNum",y => Commlogs.GetForReferral(y)));
			yield return MakeRows<ClockEvent>("ClockEvents, of a period",new[] { "ClockEvents.GetAllForPeriod" },"",x => new[] { Ask("60 days",() => WithoutNegativeClinics(ClockEvents.GetAllForPeriod(x.Now.Date.AddDays(-60),x.Now.Date))) });
			yield return Make("Operatories, future appointments",ApiOperations.ListRecordUses,new[] { "Operatories.CountFutureApts" },x => Each(x,"operatory","OperatoryNum",y => Operatories.CountFutureApts(y,out int _)),
				right:EnumPermType.Setup);
			#endregion Rows of one table
			#region The code lists
			yield return MakeRows<Snomed>("Snomeds",new[] { "Snomeds.GetByCodeOrDescription","Snomeds.GetByCodes","Snomeds.GetByCode","Snomeds.GetCodeAndDescription","Snomeds.CodeExists","Snomeds.HasCodes" },"",x => new[] {
				Ask("a word",() => Snomeds.GetByCodeOrDescription("caries")),Ask("any",() => Snomeds.HasCodes()),Ask("codes",() => Snomeds.GetByCodes(string.Join(",",GetTexts("SELECT SnomedCode FROM snomed ORDER BY SnomedNum")))) }
				.Concat(EachText("SELECT SnomedCode FROM snomed ORDER BY SnomedNum",y => Snomeds.GetByCode(y))).Concat(EachText("SELECT SnomedCode FROM snomed ORDER BY SnomedNum",y => Snomeds.GetCodeAndDescription(y),"text"))
				.Append(Ask("a code that is not there",() => Snomeds.CodeExists("1"))));
			yield return MakeRows<Loinc>("Loincs",new[] { "Loincs.GetBySearchString","Loincs.GetForCodeList","Loincs.GetByCode","Loincs.CodeExists" },"",x => new[] { Ask("a word",() => Loincs.GetBySearchString("glucose")),
				Ask("codes",() => Loincs.GetForCodeList(string.Join(",",GetTexts("SELECT LoincCode FROM loinc ORDER BY LoincNum")))),Ask("a code that is not there",() => Loincs.CodeExists("1")) }
				.Concat(EachText("SELECT LoincCode FROM loinc ORDER BY LoincNum",y => Loincs.GetByCode(y))));
			yield return MakeRows<RxNorm>("RxNorms",new[] { "RxNorms.GetListByCodeOrDesc","RxNorms.GetByRxCUI","RxNorms.GetMmslCodeByRxCui","RxNorms.GetDescByRxCui","RxNorms.GetByRxCuis" },"",x => new[] { Ask("codes",() => RxNorms.GetByRxCuis(GetTexts("SELECT RxCui FROM rxnorm ORDER BY RxNormNum"))),
				Ask("words",() => RxNorms.GetListByCodeOrDesc("oral tablet",false,false)),
				Ask("words, without numbers",() => RxNorms.GetListByCodeOrDesc("oral",false,true)),Ask("a code that is not there",() => RxNorms.GetListByCodeOrDesc("1",true,false)) }
				.Concat(EachText("SELECT RxCui FROM rxnorm ORDER BY RxNormNum",y => RxNorms.GetByRxCUI(y))).Concat(EachText("SELECT RxCui FROM rxnorm ORDER BY RxNormNum",y => RxNorms.GetDescByRxCui(y),"text"))
				.Concat(EachText("SELECT RxCui FROM rxnorm ORDER BY RxNormNum",y => RxNorms.GetMmslCodeByRxCui(y),"other code")));
			yield return MakeRows<Icd10>("Icd10s",new[] { "Icd10s.GetBySearchText","Icd10s.GetByCodes","Icd10s.GetByCode","Icd10s.CodeExists" },"",x => new[] { Ask("words",() => Icd10s.GetBySearchText("dental caries")),
				Ask("codes",() => Icd10s.GetByCodes(GetTexts("SELECT Icd10Code FROM icd10 ORDER BY Icd10Num"))),Ask("a code that is not there",() => Icd10s.CodeExists("1")) }
				.Concat(EachText("SELECT Icd10Code FROM icd10 ORDER BY Icd10Num",y => Icd10s.GetByCode(y))));
			yield return MakeRows<Cpt>("Cpts",new[] { "Cpts.GetBySearchText","Cpts.GetByCode","Cpts.CodeExists" },"",x => new[] { Ask("words",() => Cpts.GetBySearchText("office visit")),Ask("a code that is not there",() => Cpts.CodeExists("1")) }
				.Concat(EachText("SELECT CptCode FROM cpt ORDER BY CptNum",y => Cpts.GetByCode(y))));
			yield return MakeRows<Hcpcs>("Hcpcses",new[] { "Hcpcses.GetBySearchText","Hcpcses.GetByCode","Hcpcses.CodeExists" },"",x => new[] { Ask("words",() => Hcpcses.GetBySearchText("oral")),Ask("a code that is not there",() => Hcpcses.CodeExists("1")) }
				.Concat(EachText("SELECT HcpcsCode FROM hcpcs ORDER BY HcpcsNum",y => Hcpcses.GetByCode(y))));
			yield return MakeRows<CodeSystem>("CodeSystems",new[] { "CodeSystems.GetForCurrentVersion" },"",x => new[] { Ask("all",() => CodeSystems.GetForCurrentVersion(true)),Ask("not of a member nation",() => CodeSystems.GetForCurrentVersion(false)) });
			#endregion The code lists
			#region Counts, uses and lists of their own
			yield return Make("Code systems, how many codes",ApiOperations.CountCodeSystemCodes,new[] { "EhrCodes.GetCounter" },x => new[] {
				Ask("all",() => EhrCodes.GetCodeSystemStatuses().Select(y => y.CodeSystem+" "+y.CountInDb).ToList()) });
			yield return Make("Patients of providers and clinics",ApiOperations.CountPatientsBy,new[] { "Clinics.GetPatientCount","Clinics.GetListClinicPatientCount","Patients.GetCountsByPriProv" },x => new[] {
				Ask("clinics",() => Clinics.GetListClinicPatientCount().Where(y => y.Count>0).ToDictionary(y => y.ClinicNum,y => y.Count)),
				Ask("clinics, every status",() => Clinics.GetListClinicPatientCount(isAllStatuses:true).Where(y => y.Count>0).ToDictionary(y => y.ClinicNum,y => y.Count)),
				Ask("providers",() => Patients.GetCountsByPriProv(GetNums(x,"provider","ProvNum"))) }.Concat(EachClinic(x,y => Clinics.GetPatientCount(y))));
			yield return Make("Providers, with patients",ApiOperations.CountPatientsBy,new[] { "Providers.RefreshStandard","Providers.RefreshForDentalSchool" },x => new[] { Ask("all",() => AsText(Providers.RefreshStandard(canShowPatCount:true))),
				Ask("students",() => AsText(Providers.RefreshForDentalSchool(0,"","","",selectInstructors:false,selectAll:true,isPatCountShown:true))) },key:"ProvNum");
			yield return Make("Providers, uses",ApiOperations.CountProviderUses,new[] { "Providers.CountUses" },x => EachThere(x,"provider","ProvNum",y => Providers.CountUses(y).ToString()));
			yield return Make("Claims.GetOutstandingClaimsByProvider",ApiOperations.ListProviderOpenClaims,new[] { "Claims.GetOutstandingClaimsByProvider" },
				x => EachThere(x,"provider","ProvNum",y => Claims.GetOutstandingClaimsByProvider(y,x.Now.Date.AddYears(-1)).OrderBy(z => z.ClaimNum).ToList()));
			yield return Make("Medications, in use",ApiOperations.ListMedicationsInUse,new[] { "Medications.GetAllInUseMedicationNums" },x => new[] { Ask("all",() => Medications.GetAllInUseMedicationNums().OrderBy(y => y).ToList()) });
			yield return Make("Uses of a record",ApiOperations.ListRecordUses,new[] { "Medications.GetPatNamesUsing","Medications.CountPats","Carriers.DependentPlans","RefAttaches.GetPatsToAndFrom",
				"Referrals.CountReferralAttach" },x => Each(x,"medicationpat","MedicationNum",y => Sort(Medications.GetPatNamesUsing(y)),"medication")
				.Concat(Each(x,"medicationpat","MedicationNum",y => Medications.CountPats(y),"medication, patients")).Concat(Each(x,"insplan","CarrierNum",y => Carriers.DependentPlans(new Carrier { CarrierNum=y }),"carrier"))
				//the sources that are there: the window of one opens from the list
				.Concat(Each(x,"referral","ReferralNum",y => Sort(RefAttaches.GetPatsToAndFrom(y)),"referral source")).Concat(Each(x,"referral","ReferralNum",y => Referrals.CountReferralAttach(y),"referral source, patients")));
			yield return Make("Uses of a fee schedule",ApiOperations.ListRecordUses,new[] { "InsPlans.GetFeeSchedUses" },x => Each(x,"feesched","FeeSchedNum",y => InsPlans.GetFeeSchedUses(y) is (int count,List<string> listNames)
				? listNames.OrderBy(z => z,StringComparer.Ordinal).Prepend(count.ToString()).ToList() : null),right:EnumPermType.FeeSchedEdit);
			yield return Make("Uses of a recall type and of a field",ApiOperations.ListRecordUses,new[] { "Recalls.GetCountForType","OrthoCharts.IsInUse","OrthoCharts.GetDistinctFieldNames" },x => Each(x,"recalltype","RecallTypeNum",y => Recalls.GetCountForType(y),"recall type")
				.Concat(EachText("SELECT DISTINCT FieldName FROM orthochart ORDER BY FieldName",y => OrthoCharts.IsInUse(y),"field")).Append(Ask("the names of the fields",() => OrthoCharts.GetDistinctFieldNames().Select(y => y.TrimEnd().ToLowerInvariant()).OrderBy(y => y,StringComparer.Ordinal).ToList())),
				right:EnumPermType.Setup);
			yield return Make("DiscountPlans.GetPatNamesForPlan",ApiOperations.ListDiscountPlanPatients,new[] { "DiscountPlans.GetPatNamesForPlan" },
				x => EachThere(x,"discountplan","DiscountPlanNum",y => DiscountPlans.GetPatNamesForPlan(y).Distinct().OrderBy(z => z,StringComparer.Ordinal).ToList()));
			yield return Make("Fees of a code",ApiOperations.GetProcedureCodeWhole,new[] { "Fees.GetFeesForCode","Fees.GetFeesForCodeNoOverrides" },x => EachThere(x,"fee","CodeNum",y => Fees.GetFeesForCode(y,x.GetClinicNums()).OrderBy(z => z.FeeNum).ToList())
				.Concat(EachThere(x,"fee","CodeNum",y => Fees.GetFeesForCodeNoOverrides(y).OrderBy(z => z.FeeNum).ToList(),"without overrides")),columnsLeftOut:ApiRowTables.Get<Fee>().NotServed.Keys.ToList());
			yield return MakeRows<OpenPmsDentalBusiness.ClaimPayment>("one insurance payment",new[] { "ClaimPayments.GetOne" },"",x => GetNums(x,"claimpayment","ClaimPaymentNum").Select(y => Ask("ClaimPaymentNum "+y,
				() => new[] { ClaimPayments.GetOne(y) }.Where(z => z!=null).ToList())));
			yield return MakeRows<OpenPmsDentalBusiness.ClaimPayment>("the primary's payments with scans",new[] { "PrimaryEobs.GetPayments" },"",
				x => x.GetNums("SELECT DISTINCT claim.ClaimNum FROM claim INNER JOIN claimproc ON claimproc.ClaimNum=claim.ClaimNum INNER JOIN claimproc other ON other.ProcNum=claimproc.ProcNum INNER JOIN eobattach ON "
					+"eobattach.ClaimPaymentNum=other.ClaimPaymentNum WHERE claim.ClaimType='S' AND other.ClaimPaymentNum>0 AND other.ProcNum>0 ORDER BY claim.ClaimNum DESC LIMIT 5").Select(y => Ask("ClaimNum "+y,
				() => OpenPmsDentalBusiness.Eclaims.PrimaryEobs.GetPayments(Claims.GetClaim(y)).ConvertAll(z => {
					OpenPmsDentalBusiness.ClaimPayment claimPayment=z.ClaimPayment.Copy();
					claimPayment.Note=z.ListEobAttaches.Count+" scans, "+z.CountOtherPatients+" other patients";
					return claimPayment;
				}))));
			yield return MakeRows<OpenPmsDentalBusiness.ClaimTracking>("a claim's custom tracking",new[] { "ClaimTrackings.RefreshForClaim","ClaimTrackings.GetForClaim" },"ClaimTrackingNum",x => GetNums(x,"claimtracking","ClaimNum").Select(y => Ask("ClaimNum "+y,
				() => ClaimTrackings.GetForClaim(y).OrderBy(z => z.ClaimTrackingNum).Concat(ClaimTrackings.RefreshForClaim(ClaimTrackingType.StatusHistory,y).OrderBy(z => z.ClaimTrackingNum)).ToList())));
			yield return MakeRows<OpenPmsDentalBusiness.Etrans>("how claims were sent",new[] { "OpenPmsApiClaimDelivery.GetHistoryForClaims" },"EtransNum",x => new[] {
				Ask("claims with something sent",() => OpenPmsDentalBusiness.Eclaims.OpenPmsApiClaimDelivery.GetHistoryForClaims(GetNums(x,"etrans","ClaimNum")).OrderBy(y => y.EtransNum).ToList()) });
			yield return MakeRows<SigMessage>("messages and lights",new[] { "SigMessages.RefreshCurrentButState","SigMessages.GetSigMessagesSinceDateTime","SigMessages.GetSigMessages" },"",x => new[] {
				Ask("lit",() => SigMessages.RefreshCurrentButState()),Ask("since midnight",() => SigMessages.GetSigMessagesSinceDateTime(x.Now.Date)),Ask("since 30 days",() => SigMessages.GetSigMessagesSinceDateTime(x.Now.Date.AddDays(-30))),
				Ask("by their numbers",() => SigMessages.GetSigMessages(GetNums(x,"sigmessage","SigMessageNum"))) });
			yield return Make("the tabs of the graphic reports",ApiOperations.GetDashboardGroup,new[] { "DashboardLayouts.GetDashboardLayout" },x => EachText("SELECT DISTINCT DashboardGroupName FROM dashboardlayout ORDER BY DashboardGroupName",
				ShowTabs,"group").Append(Ask("a group that is not there",() => ShowTabs("No such group"))));
			yield return Make("Codes of a procedure button",ApiOperations.GetProcButtonWhole,new[] { "ProcButtonItemVisits.GetCodeVisitsForButton" },x => EachThere(x,"procbutton","ProcButtonNum",y => ProcButtonItemVisits.GetCodeVisitsForButton(y)
				.Select(z => z.CodeNum+" "+z.Visit).ToList()));
			yield return Make("Slots and guides of a mount layout",ApiOperations.GetMountDefWhole,new[] { "MountItemDefs.GetForMountDef" },x => EachThere(x,"mountdef","MountDefNum",ShowSlots));
			yield return Make("the program's own settings, by their keys",ApiOperations.GetReferenceData,new[] { "ForkSettings.GetRows" },_ => {
				List<string> listKeys=GetSettingKeys();
				return new[] { Ask("some, and one that is not there",() => ShowSettings(listKeys)) };
			},key:"SettingKey");
			//As the window opens with them: without the password and the numbers that are never shown
			yield return Make("Edit User, the user",ApiOperations.GetUserodWhole,Array.Empty<string>(),x => GetNums(x,"userod","UserNum").Where(y => y!=NONE).Select(y => new ReadCase("UserNum "+y,() => {
				Userod userod=Userods.GetAll().First(z => z.UserNum==y);
				return ShowUser(userod,UserLogOn.GetBadgeCompared(userod.BadgeId)!="");
			},() => {
				Userod userod=OpenPmsDentalBusiness.Api.SecurityArea.UserEdit.GetForWindow(Userods.GetAll().First(z => z.UserNum==y),out bool hasBadge);
				return ShowUser(userod,hasBadge);
			})),key:"UserNum");
			yield return For(() => Security.IsAuthorized(EnumPermType.SecurityAdmin,true),Make("Benefits of the code groups",ApiOperations.GetCodeGroupsReset,new[] { "CodeGroupResets.GetBenefitCounts" },x => new[] {
				Ask("all",() => CodeGroupResets.GetBenefitCounts()) }));
			yield return Make("Accounts, in use",ApiOperations.GetAccountRegister,new[] { "JournalEntries.IsInUse" },x => x.GetNums("SELECT DISTINCT journalentry.AccountNum FROM journalentry INNER JOIN account ON account.AccountNum=journalentry.AccountNum "
				+"ORDER BY journalentry.AccountNum DESC LIMIT "+COUNT).Select(y => Ask("AccountNum "+y,() => JournalEntries.IsInUse(y).ToString())));
			yield return Make("ReqStudents.RefreshOneStudent",ApiOperations.ListStudentRequirements,new[] { "ReqStudents.RefreshOneStudent" },GetStudents,key:"ReqStudentNum");
			yield return Make("ScheduledProcesses",ApiOperations.ListScheduledProcesses,new[] { "ScheduledProcesses.Refresh","ScheduledProcesses.CheckAlreadyScheduled" },x => new[] { Ask("all",() => ScheduledProcesses.Refresh()),
				Ask("one kind",() => ScheduledProcesses.CheckAlreadyScheduled(ScheduledActionEnum.RecallSync,FrequencyToRunEnum.Daily,x.Now.Date.AddHours(2))) });
			//READS-SCHOOL. Students and instructors are providers: a student sees their own row only.
			yield return For(IsProvider,Make("ReqStudents.RefreshManyStudents",ApiOperations.ListClassRequirements,new[] { "ReqStudents.RefreshManyStudents" },x => GetNums(x,"schoolclass","SchoolClassNum").SelectMany(y => GetNums(x,"schoolcourse","SchoolCourseNum")
				.Select(z => Ask("SchoolClassNum "+y+", SchoolCourseNum "+z,() => ReqStudents.RefreshManyStudents(y,z)))),columnsOrder:"LName,FName"),x => {
					if(Providers.GetProv(x.User.ProvNum)?.IsInstructor==false) {
						ReadTable readTable=x.Result.Get(ReadResult.NAME);
						readTable.RemoveWhere(y => readTable.Get(y,"studentNum")!=x.User.ProvNum.ToString(CultureInfo.InvariantCulture));
					}
				});
			//The start has no row of evaluationcriterion, so the numbers are those of the evaluations.
			yield return For(SeesEvaluations,Make("Evaluations, one with its rows",ApiOperations.GetEvaluationWhole,new[] { "EvaluationCriterions.Refresh" },x => ThoseThere(Each(x,EvaluationsSeen(),"EvaluationNum",y => y==NONE ? null : EvaluationCriterions.Refresh(y)))));
			yield return For(SeesEvaluations,MakeRows<Evaluation>("Evaluations",new[] { "Evaluations.GetOne" },"",x => Each(x,EvaluationsSeen(),"EvaluationNum",y => Evaluations.GetOne(y))));
			//A course that is not there is asked for by nobody: the program knows its courses.
			yield return For(SeesEvaluations,MakeRows<Evaluation>("Evaluations, the window's list",new[] { "Evaluations.GetFilteredList" },"DateEval,LName",x => new[] {
				Ask("a year",() => Evaluations.GetFilteredList(x.Now.Date.AddYears(-1),x.Now.Date,"","",0,0,OwnNum())) }
				.Concat(Each(x,EvaluationsSeen(),"StudentNum",y => Evaluations.GetFilteredList(x.Now.Date.AddYears(-9),x.Now.Date,"","",y,0,OwnNum())))
				.Concat(Each(x,"schoolcourse","SchoolCourseNum",y => Evaluations.GetFilteredList(x.Now.Date.AddYears(-9),x.Now.Date,"","",0,y,OwnNum())).Where(IsThere))
				.Concat(Each(x,EvaluationsSeen(),"InstructNum",y => Evaluations.GetFilteredList(x.Now.Date.AddYears(-9),x.Now.Date,"a","",0,0,y)))));
			yield return For(SeesEvaluations,MakeRows<Evaluation>("Evaluations, the report's students",new[] { "Evaluations.GetFilteredList" },"LName,FName",x => new[] { Ask("all",() => Evaluations.GetFilteredList(new List<long>(),new List<long>())),
				Ask("some",() => Evaluations.GetFilteredList(new List<long>(),GetNums(x,"evaluation","InstructNum").FindAll(y => y>0))) }));
			yield return For(SeesEvaluations,MakeRows<Evaluation>("Evaluations, the report",new[] { "Evaluations.GetForReport" },"StudentName,DateEval",x => new[] {
				Ask("nine years",() => Evaluations.GetForReport(x.Now.Date.AddYears(-9),x.Now.Date,null,null,GetNums(x,"evaluation","StudentNum"))),
				Ask("some courses and instructors",() => Evaluations.GetForReport(x.Now.Date.AddYears(-9),x.Now.Date,GetNums(x,"evaluation","SchoolCourseNum").FindAll(y => y>0),GetNums(x,"evaluation","InstructNum").FindAll(y => y>0),
					GetNums(x,"evaluation","StudentNum"))) }));
			yield return Make("GradingScales.IsInUseByEvaluation",ApiOperations.GetGradingScaleWhole,new[] { "GradingScales.IsInUseByEvaluation" },x => Each(x,"gradingscale","GradingScaleNum",y => y==NONE ? null
				: GradingScales.IsInUseByEvaluation(new GradingScale { GradingScaleNum=y }).ToString()));
			yield return MakeRows<ReqStudent>("ReqStudents.GetForAppt",new[] { "ReqStudents.GetForAppt" },"ProvNum,Descript",x => Each(x,"reqstudent","AptNum",y => y==0 ? null : ReqStudents.GetForAppt(y)));
			yield return MakeRows<ReqNeeded>("ReqStudents.GetForCourseClass",new[] { "ReqStudents.GetForCourseClass" },"Descript",x => GetNums(x,"reqneeded","SchoolClassNum").SelectMany(y => GetNums(x,"reqneeded","SchoolCourseNum")
				.Select(z => Ask("SchoolClassNum "+y+", SchoolCourseNum "+z,() => ReqStudents.GetForCourseClass(z,y).Rows.Cast<DataRow>()
					.Select(w => w["ReqNeededNum"]+" "+w["Descript"]).ToList()))));//as the window shows them: an old row without a text is an empty line
			yield return MakeRows<ScreenGroup>("ScreenGroups",new[] { "ScreenGroups.Refresh","ScreenGroups.GetScreenGroup" },"SGDate,ScreenGroupNum",x => new[] { Ask("nine years",() => ScreenGroups.Refresh(x.Now.Date.AddYears(-9),x.Now.Date)) }
				.Concat(Each(x,"screengroup","ScreenGroupNum",y => ScreenGroups.GetScreenGroup(y))));
			yield return Make("ScreenGroups.GetForWindow",ApiOperations.GetScreenGroupEdit,new[] { "ScreenGroups.GetForWindow" },x => Each(x,"screengroup","ScreenGroupNum",y => {
				if(y==NONE) {
					return null;
				}
				OpenPmsDentalBusiness.Api.ImagesArea.ScreenGroupWindowData screenGroupWindowData=ScreenGroups.GetForWindow(y);
				return screenGroupWindowData.ListScreenPats.Select(z => "patient "+z.ScreenPatNum+" "+z.PatNum+" "+z.PatScreenPerm+" "+(screenGroupWindowData.DictNames.TryGetValue(z.PatNum,out string? name) ? name : "gone"))
					.Concat(screenGroupWindowData.ListScreens.Select(z => "screening "+z.ScreenNum+" "+z.ScreenGroupOrder+" "+z.ScreenPatNum+" "+(screenGroupWindowData.DictSheetPatNums.TryGetValue(z.ScreenNum,out long patNum) ? patNum.ToString() : "no sheet")))
					.OrderBy(z => z,StringComparer.Ordinal).ToList();
			}));
			ReadTrial readTrialScreens=MakeRows<Screen>("Screens",new[] { "Screens.GetScreensForGroup","Screens.GetOne" },"ScreenGroupOrder",x => Each(x,"screen","ScreenGroupNum",y => Screens.GetScreensForGroup(y))
				.Concat(Each(x,"screen","ScreenNum",y => Screens.GetOne(y),"one")));
			Func<ReadData,IEnumerable<ReadCase>> funcScreens=readTrialScreens.Cases;
			readTrialScreens.Cases=x => funcScreens(x).Select(y => {
				if(Patients.IsBirthdateHidden()) {
					y.Rules.ColumnsLeftOut=new[] { nameof(Screen.Birthdate) };
				}
				return y;
			});
			yield return readTrialScreens;
			yield return MakeRows<ScreenPat>("ScreenPats",new[] { "ScreenPats.GetForScreenGroup" },"ScreenPatNum",x => Each(x,"screenpat","ScreenGroupNum",y => ScreenPats.GetForScreenGroup(y)));
			yield return MakeRows<RepeatCharge>("RepeatCharges.GetRepeatChargesMulti",new[] { "RepeatCharges.GetRepeatChargesMulti" },"",x => EachText("SELECT DISTINCT CONCAT(ChargeAmt,' ',ProcCode) FROM repeatcharge WHERE ProcCode IS NOT NULL ORDER BY ProcCode,ChargeAmt",
				y => RepeatCharges.GetRepeatChargesMulti(0,y.Substring(y.IndexOf(' ')+1),double.Parse(y.Substring(0,y.IndexOf(' ')),CultureInfo.InvariantCulture),DateTime.MinValue)));
			yield return MakeRows<Patient>("NamesOfPatients",new[] { "NamesOfPatients.Get" },"",x => new[] { Ask("some",() => NamesOfPatients.Get(GetNums(x,"patient","PatNum")).OrderBy(y => y.PatNum).Select(y => y.PatNum+" "+y.GetNameLF()).ToList()) });
			//Of the completions the API tells the last one and how far they cover, so the due date is compared.
			yield return Make("MaintItems.GetForWindow",ApiOperations.GetMaintItemWhole,new[] { "MaintItems.GetForWindow" },x => Each(x,"maintitem","MaintItemNum",y => {
				if(y==NONE) {
					return null;
				}
				MaintItemWindowData maintItemWindowData=MaintItems.GetForWindow(y);
				OpenPmsDentalBusiness.MaintItem maintItem=maintItemWindowData.MaintItem??MaintItems.GetOne(y);
				return maintItemWindowData.ListMaintSteps.Select(z => "step "+z.ItemOrder+" "+z.MaintStepNum+" "+z.Description+" "+z.ImageFileName)
					.Concat(maintItemWindowData.ListMaintFields.Select(z => "field "+z.ItemOrder+" "+z.MaintFieldNum+" "+z.FieldName+" "+z.FieldType+" "+z.Unit+" "+z.HasMin+" "+z.ValueMin+" "+z.HasMax+" "+z.ValueMax+" "+z.IsRequired+" "+z.FailingAnswer))
					.Prepend("item "+maintItem.ItemName+" "+maintItem.Description+" "+maintItem.EquipmentNum+" "+maintItem.ScheduleType+" "+maintItem.IntervalCount+" "+maintItem.IntervalUnit+" "+maintItem.Weekdays+" "
						+maintItem.DateAnchor.ToShortDateString()+" "+maintItem.LeadDays+" "+maintItem.UserNumAssigned+" "+maintItem.UserGroupNumAssigned+" "+maintItem.IsHidden)
					.Append("due "+MaintSchedules.GetDueDate(maintItem,maintItemWindowData.ListMaintRecords,OpenPmsDentalBusiness.MaintWorkDays.GetCalendar(x.Now.Date)).ToShortDateString()).ToList();
			}));
			yield return Make("Clearinghouses, the clinics' rows",ApiOperations.ListClearinghouses,new[] { "Clearinghouses.GetAllNonHq" },x => new[] { Ask("whose they are, and the export path",() => Clearinghouses.GetAllNonHq()
				.Select(y => y.HqClearinghouseNum+" "+y.ClinicNum+" "+y.ExportPath).OrderBy(y => y,StringComparer.Ordinal).ToList()) });
			yield return Make("Clearinghouse of a clinic",ApiOperations.ListClearinghouses,new[] { "Clearinghouses.GetForClinic" },x => Clearinghouses.GetAllNonHq().Where(y => y.HqClearinghouseNum!=0).DistinctBy(y => (y.HqClearinghouseNum,y.ClinicNum)).Take(COUNT).Select(y => Ask(
				"ClearinghouseNum "+y.HqClearinghouseNum+", ClinicNum "+y.ClinicNum,() => {//what the API has of it: without the sign-in and what only a send needs
					Clearinghouse clearinghouse=Clearinghouses.GetForClinic(new Clearinghouse { ClearinghouseNum=y.HqClearinghouseNum },y.ClinicNum);
					return new List<string> { string.Join("|",clearinghouse.ClearinghouseNum,clearinghouse.ExportPath,clearinghouse.ResponsePath,clearinghouse.SenderName,clearinghouse.SenderTelephone,
						clearinghouse.IsClaimExportAllowed,clearinghouse.IsEraDownloadAllowed,clearinghouse.IsAttachmentSendAllowed,clearinghouse.CommBridge,clearinghouse.Eformat) };
				})));
			yield return Make("Edit Clearinghouse",ApiOperations.GetClearinghouseEdit,Array.Empty<string>(),x => GetNums(x,"clearinghouse","HqClearinghouseNum").Take(COUNT).Select(y => Ask("ClearinghouseNum "+y,() => ShowClearinghouse(y))));
			ReadTrial readTrialMerge=Make("Patients to merge",ApiOperations.GetFamilyModule,new[] { "PatientForMerge.Get" },x => GetNums(x,"patient","PatNum").Where(y => y!=NONE).Select(y => new ReadCase("PatNum "+y,() => {
				SecurityLogs.MakeLogEntry(EnumPermType.FamilyModule,y,"");//the program's own window writes none (the port note)
				return Show(PatientForMerge.Get(y));
			},() => Show(PatientForMerge.Get(y)))));
			readTrialMerge.Writes=new[] { EnumPermType.FamilyModule };
			readTrialMerge.IsLineEachTime=true;
			yield return readTrialMerge;
			yield return Make("Patients to merge, who they are",ApiOperations.GetPatientsToMerge,new[] { "PatientForMerge.GetShown" },x => Each(x,"patient","PatNum",y => y==NONE ? null : ShowWho(PatientForMerge.GetShown(y).PatientCur)));
			yield return Make("Database Maintenance, the checks",ApiOperations.ListMaintenanceChecks,new[] { "DatabaseMaintenances.GetForDisplay" },x => After(() => DatabaseMaintenances.GetForDisplay(GetCheckNames()),
				Ask("hidden, old and last run",() => DatabaseMaintenances.GetForDisplay(GetCheckNames()).FindAll(y => GetCheckNames().Contains(y.MethodName)).OrderBy(y => y.MethodName,StringComparer.Ordinal)
					.Select(y => y.MethodName+" "+y.IsHidden+" "+y.IsOld+" "+y.DateLastRun.ToString("yyyy-MM-dd HH:mm",CultureInfo.InvariantCulture)).ToList())));
			foreach((ApiOperation apiOperation,List<string> listChecks) in MaintenanceChecks.GetAll().Where(x => x.apiOperation.OperationId.StartsWith("run",StringComparison.Ordinal))) {//what each check says, by one of the areas alone
				List<string> listChecksAlone=listChecks.FindAll(x => MaintenanceChecks.GetOperations(x,DbmMode.Check).Count==1);
				if(listChecksAlone.Count==0) {
					continue;//supplies: only checks that go over every table
				}
				//Those that the window lists: not a Canadian one elsewhere, nor one for a patient alone
				yield return Make("Database Maintenance, "+apiOperation.OperationId,apiOperation,Array.Empty<string>(),x => listChecksAlone.Intersect(GetCheckNames()).Select(y => Ask(y,() => RunCheck(y))));
			}
			yield return Make("Database Maintenance, invalid characters",ApiOperations.CleanInvalidCharacters,new[] { "DatabaseMaintenances.InvalidCharsGdiScan" },x => new[] { Ask("every column but the wiki's",
				() => DatabaseMaintenances.InvalidCharsGdiScan(DatabaseMaintenances.GetInvalidCharTargets().Select(y => y.Label).Where(y => !y.StartsWith("wikipage.",StringComparison.Ordinal)).ToList())
					.Select(y => y.Label+" "+y.CountRows+" "+y.CountChars+" "+y.CountRowsSigned+" "+y.ListPreviews.Count).ToList()) });
			yield return Make("Database Maintenance, conversion payment dates",ApiOperations.ListConversionIncomeTransfers,new[] { "DatabaseMaintenances.GetConversionPaymentDateRows" },x => new[] {
				Ask("since 2000",() => DatabaseMaintenances.GetConversionPaymentDateRows(new DateTime(2000,1,1)).Select(y => string.Join("|",y.PayNum,y.PatNum,y.PayDate.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture),
					y.DateEntry.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture),y.CountSplits,y.CountSplitsConverted,y.CountSplitsAfterConversion,y.CountSplitsPayPlan,y.CountSplitsUnattached)).ToList()) });//without the name (the port note)
			yield return Make("Alert categories of a user",ApiOperations.ListAlertSubs,new[] { "AlertSubs.GetAllForUser" },x => Each(x,"alertsub","UserNum",y => AlertSubs.GetAllForUser(y))
				.Concat(Each(x,"alertsub","UserNum",y => AlertSubs.GetAllForUser(y,0),"headquarters")));
			yield return Make("CareCredit's numbers",ApiOperations.ListCareCreditMerchants,new[] { "CareCredit.GetMerchantStateByProv","ProviderClinics.GetProvNumsWithCareCreditMerchantNums" },x =>
				Each(x,"providerclinic","ProvNum",y => CareCredit.GetMerchantStateByProv(y,0).ToString()).Concat(EachClinic(x,y => ProviderClinics.GetProvNumsWithCareCreditMerchantNums(y).OrderBy(z => z).ToList())));
			yield return Make("the practice's terms for a dictation",ApiOperations.GetSpeechTranscriber,new[] { "SpeechPrompt.ReadTerms" },x => new[] { Ask("the terms, in their order",
				() => OpenPmsDentalBusiness.Api.Speech.SpeechPrompt.ReadTerms(ApiConnection.GetSession,hasPracticeTerms:true)) });
			#endregion Counts, uses and lists of their own
		}

		#region How they are made
		private static ReadTrial For(Func<bool> funcIsForUser,ReadTrial readTrial,Action<ReadShown>? actionAsShown=null) {
			readTrial.IsForUser=funcIsForUser;
			readTrial.AsShown=actionAsShown;
			return readTrial;
		}

		///<summary>Not what stands under the number 0: no window asks for that.</summary>
		private static bool IsOfARecord(ReadCase readCase) => !readCase.Name.EndsWith(" 0",StringComparison.Ordinal);

		private static bool IsThere(ReadCase readCase) => !readCase.Name.EndsWith(" "+NONE,StringComparison.Ordinal);

		///<summary>Without the number that no row has, for which nothing is asked of the API; that one alone where the data have no other.</summary>
		private static IEnumerable<ReadCase> ThoseThere(IEnumerable<ReadCase> enumerableReadCases) {
			List<ReadCase> listReadCases=enumerableReadCases.ToList();
			return listReadCases.Exists(IsThere) ? listReadCases.FindAll(IsThere) : listReadCases;
		}

		private static bool IsProvider() => Security.CurUser.ProvNum!=0;

		///<summary>The instructor whose evaluations the windows show to a user without the permission for all: the user. 0 for all.</summary>
		private static long OwnNum() => Evaluations.IsOwnOnly() ? Security.CurUser.ProvNum : 0;

		///<summary>For GetNums: the table, with the evaluations that the user sees.</summary>
		private static string EvaluationsSeen() => OwnNum()==0 ? "evaluation" : "evaluation WHERE InstructNum="+OwnNum();

		///<summary>As the main menu's Evaluations.</summary>
		private static bool SeesEvaluations() => Security.IsAuthorized(EnumPermType.AdminDentalEvaluations,true) || Providers.GetProv(Security.CurUser.ProvNum)?.IsInstructor==true;

		///<summary>columnsOrder: what the program's question sorts by; without it the question has no order.</summary>
		private static ReadTrial MakeRows<T>(string name,string[] arrayCovers,string columnsOrder,Func<ReadData,IEnumerable<ReadCase>> funcCases) where T:TableBase {
			ApiRowTable apiRowTable=ApiRowTables.Get<T>();
			return Make(name,apiRowTable.List!,arrayCovers,funcCases,columnsOrder:columnsOrder,columnsLeftOut:apiRowTable.NotServed.Keys.ToList());
		}

		private static ReadTrial Make(string name,ApiOperation apiOperation,string[] arrayCovers,Func<ReadData,IEnumerable<ReadCase>> funcCases,string key="",string columnsOrder="",List<string>? columnsLeftOut=null,EnumPermType? right=null) {
			return new ReadTrial("Setup, "+name) { Covers=arrayCovers,Operations=new[] { apiOperation },
				Rights=right!=null ? new[] { right.Value } : (apiOperation.Permission??"").Split(new[] { ',','|',' ' },StringSplitOptions.RemoveEmptyEntries).Select(x => Enum.Parse<EnumPermType>(x)).ToArray(),
				Cases=x => funcCases(x).Select(y => {
					y.Rules=new ReadRules { ColumnsLeftOut=columnsLeftOut??new List<string>() };
					if(key!="") {
						y.Rules.Keys[ReadResult.NAME]=key;
					}
					if(columnsOrder!="") {
						y.Rules.OrderColumns[ReadResult.NAME]=columnsOrder;
					}
					else {//the program's question asks for no order
						y.Rules.TablesWithoutOrder=new[] { ReadResult.NAME };
					}
					return y;
				}) };
		}

		///<summary>As many as one question takes, of those that the API serves, and one that no row has.</summary>
		private static List<string> GetSettingKeys() {
			IReadOnlyList<string> listLeftOut=ApiReferenceLists.Get(nameof(ForkSettings)).RowsLeftOut;
			using DataTable table=new DataConnection().GetTable("SELECT SettingKey FROM forksetting ORDER BY SettingKey");
			return table.Rows.Cast<DataRow>().Select(x => x[0].ToString()!).Where(x => !listLeftOut.Contains(x,StringComparer.OrdinalIgnoreCase) && ForkSettings.GetKeyProblem(x)=="")
				.Take(ForkSettings.PAIRS_MAX-1).Append("SampleSettingThatIsNotThere").ToList();
		}

		private static DataTable ShowSettings(List<string> listKeys) {
			DataTable table=new DataTable("Settings") { Columns={ "SettingKey","SettingValue" } };
			foreach(ForkSetting forkSetting in ForkSettings.GetRows(listKeys)) {
				table.Rows.Add(forkSetting.SettingKey,forkSetting.SettingValue);
			}
			return table;
		}

		private static DataTable ShowUser(Userod userod,bool hasBadge) {
			(string name,object? value)[] arrayValues={ (nameof(Userod.UserNum),userod.UserNum),(nameof(Userod.UserName),userod.UserName),(nameof(Userod.EmployeeNum),userod.EmployeeNum),
				(nameof(Userod.ClinicNum),userod.ClinicNum),(nameof(Userod.ProvNum),userod.ProvNum),(nameof(Userod.IsHidden),userod.IsHidden),(nameof(Userod.ClinicIsRestricted),userod.ClinicIsRestricted),
				(nameof(Userod.TaskListInBox),userod.TaskListInBox),(nameof(Userod.DomainUser),userod.DomainUser),(nameof(Userod.IsPasswordResetRequired),userod.IsPasswordResetRequired),
				(nameof(Userod.PasswordIsStrong),userod.PasswordIsStrong),(nameof(Userod.DateTFail),userod.DateTFail),(nameof(Userod.FailedAttempts),userod.FailedAttempts),
				(nameof(Userod.DateTLastLogin),userod.DateTLastLogin),("HasBadge",hasBadge) };
			DataTable table=new DataTable("User");
			arrayValues.ToList().ForEach(x => table.Columns.Add(x.name,typeof(object)));
			table.Rows.Add(arrayValues.Select(x => ApiLeftOut.IsNotKnown(userod,x.name) ? ReadTable.NOT_KNOWN : x.value??"").ToArray());
			return table;
		}

		private static List<string> ShowTabs(string group) {
			return DashboardLayouts.GetDashboardLayout(group).SelectMany(x => x.Cells.Select(y => string.Join("|","cell",y.DashboardCellNum,y.DashboardLayoutNum,y.CellRow,y.CellColumn,y.CellType,y.CellSettings,
					y.LastQueryTime.ToString("s",CultureInfo.InvariantCulture),y.LastQueryData,y.RefreshRateSeconds))
				.Prepend(string.Join("|",x.DashboardLayoutNum,x.UserNum,x.UserGroupNum,x.DashboardTabName,x.DashboardTabOrder,x.DashboardRows,x.DashboardColumns,x.DashboardGroupName))).ToList();
		}

		private static ReadCase Ask(string name,Func<object?> func) {
			return new ReadCase(name,func);
		}

		///<summary>The program's own list stores the rows that are missing when it is opened for the first time; through the API nothing is stored by reading (the port note). So they are stored before the reads are compared.</summary>
		private static IEnumerable<ReadCase> After(Action action,params ReadCase[] arrayReadCases) {
			action();
			return arrayReadCases;
		}

		private static List<long> GetNums(ReadData readData,string tableName,string column) {
			return readData.GetNums("SELECT DISTINCT "+column+" FROM "+tableName+" ORDER BY "+column+" DESC LIMIT "+COUNT).Append(NONE).ToList();
		}

		///<summary>By some numbers that the data have, and one that they have not.</summary>
		private static IEnumerable<ReadCase> Each(ReadData readData,string tableName,string column,Func<long,object?> func,string word="") {
			return GetNums(readData,tableName,column).Select(x => new ReadCase((word==""?"":word+", ")+column+" "+x,() => func(x)));
		}

		///<summary>Without the number that is not there: the service says that it is gone, where the database has nothing (the port note).</summary>
		private static object ShowSlots(long mountDefNum) {
			List<MountItemDef> listMountItemDefs=MountItemDefs.GetForMountDef(mountDefNum);
			List<MountItemDefGuide> listMountItemDefGuides=ApiRouting.IsReadRouted(ApiArea.SetupLists) ? OpenPmsDentalBusiness.Api.SetupLists.MountDefReads.Read(mountDefNum).listMountItemDefGuides
				: MountItemDefGuides.GetForMountItemDefs(listMountItemDefs.Select(x => x.MountItemDefNum).ToList());
			return listMountItemDefs.Select(x => {
				MountItemDefGuide? mountItemDefGuide=listMountItemDefGuides.Find(y => y.MountItemDefNum==x.MountItemDefNum);
				return string.Join(" | ",new object[] { x.MountItemDefNum,x.MountDefNum,x.Xpos,x.Ypos,x.Width,x.Height,x.ItemOrder,x.RotateOnAcquire,x.ToothNumbers,x.TextShowing,x.FontSize.ToString(CultureInfo.InvariantCulture),
					mountItemDefGuide==null ? "no guide" : mountItemDefGuide.MountItemDefGuideNum+", "+mountItemDefGuide.GuideLabel+", "+mountItemDefGuide.IsMirror+", "+mountItemDefGuide.SlotKind });
			}).ToList();
		}

		private static IEnumerable<ReadCase> EachThere(ReadData readData,string tableName,string column,Func<long,object?> func,string word="") {
			return Each(readData,tableName,column,func,word).Where(x => !x.Name.EndsWith(" "+NONE,StringComparison.Ordinal));
		}

		private static IEnumerable<ReadCase> EachClinic(ReadData readData,Func<long,object?> func,string word="") {
			return readData.GetClinicNums().Select(x => new ReadCase((word==""?"":word+", ")+"ClinicNum "+x,() => func(x)));
		}

		private static List<string> GetTexts(string command) {
			using DataTable table=new DataConnection().GetTable(command+" LIMIT "+COUNT);
			return table.Rows.Cast<DataRow>().Select(x => x[0].ToString()!).ToList();
		}

		///<summary>By their place: a name in the report has numbers and dates only.</summary>
		private static IEnumerable<ReadCase> EachText(string command,Func<string,object?> func,string word="") {
			return GetTexts(command).Select((x,i) => new ReadCase((word==""?"":word+", ")+"text "+(i+1),() => func(x)));
		}

		///<summary>A user who is limited to clinics gets the numbers of those clinics and those of no clinic (the port note).</summary>
		private static List<ProviderClinic> Seen(ReadData readData,List<ProviderClinic> listProviderClinics) {
			return readData.User.ClinicIsRestricted ? listProviderClinics.FindAll(x => x.ClinicNum==0 || readData.GetClinicNums().Contains(x.ClinicNum)) : listProviderClinics;
		}

		///<summary>A table that its window reads as text only: the kind of a column, and nothing instead of an empty text, make no difference there.</summary>
		private static DataTable AsText(DataTable table,string columnNotShown="") {
			DataTable tableText=new DataTable();
			List<string> listColumns=table.Columns.Cast<DataColumn>().Select(x => x.ColumnName).Where(x => x!=columnNotShown).ToList();
			listColumns.ForEach(x => tableText.Columns.Add(x));
			foreach(DataRow dataRow in table.Rows) {
				tableText.Rows.Add(listColumns.Select(x => (object)dataRow[x].ToString()!).ToArray());
			}
			return tableText;
		}

		///<summary>A clinic of -1 in an old row is told as none (the port note).</summary>
		private static List<ClockEvent> WithoutNegativeClinics(List<ClockEvent> listClockEvents) {
			listClockEvents.FindAll(x => x.ClinicNum<0).ForEach(x => x.ClinicNum=0);
			return listClockEvents;
		}

		///<summary>Student Requirements opens only for a user who is a provider: an instructor sees every student, a student only what is theirs.</summary>
		private static IEnumerable<ReadCase> GetStudents(ReadData readData) {
			Provider? provider=Providers.GetProv(readData.User.ProvNum);
			if(provider==null) {
				return new[] { Ask("the user is no provider",() => null) };
			}
			return provider.IsInstructor ? Each(readData,"provider","ProvNum",x => ReqStudents.RefreshOneStudent(x)) : new[] { Ask("ProvNum "+provider.ProvNum,() => ReqStudents.RefreshOneStudent(provider.ProvNum)) };
		}

		private static List<string> GetCheckNames() {
			return DatabaseMaintenances.GetMethodsForDisplay(0).Select(x => x.Name).ToList();
		}

		///<summary>The text of a check that only looks: the program's own, or the service's. Line breaks and blanks beside each other are one blank.</summary>
		private static string RunCheck(string checkName) {
			return string.Join(" ",GetCheckText(checkName).Split(new[] { ' ','\r','\n','\t' },StringSplitOptions.RemoveEmptyEntries));
		}

		private static string GetCheckText(string checkName) {
			if(MaintenanceChecks.IsOn()) {
				return MaintenanceChecks.Run(checkName,DbmMode.Check,verbose:true);
			}
			System.Reflection.MethodInfo methodInfo=typeof(DatabaseMaintenances).GetMethod(checkName)!;
			object[] arrayParameters=new object[] { true,DbmMode.Check };
			return (string)methodInfo.Invoke(null,methodInfo.GetParameters().Length>2 ? arrayParameters.Append(0L).ToArray() : arrayParameters)!;
		}

		private static string ShowWho(Patient patient) {
			return patient.PatNum+" "+patient.GetNameFLFormal()+", preferred "+patient.Preferred+", "+patient.Birthdate.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);
		}

		///<summary>What Edit Clearinghouse opens with; of a password only whether there is one.</summary>
		private static List<string> ShowClearinghouse(long clearinghouseNum) {
			Clearinghouse clearinghouseHq=Clearinghouses.GetClearinghouse(clearinghouseNum);
			List<Clearinghouse> listClinics;
			if(ClearinghouseCalls.IsReadOn()) {
				(clearinghouseHq,listClinics)=ClearinghouseCalls.GetEdit(clearinghouseNum);
			}
			else {
				listClinics=Clearinghouses.GetAllNonHq().FindAll(x => x.HqClearinghouseNum==clearinghouseNum);
			}
			//Of some values the answer says only that they are stored.
			string IsThere(string? text) => string.IsNullOrWhiteSpace(text) ? "" : "stored";
			return listClinics.OrderBy(x => x.ClinicNum).Prepend(clearinghouseHq).Select(x => string.Join("|",x.ClinicNum,x.Description,x.Payors,x.Eformat,x.CommBridge,x.ModemPort,IsThere(x.ISA02),IsThere(x.ISA04),x.ISA05,x.ISA07,x.ISA08,
				x.ISA15,x.GS03,x.SeparatorData,x.ISA16,x.SeparatorSegment,x.LoginID,x.ExportPath,x.ResponsePath,x.ClientProgram,IsThere(x.LocationID),x.SenderTIN,x.SenderName,x.SenderTelephone,x.IsClaimExportAllowed,
				x.IsEraDownloadAllowed,x.IsAttachmentSendAllowed,x.EnableXConnect,string.IsNullOrEmpty(x.Password) ? "" : "a password")).ToList();
		}

		///<summary>Without the birth date, which is for ShowWho.</summary>
		private static string Show(PatientForMerge patientForMerge) {
			return patientForMerge.PatientCur.GetNameFLFormal()+", insurance "+patientForMerge.HasInsurance+", discount plan "+patientForMerge.HasDiscountPlan+", moved "+patientForMerge.CountMoved+", "
				+string.Join(", ",patientForMerge.ListPatFields.OrderBy(x => x.FieldName,StringComparer.Ordinal).ThenBy(x => x.PatFieldNum).Select(x => x.FieldName+"="+x.FieldValue));
		}

		///<summary>The names are in the order of the name through the API (the port note).</summary>
		private static List<string> Sort((List<string>? listOne,List<string>? listOther) names) {
			return (names.listOne??new List<string>()).OrderBy(x => x,StringComparer.Ordinal).Append("").Concat((names.listOther??new List<string>()).OrderBy(x => x,StringComparer.Ordinal)).ToList();
		}
		#endregion How they are made
	}
}
