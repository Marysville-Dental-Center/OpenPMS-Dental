// The EHR windows: counted events, care plans, encounters, interventions, observations, amendments, the lists of the setup, orders, vaccines, lab orders and medical labs with their messages,
// imported codes, and what a form or a message brings into the health history.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.HL7;
using UnitTestsCore;
using static ApiTrialTests.Actions.ClinicalRows;
using static ApiTrialTests.Actions.ClinicalWindows;
using static ApiTrialTests.WindowParts;

namespace ApiTrialTests.Actions {
	public static class ClinicalEhrActions {
		///<summary>SNOMED CT: ex-smoker, one of the statuses of who does not use tobacco.</summary>
		private const string EX_SMOKER="8517006";
		private const string NUTRITION="11816003";
		private const string WEIGHT="304549008";
		///<summary>A root of the examples of HL7, of no organization.</summary>
		private const string OID="2.16.840.1.113883.19.5";

		public static readonly TrialAction[] Actions=new[] {
			#region Counted events
			new TrialAction("The use of tobacco is assessed in the smoking window",ArrangeSmoking,x => Show(x,new FormEhrPatientSmoking { PatCur=GetPatient(x) },form => {
				Get<RadioButton>(form,"radioAllStatuses").Checked=true;
				int index=Get<List<EhrCode>>(form,"_listTobaccoStatuses").FindIndex(y => y.CodeValue==EX_SMOKER);
				if(index<0) {
					x.Say("Not in the list","comboTobaccoStatus");
					return;
				}
				Get<System.Windows.Forms.ComboBox>(form,"comboTobaccoStatus").SelectedIndex=index;
				Press(form,"butAssessed_Click");
				x.Say("Assessments",Get<GridOD>(form,"gridAssessments").ListGridRows.Count);
			})) { OpenToAnybody=new[] { "createEhrMeasureEvent" } },//no permission is asked for counting
			new TrialAction("The smoking status of a patient is changed",ArrangeSmoking,x => Show(x,new FormEhrPatientSmoking { PatCur=GetPatient(x) },form => {
				Get<System.Windows.Forms.ComboBox>(form,"comboSmokeStatus").SelectedIndex=2;
				Press(form,"butSave_Click");
			})),
			new TrialAction("An assessment of the use of tobacco gets more words",ArrangeAssessment,x => EditEvent(x,form => {
				Type(form,"textMoreInfo","Stopped last year");
				Type(form,"textTobaccoDesireToQuit","7");
				Type(form,"textTobaccoStartDate",DateTime.Today.AddYears(-10).ToShortDateString());
				Press(form,"butSave_Click");
			})) {
				User=TrialUser.Administrator,OpenToAnybody=new[] { "updateEhrMeasureEvent" },
			},
			new TrialAction("An assessment of the use of tobacco is deleted in its window",ArrangeAssessment,x => EditEvent(x,form => Press(form,"butDelete_Click"))) {
				User=TrialUser.Administrator,
			},
			new TrialAction("An electronic copy is asked for",StartEhr,x => Show(x,new FormEhrElectronicCopy { PatCur=GetPatient(x) },form => Press(form,"butRequest_Click"))) { OpenToAnybody=new[] { "createEhrMeasureEvent" } },
			new TrialAction("A reminder of a rule is sent",x => {
				StartEhr(x);
				AddDiseaseDefs(x);
				DiseaseT.CreateDisease(x.Keys["patient"],x.Keys["asthma"],DateTime.Today.AddYears(-1));
				AddReminderRule(EhrCriterion.Problem,x.Keys["asthma"]);
			},x => Show(x,new FormEhrReminders { PatCur=GetPatient(x) },form => {
				GridOD gridMain=Get<GridOD>(form,"gridMain");
				x.Say("Reminders",gridMain.ListGridRows.Count);
				if(gridMain.ListGridRows.Count>0) {
					gridMain.SetSelected(0,true);
				}
				Press(form,"butSend_Click");
			})) { OpenToAnybody=new[] { "createEhrMeasureEvent" } },
			new TrialAction("A reconciled list of medications is counted",StartEhr,x => Show(x,new FormMedicationReconcile { PatientCur=GetPatient(x) },form => Press(form,"butAddEvent_Click"))) { OpenToAnybody=new[] { "createEhrMeasureEvent" } },
			DeleteEvent("A request for an electronic copy is deleted from its list",EhrMeasureEventType.ElectronicCopyRequested,x => new FormEhrElectronicCopy { PatCur=x },"gridMain"),
			DeleteEvent("A provided clinical summary is deleted from its list",EhrMeasureEventType.ClinicalSummaryProvidedToPt,x => new FormEhrClinicalSummary { PatCur=x },"gridEHRMeasureEvents"),
			DeleteEvent("Provided education is deleted from its list",EhrMeasureEventType.EducationProvided,x => new FormEhrEduResourcesPat { patCur=x },"gridProvided"),
			DeleteEvent("A sent reminder is deleted from its list",EhrMeasureEventType.ReminderSent,x => new FormEhrReminders { PatCur=x },"gridProvided"),
			DeleteEvent("A provided summary of care is deleted from its list",EhrMeasureEventType.SummaryOfCareProvidedToDr,x => new FormEhrSummaryOfCare { PatCur=x },"gridSent"),
			DeleteEvent("A counted reconciliation of the medications is deleted from its list",EhrMeasureEventType.MedicationReconcile,x => new FormMedicationReconcile { PatientCur=x },
				"gridReconcileEvents"),
			new TrialAction("A received summary of care is stored",StartEhr,x => {
				//as the window does after the file is picked
				EhrSummaryCcd ehrSummaryCcd=new EhrSummaryCcd { ContentSummary="<ClinicalDocument><title>Summary of \"care\" &amp; more</title></ClinicalDocument>",DateSummary=DateTime.Today,
					PatNum=x.Keys["patient"] };
				x.Say("Saved",ClinicalL.TrySave(() => EhrSummaryCcds.Insert(ehrSummaryCcd)));
			}),
			#endregion Counted events

			#region Care plans, encounters, interventions
			new TrialAction("A care plan is added",ArrangeCarePlan,x => Show(x,new FormEhrCarePlanEdit(new EhrCarePlan { IsNew=true,PatNum=x.Keys["patient"],DatePlanned=DateTime.Today }),form => {
				Set(form,"_snomedGoal",Snomeds.GetByCode(NUTRITION));
				Type(form,"textInstructions","Less sugar between meals");
				Press(form,"butSave_Click");
			})),
			new TrialAction("A care plan gets other instructions",ArrangeCarePlan,x => Show(x,new FormEhrCarePlanEdit(OpenPmsDentalBusiness.Crud.EhrCarePlanCrud.SelectOne(x.Keys["care plan"])),form => {
				Type(form,"textInstructions","No sugar at all");
				Type(form,"textDate",DateTime.Today.AddDays(-2).ToShortDateString());
				Press(form,"butSave_Click");
			})),
			new TrialAction("A care plan is deleted",ArrangeCarePlan,x => Show(x,new FormEhrCarePlanEdit(OpenPmsDentalBusiness.Crud.EhrCarePlanCrud.SelectOne(x.Keys["care plan"])),form => Press(form,"butDelete_Click"))),
			new TrialAction("An encounter is added",ArrangeEncounter,x => Show(x,new FormEncounterEdit(MakeEncounter(x)),form => {
				Type(form,"textNote","Came with a parent");
				Press(form,"butSave_Click");
			})),
			new TrialAction("An encounter gets another date",ArrangeEncounter,x => Show(x,new FormEncounterEdit(Encounters.GetOne(x.Keys["encounter"])),form => {
				Type(form,"textDateEnc",DateTime.Today.AddDays(-3).ToShortDateString());
				Press(form,"butSave_Click");
			})),
			new TrialAction("An encounter is deleted",ArrangeEncounter,x => Show(x,new FormEncounterEdit(Encounters.GetOne(x.Keys["encounter"])),form => Press(form,"butDelete_Click"))),
			new TrialAction("Encounters are made of the completed procedures",x => {
				ArrangeEncounter(x);
				Prefs.UpdateString(PrefName.CQMDefaultEncounterCodeValue,"185349003");
				Prefs.UpdateString(PrefName.CQMDefaultEncounterCodeSystem,"SNOMEDCT");
				Prefs.RefreshCache();
				Patient patient=GetPatient(x);
				ProcedureT.CreateProcedure(patient,"D0120",ProcStat.C,"",50,procDate:DateTime.Today.AddDays(-700));
				ProcedureT.CreateProcedure(patient,"D1110",ProcStat.C,"",80,procDate:DateTime.Today.AddDays(-700));
				ProcedureT.CreateProcedure(patient,"D0120",ProcStat.C,"",50,procDate:DateTime.Today.AddDays(-690));
				ProcedureT.CreateProcedure(patient,"D0120",ProcStat.TP,"",50,procDate:DateTime.Today.AddDays(-695));
			},x => Show(x,new FormEncounterTool { EncCodeValue="185349003",EncCodeSystem="SNOMEDCT",CodeDescription="Encounter for check up" },form => {
				Type(form,"textDateStart",DateTime.Today.AddDays(-701).ToShortDateString());
				Type(form,"textDateEnd",DateTime.Today.AddDays(-689).ToShortDateString());
				Press(form,"butRun_Click");
			})) { User=TrialUser.Administrator,Permission=EnumPermType.Setup },
			new TrialAction("An intervention is added",ArrangeIntervention,x => Show(x,new FormInterventionEdit { IsAllTypes=true,IsSelectionMode=true,InterventionCur=new Intervention { IsNew=true,
				PatNum=x.Keys["patient"],ProvNum=x.Keys["provider"],DateEntry=DateTime.Today } },form => {
				int index=Get<List<EhrCode>>(form,"_listEhrCodes").FindIndex(y => y.CodeValue==NUTRITION);
				if(index<0) {
					x.Say("Not in the list","gridMain");
					return;
				}
				Get<GridOD>(form,"gridMain").SetSelected(index,true);
				Type(form,"textNote","Talked about sugar");
				Press(form,"butSave_Click");
			})),
			new TrialAction("An intervention is declined after all",ArrangeIntervention,x => EditIntervention(x,form => {
				Get<OpenPmsDental.UI.CheckBox>(form,"checkPatientDeclined").Checked=true;
				Type(form,"textNote","Not now");
				Press(form,"butSave_Click");
			})),
			new TrialAction("An intervention is deleted",ArrangeIntervention,x => EditIntervention(x,form => Press(form,"butDelete_Click"))),
			#endregion Care plans, encounters, interventions

			#region Observations and amendments
			new TrialAction("An observation is added to an appointment",ArrangeObservation,x => InObservations(x,form => {
				Answer(x,nameof(FormEhrAptObsEdit),y => {
					Get<System.Windows.Forms.ComboBox>(y,"comboObservationQuestion").SelectedIndex=(int)EhrAptObsIdentifier.TriageNote;
					Get<OpenPmsDental.UI.ListBox>(y,"listValueType").SelectedIndex=(int)EhrAptObsType.Text;
					Type(y,"textValue","Pain since Monday");
					Press(y,"butSave_Click");
				});
				Press(form,"butAdd_Click");
			})),
			new TrialAction("An observation of an appointment is changed",ArrangeObservation,x => EditObservation(x,y => {
				Type(y,"textValue","Pain for a week");
				Press(y,"butSave_Click");
			})),
			new TrialAction("An observation of an appointment is deleted",ArrangeObservation,x => EditObservation(x,y => Press(y,"butDelete_Click"))),
			new TrialAction("An amendment is added",ArrangeAmendment,x => InAmendments(x,form => {
				Answer(x,nameof(FormEhrAmendmentEdit),y => {
					Get<System.Windows.Forms.ComboBox>(y,"comboSource").SelectedIndex=(int)AmendmentSource.Patient;
					Type(y,"textSourceName","The patient's mother");
					Type(y,"textDescription","The allergy is to latex");
					Type(y,"textDateReq",DateTime.Today.AddDays(-4).ToString());
					Press(y,"butSave_Click");
				});
				Press(form,"butAdd_Click");
			})),
			new TrialAction("A new amendment is given up",ArrangeAmendment,x => {
				InAmendments(x,form => {
					Answer(x,nameof(FormEhrAmendmentEdit),y => y.DialogResult=DialogResult.Cancel);
					Press(form,"butAdd_Click");
				});
			}) { ChangesNothing="the amendment the window made goes with Cancel" },
			new TrialAction("An amendment is accepted",ArrangeAmendment,x => EditAmendment(x,y => {
				Get<OpenPmsDental.UI.ListBox>(y,"listAmdStatus").SelectedIndex=1;
				Type(y,"textDateAcc",DateTime.Today.AddDays(-1).ToString());
				Press(y,"butSave_Click");
			})),
			new TrialAction("An amendment is denied",ArrangeAmendment,x => EditAmendment(x,y => {
				Get<OpenPmsDental.UI.ListBox>(y,"listAmdStatus").SelectedIndex=2;
				Type(y,"textDateAcc",DateTime.Today.AddDays(-1).ToString());
				Press(y,"butSave_Click");
			})),
			new TrialAction("An amendment is deleted",ArrangeAmendment,x => EditAmendment(x,y => Press(y,"butDelete_Click"))),
			new TrialAction("An amendment gets a scanned page",ArrangeAmendment,x => ReplaceAmendmentFile(x,Color.White)),
			new TrialAction("The scanned page of an amendment is replaced",ArrangeAmendmentFile,x => ReplaceAmendmentFile(x,Color.Red)),
			new TrialAction("The scanned page of an amendment is deleted",ArrangeAmendmentFile,x => {
				EhrAmendment ehrAmendment=EhrAmendments.GetOne(x.Keys["amendment"]);
				x.Say("Saved",ClinicalL.TrySave(() => EobAmendmentFiles.DeleteAmendmentFile(ehrAmendment)));
			}),
			new TrialAction("An amendment with a scanned page is deleted",ArrangeAmendmentFile,x => EditAmendment(x,y => Press(y,"butDelete_Click"))),
			#endregion Observations and amendments

			#region Lists of the setup
			InSetup("A rule of the decision support is added",ArrangeTrigger,x => Show(x,new FormCdsTriggerEdit { IsNew=true,EhrTriggerCur=MakeTrigger("") },form => {
				Type(form,"textDescription","Trial asthma and latex");
				Type(form,"textInstruction","Ask about the spray");
				Type(form,"textBibliography","Example Journal, page 7");
				PickProblem(x,"asthma");
				Press(form,"butAddProblem_Click");
				Press(form,"butSave_Click");
			})),
			InSetup("A rule of the decision support needs every condition",ArrangeTrigger,x => Show(x,new FormCdsTriggerEdit { EhrTriggerCur=GetTrigger(x) },form => {
				Get<OpenPmsDental.UI.ComboBox>(form,"comboCardinality").SelectedIndex=(int)MatchCardinality.All;
				Type(form,"textInstruction","Ask about the spray and the gloves");
				Press(form,"butSave_Click");
			})),
			new TrialAction("A rule of the decision support is deleted",x => {
				ArrangeTrigger(x);
				x.Kept["trigger"]=GetTrigger(x);
			},x => Show(x,new FormCdsTriggerEdit { EhrTriggerCur=GetTrigger(x) },form => Press(form,"butDelete_Click"))) { User=TrialUser.Administrator,Permission=EnumPermType.Setup,
				ChangeBack=x => OpenPmsDentalBusiness.Crud.EhrTriggerCrud.Insert((EhrTrigger)x.Kept["trigger"],true) },//the service looks for the rule before it asks for the right
			InSetup("A reminder rule is added",ArrangeReminderRule,x => Show(x,new FormReminderRuleEdit { IsNew=true,ReminderRuleCur=new ReminderRule { CriterionValue="",Message="" } },form => {
				Get<OpenPmsDental.UI.ComboBox>(form,"comboReminderCriterion").SelectedIndex=(int)EhrCriterion.Age;
				Type(form,"textCriterionValue","<18");
				Type(form,"textReminderMessage","Bring a parent");
				Press(form,"butSave_Click");
			})),
			InSetup("A reminder rule gets another message",ArrangeReminderRule,x => Show(x,new FormReminderRuleEdit { ReminderRuleCur=OpenPmsDentalBusiness.Crud.ReminderRuleCrud.SelectOne(x.Keys["rule"]) },form => {
				Type(form,"textReminderMessage","Ask about it twice a year");
				Press(form,"butSave_Click");
			})),
			InSetup("A reminder rule is deleted",ArrangeReminderRule,x => Show(x,new FormReminderRuleEdit { ReminderRuleCur=OpenPmsDentalBusiness.Crud.ReminderRuleCrud.SelectOne(x.Keys["rule"]) },form => Press(form,"butDelete_Click"))),
			InSetup("An educational resource of a problem is added",ArrangeEduResource,x => Show(x,new FormEduResourceEdit { IsNew=true,EduResourceCur=new EduResource {
				DiseaseDefNum=x.Keys["diabetes"] } },form => {
				Type(form,"textUrl","https://www.example.com/diabetes");
				Press(form,"butSave_Click");
			})),
			InSetup("An educational resource of a lab result is added",ArrangeEduResource,x => Show(x,new FormEduResourceEdit { IsNew=true,EduResourceCur=new EduResource() },form => {
				Type(form,"textLabResultsID","2345-7");
				Type(form,"textLabTestName","Glucose");
				Type(form,"textCompareValue",">120");
				Type(form,"textUrl","https://www.example.com/glucose");
				Press(form,"butSave_Click");
			})),
			InSetup("An educational resource gets another address",ArrangeEduResource,x => Show(x,new FormEduResourceEdit { EduResourceCur=OpenPmsDentalBusiness.Crud.EduResourceCrud.SelectOne(x.Keys["resource"]) },form => {
				Type(form,"textUrl","https://www.example.com/asthma/children");
				Press(form,"butSave_Click");
			})),
			InSetup("An educational resource is deleted",ArrangeEduResource,x => Show(x,new FormEduResourceEdit { EduResourceCur=OpenPmsDentalBusiness.Crud.EduResourceCrud.SelectOne(x.Keys["resource"]) },form => {
				Press(form,"butDelete_Click");
			})),
			InSetup("A vaccine is added to the practice's list",ArrangeVaccineLists,x => Show(x,new FormVaccineDefEdit { IsNew=true,VaccineDefCur=new VaccineDef() },form => {
				Answer(x,nameof(FormCvxs),y => {
					Type(y,"textCode","115");
					Press(y,"butSearch_Click");
					Select<Cvx>(x,y,"gridMain",z => z.CvxCode=="115");
					Press(y,"butOK_Click");
				});
				Press(form,"butCvxSelect_Click");
				Get<OpenPmsDental.UI.ComboBox>(form,"comboManufacturer").SelectedIndex=DrugManufacturers.GetDeepCopy().FindIndex(y => y.DrugManufacturerNum==x.Keys["manufacturer"]);
				Press(form,"butSave_Click");
			})),
			InSetup("A vaccine of the practice's list gets another name",ArrangeVaccineLists,x => Show(x,new FormVaccineDefEdit { VaccineDefCur=GetVaccineDef(x,"vaccine") },form => {
				Type(form,"textVaccineName","Trial influenza, high dose");
				Press(form,"butSave_Click");
			})),
			InSetup("A vaccine of the practice's list is deleted",ArrangeVaccineLists,x => Show(x,new FormVaccineDefEdit { VaccineDefCur=GetVaccineDef(x,"vaccine") },form => Press(form,"butDelete_Click"))),
			InSetup("A vaccine of the practice's list that a patient had is deleted",ArrangeVaccine,x => Show(x,new FormVaccineDefEdit { VaccineDefCur=GetVaccineDef(x,"vaccine") },form => {
				Press(form,"butDelete_Click");
			}),"it is in use, so the window refuses"),
			InSetup("A manufacturer is added",ArrangeVaccineLists,x => ShowFrm(x,new FrmDrugManufacturerEdit { IsNew=true,DrugManufacturerCur=new DrugManufacturer() },form => {
				Type(form,"textManufacturerName","Example Biologics");
				Type(form,"textManufacturerCode","EXB");
				Press(form,"butSave_Click");
			})),
			InSetup("A manufacturer gets another name",ArrangeVaccineLists,x => ShowFrm(x,new FrmDrugManufacturerEdit { DrugManufacturerCur=GetManufacturer(x) },form => {
				Type(form,"textManufacturerName","Example Vaccines Inc.");
				Press(form,"butSave_Click");
			})),
			InSetup("A manufacturer that has a vaccine is deleted",ArrangeVaccineLists,x => ShowFrm(x,new FrmDrugManufacturerEdit { DrugManufacturerCur=GetManufacturer(x) },form => {
				Press(form,"butDelete_Click");
			}),"it is in use, so the window refuses"),
			InSetup("A manufacturer is deleted",x => {
				ArrangeVaccineLists(x);
				DataCore.NonQ("DELETE FROM vaccinedef WHERE VaccineDefNum="+POut.Long(x.Keys["vaccine"]));
				VaccineDefs.RefreshCache();
			},x => ShowFrm(x,new FrmDrugManufacturerEdit { DrugManufacturerCur=GetManufacturer(x) },form => Press(form,"butDelete_Click"))),
			InSetup("A unit is added",ArrangeVaccineLists,x => ShowFrm(x,new FrmDrugUnitEdit { IsNew=true,DrugUnitCur=new DrugUnit() },form => {
				Type(form,"textUnitIdentifier","trial-ug");
				Type(form,"textUnitText","microgram");
				Press(form,"butSave_Click");
			})),
			InSetup("A unit gets another text",ArrangeVaccineLists,x => ShowFrm(x,new FrmDrugUnitEdit { DrugUnitCur=GetUnit(x) },form => {
				Type(form,"textUnitText","milliliter (cc)");
				Press(form,"butSave_Click");
			})),
			InSetup("A unit is deleted",ArrangeVaccineLists,x => ShowFrm(x,new FrmDrugUnitEdit { DrugUnitCur=GetUnit(x) },form => Press(form,"butDelete_Click"))),
			InSetup("A unit that a vaccine was given in is deleted",ArrangeVaccine,x => ShowFrm(x,new FrmDrugUnitEdit { DrugUnitCur=GetUnit(x) },form => Press(form,"butDelete_Click")),"it is in use, so the window refuses"),
			InSetup("A provider's first EHR key is entered",x => {
				ArrangeProviderKey(x);
				DataCore.NonQ("DELETE FROM ehrprovkey");
			},x => Show(x,new FormEhrProviderKeyEdit(new EhrProvKey { IsNew=true,LName="",FName="",ProvKey="",Notes="" }),form => {
				Type(form,"textLName","Trialkey");
				Type(form,"textFName","Kim");
				Type(form,"textYear","26");
				Type(form,"textKey","Made up for the trial");
				Press(form,"butSave_Click");
			})),
			InSetup("A provider's EHR key gets another year",ArrangeProviderKey,x => Show(x,new FormEhrProviderKeyEdit(OpenPmsDentalBusiness.Crud.EhrProvKeyCrud.SelectOne(x.Keys["key"])),form => {
				Type(form,"textYear","27");
				Press(form,"butSave_Click");
			})),
			InSetup("A provider's EHR key is deleted",ArrangeProviderKey,x => Show(x,new FormEhrProviderKeyEdit(OpenPmsDentalBusiness.Crud.EhrProvKeyCrud.SelectOne(x.Keys["key"])),form => Press(form,"butDelete_Click"))),
			new TrialAction("Two users get other rights in the decision support",x => {
				StartEhr(x);
				CDSPermissions.GetAll();//makes the missing rows
			},x => Show(x,new FormCDSSetup(),form => {
				ToggleRight(form,TrialUser.FrontDesk,2);
				ToggleRight(form,TrialUser.FrontDesk,3);
				ToggleRight(form,TrialUser.OneClinic,4);
				Press(form,"butSave_Click");
			})) { User=TrialUser.Administrator,Permission=EnumPermType.SecurityAdmin,ChangeBack=TakeEditCds },
			new TrialAction("A user without a row gets rights in the decision support",x => {
				StartEhr(x);
				CDSPermissions.GetAll();
				DataCore.NonQ("DELETE FROM cdspermission WHERE UserNum="+POut.Long(Userods.GetUserByName(TrialUser.NoPermission,false).UserNum));
			},x => Show(x,new FormCDSSetup(),form => {
				ToggleRight(form,TrialUser.NoPermission,3);
				Press(form,"butSave_Click");
			})) { User=TrialUser.Administrator,Permission=EnumPermType.SecurityAdmin,ChangeBack=TakeEditCds },
			InSetup("The practice's identifier for lab orders is entered",x => {
				StartEhr(x);
				SetOids();
			},x => Show(x,new FormOIDRegistryInternal(),form => {
				Answer(x,nameof(InputBox),y => {
					InputText(y,OID+".77");
					Press(y,"butOK_Click");
				});
				int row=Get<List<OIDInternal>>(form,"_listOIDInternals").FindIndex(y => y.IDType==IdentifierType.LabOrder);
				Press(form,"gridMain_CellDoubleClick",form,At(2,row));
				Press(form,"butSave_Click");
			})),
			InSetup("The export of summaries is turned off",x => {//as ExportSetting made it
				StartEhr(x);
				DataCore.NonQ("UPDATE hieclinic SET IsEnabled=1");
				KeepExportTime(x);
			},SaveHieSetup),
			//After it, so that the setting is on again for what follows.
			InSetup("The export of summaries is turned on",x => {
				StartEhr(x);
				KeepExportTime(x);
				DataCore.NonQ("DELETE FROM hieclinic");
			},SaveHieSetup),
			#endregion Lists of the setup

			#region Orders and panels
			new TrialAction("A lab order is written in the chart",ArrangeOrders,x => Show(x,new FormEhrMedicalOrderLabEdit { IsNew=true,MedOrderCur=MakeOrder(x,MedicalOrderType.Laboratory) },form => {
				Type(form,"textDescription","Blood sugar");
				Press(form,"butSave_Click");
			})),
			new TrialAction("A lab order in the chart is discontinued",ArrangeOrders,x => Show(x,new FormEhrMedicalOrderLabEdit { MedOrderCur=MedicalOrders.GetOne(x.Keys["lab"]) },form => {
				Type(form,"textDescription","Blood sugar, fasting");
				Get<OpenPmsDental.UI.CheckBox>(form,"checkIsDiscontinued").Checked=true;
				Press(form,"butSave_Click");
			})),
			new TrialAction("A lab order in the chart is deleted",ArrangeOrders,x => Show(x,new FormEhrMedicalOrderLabEdit { MedOrderCur=MedicalOrders.GetOne(x.Keys["lab"]) },form => {
				Press(form,"butDelete_Click");
			})),
			new TrialAction("A lab order in the chart that has a panel is deleted",x => {
				ArrangePanel(x);
				DataCore.NonQ("UPDATE labpanel SET MedicalOrderNum="+POut.Long(x.Keys["lab"])+" WHERE LabPanelNum="+POut.Long(x.Keys["panel"]));
			},x => Show(x,new FormEhrMedicalOrderLabEdit { MedOrderCur=MedicalOrders.GetOne(x.Keys["lab"]) },form => Press(form,"butDelete_Click"))) { ChangesNothing="it is in use, so the window refuses" },
			new TrialAction("A radiology order is written in the chart",ArrangeOrders,x => Show(x,new FormEhrMedicalOrderRadEdit { IsNew=true,MedOrderCur=MakeOrder(x,MedicalOrderType.Radiology) },form => {
				Type(form,"textDescription","Panoramic image");
				Press(form,"butSave_Click");
			})),
			new TrialAction("A radiology order in the chart gets other words",ArrangeOrders,x => Show(x,new FormEhrMedicalOrderRadEdit { MedOrderCur=MedicalOrders.GetOne(x.Keys["radiology"]) },form => {
				Type(form,"textDescription","Four bitewings");
				Press(form,"butSave_Click");
			})),
			new TrialAction("A radiology order in the chart is deleted",ArrangeOrders,x => Show(x,new FormEhrMedicalOrderRadEdit { MedOrderCur=MedicalOrders.GetOne(x.Keys["radiology"]) },form => {
				Press(form,"butDelete_Click");
			})),
			new TrialAction("A lab panel is added",ArrangeOrders,x => Show(x,new FormEhrLabPanelEdit { IsNew=true,PanelCur=new LabPanel { PatNum=x.Keys["patient"],SpecimenSource="",RawMessage="" } },form => {
				Type(form,"textServiceID","24331-1");
				Type(form,"textServiceName","Lipid panel");
				Type(form,"textLabName","Example Laboratory");
				Type(form,"textSpecimenCondition","Good");
				Type(form,"textSpecimenSourceCode","BLDV");
				Type(form,"textSpecimenLocation","Left arm");
				Press(form,"butSave_Click");
			})),
			new TrialAction("A lab panel gets another name",ArrangePanel,x => Show(x,new FormEhrLabPanelEdit { PanelCur=LabPanels.GetOne(x.Keys["panel"]) },form => {
				Type(form,"textServiceName","Lipid panel, fasting");
				Press(form,"butSave_Click");
			})),
			new TrialAction("A lab panel without results is deleted",x => {
				ArrangePanel(x);
				DataCore.NonQ("DELETE FROM labresult WHERE LabPanelNum="+POut.Long(x.Keys["panel"]));
			},x => Show(x,new FormEhrLabPanelEdit { PanelCur=LabPanels.GetOne(x.Keys["panel"]) },form => Press(form,"butDelete_Click"))),
			new TrialAction("A lab panel with a result is deleted",ArrangePanel,x => Show(x,new FormEhrLabPanelEdit { PanelCur=LabPanels.GetOne(x.Keys["panel"]) },form => {
				Press(form,"butDelete_Click");
			})),
			new TrialAction("An old lab panel gets another name",StartEhr,x => Show(x,new FormEhrLabPanelEdit { PanelCur=LabPanels.GetOne(x.Keys["labpanel"]) },form => {
				Type(form,"textServiceName","Lipid panel, fasting");
				Press(form,"butSave_Click");
			})) { KindsOf="labpanel" },
			new TrialAction("A result is added to a lab panel",ArrangePanel,x => Show(x,new FormEhrLabPanelEdit { PanelCur=LabPanels.GetOne(x.Keys["panel"]) },form => {
				Answer(x,nameof(FormEhrLabResultEdit),y => {
					Type(y,"textDateTimeTest",DateTime.Today.AddDays(-1).AddHours(9).ToString());
					TypeResult(y,"2089-1","LDL","110","Above");
				});
				Press(form,"butAdd_Click");
			})),
			new TrialAction("A result of a lab panel gets another value",ArrangePanel,x => Show(x,new FormEhrLabResultEdit { LabCur=OpenPmsDentalBusiness.Crud.LabResultCrud.SelectOne(x.Keys["result"]) },form => {
				Type(form,"textObsValue","61");
				Press(form,"butSave_Click");
			})),
			new TrialAction("A result of a lab panel is deleted",ArrangePanel,x => Show(x,new FormEhrLabResultEdit { LabCur=OpenPmsDentalBusiness.Crud.LabResultCrud.SelectOne(x.Keys["result"]) },form => Press(form,"butDelete_Click"))),
			new TrialAction("An old result of a lab panel gets another value",StartEhr,x => Show(x,new FormEhrLabResultEdit { LabCur=OpenPmsDentalBusiness.Crud.LabResultCrud.SelectOne(x.Keys["labresult"]) },form => {
				if(Get<TextBox>(form,"textDateTimeTest").Text=="") {
					Type(form,"textDateTimeTest",DateTime.Today.AddDays(-1).AddHours(9).ToString());
				}
				Type(form,"textObsValue","61");
				Press(form,"butSave_Click");
			})) { KindsOf="labresult" },
			#endregion Orders and panels

			#region Vaccines
			new TrialAction("A given vaccine is entered with two observations",ArrangeVaccineLists,x => Show(x,new FormEhrVaccinePatEdit { IsNew=true,VaccinePatCur=new VaccinePat { PatNum=x.Keys["patient"],
				ProvNumOrdering=x.Keys["provider"],ProvNumAdminister=x.Keys["provider"] } },form => {
				Get<System.Windows.Forms.ComboBox>(form,"comboVaccine").SelectedIndex=VaccineDefs.GetDeepCopy().FindIndex(y => y.VaccineDefNum==x.Keys["vaccine"]);
				Get<System.Windows.Forms.ComboBox>(form,"comboUnits").SelectedIndex=1+DrugUnits.GetDeepCopy().FindIndex(y => y.DrugUnitNum==x.Keys["unit"]);
				Type(form,"textAmount","0.5");
				Type(form,"textLotNum","EX-100");
				Type(form,"textDateExpiration",DateTime.Today.AddYears(1).ToShortDateString());
				Type(form,"textDateTimeStart",DateTime.Today.AddDays(-1).AddHours(9).ToString());
				Type(form,"textDateTimeStop",DateTime.Today.AddDays(-1).AddHours(9).AddMinutes(5).ToString());
				Answer(x,nameof(FormVaccineObsEdit),y => TypeObservation(y,VaccineObsIdentifier.DatePublished,VaccineObsType.Dated,DateTime.Today.AddYears(-1).ToShortDateString()));
				Press(form,"butAddObservation_Click");
				Answer(x,nameof(FormVaccineObsEdit),y => TypeObservation(y,VaccineObsIdentifier.Reaction,VaccineObsType.Text,"None"));
				Press(form,"butAddObservation_Click");
				Press(form,"butSave_Click");
			})),
			new TrialAction("A vaccine that was not given is entered",ArrangeVaccineLists,x => Show(x,new FormEhrVaccinePatEdit { IsNew=true,VaccinePatCur=new VaccinePat { PatNum=x.Keys["patient"] } },form => {
				Get<OpenPmsDental.UI.ListBox>(form,"listCompletionStatus").SetSelectedEnum(VaccineCompletionStatus.NotAdministered);
				Type(form,"textNote","Was ill that day");
				Press(form,"butSave_Click");
			})),
			new TrialAction("A given vaccine gets another lot and a note",ArrangeVaccine,x => EditVaccine(x,form => {
				Type(form,"textLotNum","EX-200");
				Type(form,"textNote","No reaction");
				Press(form,"butSave_Click");
			})),
			new TrialAction("A given vaccine is deleted",ArrangeVaccine,x => EditVaccine(x,form => Press(form,"butDelete_Click"))),
			new TrialAction("An old given vaccine gets a note",StartEhr,x => {
				VaccinePat vaccinePat=OpenPmsDentalBusiness.Crud.VaccinePatCrud.SelectOne(x.Keys["vaccinepat"]);
				x.Keys["given vaccine"]=vaccinePat.VaccinePatNum;
				EditVaccine(x,form => {
					Type(form,"textNote","No reaction");
					Press(form,"butSave_Click");
				});
			}) { KindsOf="vaccinepat" },
			#endregion Vaccines

			#region Lab orders
			new TrialAction("A lab order is added with the next number",ArrangeLabs,x => InLabOrders(x,form => {
				Answer(x,nameof(FormEhrLabOrderEdit2014),TypeLabOrder);
				Press(form,"butAdd_Click");
			})),
			new TrialAction("A lab order is added with a number of its own",ArrangeLabs,x => InLabOrders(x,form => {
				Answer(x,nameof(FormEhrLabOrderEdit2014),y => {
					TypeOrderNumber(y,"B1");
					TypeLabOrder(y);
				});
				Press(form,"butAdd_Click");
			})),
			new TrialAction("A lab order is added with a number that another order has",ArrangeLabs,x => InLabOrders(x,form => {
				Answer(x,nameof(FormEhrLabOrderEdit2014),y => {
					TypeOrderNumber(y,"A7");
					TypeLabOrder(y);
				});
				Press(form,"butAdd_Click");
			})) { ChangesNothing="the number is taken, so the window refuses" },
			new TrialAction("A lab order gets another test",ArrangeLabs,x => EditLabOrder(x,form => {
				Type(form,"textOrderingProvAAUID","2.16.840.1.113883.4.6");
				Type(form,"textUsiText","Glucose, fasting");
				Press(form,"butSave_Click");
			})),
			new TrialAction("A lab order with images is deleted",x => {
				ArrangeLabs(x);
				EhrLabImages.Insert(new EhrLabImage { EhrLabNum=x.Keys["order"],DocNum=AddDocument(x) });
			},x => EditLabOrder(x,form => Press(form,"butDelete_Click"))),
			new TrialAction("A lab order waits for its images",ArrangeLabs,x => Show(x,new FormEhrLabImageEdit(x.Keys["patient"],x.Keys["order"]),form => {
				Get<OpenPmsDental.UI.CheckBox>(form,"checkWaitingForImages").Checked=true;
				Press(form,"butSave_Click");
			})),
			new TrialAction("A lab order gets its image",x => {
				ArrangeLabs(x);
				EhrLabImages.Insert(new EhrLabImage { EhrLabNum=x.Keys["order"],DocNum=-1 });
				x.Keys["document"]=AddDocument(x);
			},x => x.Say("Saved",ClinicalL.TrySave(() => EhrLabImages.InsertAllForLabNum(x.Keys["order"],false,new List<long> { x.Keys["document"] },
				EhrLabImages.IsWaitingForImages(x.Keys["order"]),EhrLabImages.Refresh(x.Keys["order"]).ConvertAll(y => y.DocNum))))),
			new TrialAction("A lab message brings a new order",ArrangeLabs,x => ImportLab(x,"patient","C3","F3","95")),
			new TrialAction("A lab message brings newer results of an order",ArrangeLabs,x => ImportLab(x,"patient","A7","F7","101")),
			new TrialAction("A lab message moves an order to another patient",x => {
				ArrangeLabs(x);
				x.Keys["second patient"]=Rows.NewPatient(fName:"Sam").PatNum;
				EhrLabImages.Insert(new EhrLabImage { EhrLabNum=x.Keys["order"],DocNum=AddDocument(x) });
			},x => ImportLab(x,"second patient","A7","F7","101")),
			#endregion Lab orders

			#region Medical labs
			new TrialAction("A medical lab gets another provider",ArrangeMedLabs,x => InMedLab(x,form => {
				PickProvider(x,"second provider");
				Press(form,"butProvSelect_Click");
			})),
			new TrialAction("A medical lab goes to another patient",ArrangeMedLabs,x => InMedLab(x,form => {
				form.PatCur=Patients.GetPat(x.Keys["second patient"]);
				Press(form,"butSave_Click");
			})),
			new TrialAction("A medical lab without a patient gets one",x => {
				ArrangeMedLabs(x);
				DataCore.NonQ("UPDATE medlab SET PatNum=0 WHERE SpecimenID='"+SPECIMEN+"'");
			},x => Show(x,new FormMedLabEdit { ListMedLabs=MedLabs.GetForPatAndSpecimen(0,SPECIMEN,SPECIMEN) },form => {
				form.PatCur=GetPatient(x);
				Press(form,"butSave_Click");
			})),
			new TrialAction("A medical lab is deleted",ArrangeMedLabs,x => InMedLab(x,form => Press(form,"butDelete_Click"))),
			new TrialAction("An old medical lab gets another provider",x => {
				Start(x);
				x.Keys["second provider"]=AddProvider("TrialL","Lee","Trialname");
			},x => {
				MedLab medLab=MedLabs.GetOne(x.Keys["medlab"]);
				Show(x,new FormMedLabEdit { PatCur=Patients.GetPat(medLab.PatNum),ListMedLabs=MedLabs.GetForPatAndSpecimen(medLab.PatNum,medLab.SpecimenID,medLab.SpecimenIDFiller) },form => {
					PickProvider(x,"second provider");
					Press(form,"butProvSelect_Click");
				});
			}) { KindsOf="medlab" },
			new TrialAction("The medical labs are looked at for the first time",x => {
				ArrangeMedLabs(x);
				EnableMedLabInterface();//without one nothing is read again
				Prefs.UpdateBool(PrefName.MedLabReconcileDone,false);
				Prefs.RefreshCache();
			},x => Show(x,new FormMedLabs { PatientCur=GetPatient(x) },form => {
				Press(form,"butRefresh_Click");//the window is worked in as soon as it lets messages through, which it does before its list is filled
				x.Say("Labs",Get<GridOD>(form,"gridMain").ListGridRows.Count);
			})),
			#endregion Medical labs

			#region Codes
			ImportCpt("CPT codes are imported, new ones and changed ones","0001A\tTrial one, changed","0002A\tTrial two","0003A\tTrial three"),
			ImportCpt("CPT codes are imported again unchanged","0001A\tTrial one"),
			ImportCpt("CPT codes are imported from a file with a line that is no code","0003A\tTrial three","Copyright of the example","0004A\tTrial four"),
			ImportCpt("CPT codes are imported from a file with one code twice","0003A\tTrial three","0003A\tTrial three, the second time"),
			new TrialAction("A CPT code without a year is imported again",x => {
				ArrangeCpt(x);
				DataCore.NonQ("UPDATE cpt SET VersionIDs='' WHERE CptCode='0001A'");
			},x => {
				bool quit=false;
				RunCptImport(x,ref quit,"0001A\tTrial one");
			}) { User=TrialUser.Administrator,Permission=EnumPermType.Setup },
			new TrialAction("An import of CPT codes is stopped",ArrangeCpt,x => {
				bool quit=true;
				RunCptImport(x,ref quit,"0002A\tTrial two","0003A\tTrial three");
			}) { User=TrialUser.Administrator,Permission=EnumPermType.Setup },
			#endregion Codes

			#region What a form or a message brings
			new TrialAction("The answers of an eForm go into the health history",x => {
				ArrangeAllergies(x);
				AddDiseaseDefs(x);
				x.Keys["eform"]=EForms.Insert(new EForm { PatNum=x.Keys["patient"],Description="Medical history",DateTimeShown=DateTime.Today.AddHours(8) });
			},x => {
				EForm eForm=EForms.GetEForm(x.Keys["eform"]);
				eForm.ListEFormFields=new List<EFormField> {
					MakeField(eForm,EnumEFormFieldType.CheckBox,"allergy:Trial pollen","X"),
					MakeField(eForm,EnumEFormFieldType.CheckBox,"allergy:Trial latex","X"),
					MakeField(eForm,EnumEFormFieldType.RadioButtons,"problem:Trial gout","Y"),
					MakeField(eForm,EnumEFormFieldType.RadioButtons,"problem:Trial asthma","N"),
					MakeField(eForm,EnumEFormFieldType.TextField,"allergiesOther","Strawberries"),
				};
				x.Say("Changed",Join(EFormImport.ImportAutoFields(eForm,out List<string> listNotImported)));
				x.Say("Not imported",Join(listNotImported));
			}) { OpenToAnybody=new[] { "importHealthHistory" } },//4.4: an import asks for no permission of its own
			new TrialAction("The answers of an eForm are taken over in the import window",x => {
				ArrangeAllergies(x);
				AddDiseaseDefs(x);
				x.Keys["eform"]=EForms.Insert(new EForm { PatNum=x.Keys["patient"],Description="Medical history",DateTimeShown=DateTime.Today.AddHours(8) });
			},x => {
				EForm eForm=EForms.GetEForm(x.Keys["eform"]);
				eForm.ListEFormFields=new List<EFormField> {
					MakeField(eForm,EnumEFormFieldType.CheckBox,"allergy:Trial pollen","X"),
					MakeField(eForm,EnumEFormFieldType.CheckBox,"problem:Trial gout","X"),
				};
				Show(x,new FormSheetImport { EFormCur=eForm },form => Press(form,"butImport_Click"));
			}),
			new TrialAction("The answers of a sheet are taken over in the import window",x => {
				ArrangeAllergies(x);
				AddDiseaseDefs(x);
				x.Keys["sheet"]=OpenPmsDentalBusiness.Crud.SheetCrud.Insert(new Sheet { SheetType=SheetTypeEnum.MedicalHistory,PatNum=x.Keys["patient"],DateTimeSheet=DateTime.Today.AddHours(8),
					Description="Medical history" });
			},x => {
				Sheet sheet=new Sheet { SheetNum=x.Keys["sheet"],SheetType=SheetTypeEnum.MedicalHistory,PatNum=x.Keys["patient"],DateTimeSheet=DateTime.Today.AddHours(8),Description="Medical history",
					SheetFields=new List<SheetField> { MakeSheetField("allergy:Trial pollen"),MakeSheetField("problem:Trial gout"),MakeSheetField("problem:Trial shingles") } };
				Show(x,new FormSheetImport { SheetCur=sheet },form => Press(form,"butImport_Click"));
			}) { OpenToAnybody=new[] { "importHealthHistory" } },
			new TrialAction("The measurements of an eForm become vital signs",x => {
				Start(x);
				x.Keys["eform"]=EForms.Insert(new EForm { PatNum=x.Keys["patient"],Description="Medical history",DateTimeShown=DateTime.Today.AddHours(8) });
			},x => ImportVitals(x)) { OpenToAnybody=new[] { "importHealthHistory" } },
			new TrialAction("The measurements of an eForm are imported a second time",x => {
				Start(x);
				x.Keys["eform"]=EForms.Insert(new EForm { PatNum=x.Keys["patient"],Description="Medical history",DateTimeShown=DateTime.Today.AddHours(8) });
				ImportVitals(x);
				x.Said.Clear();
			},x => ImportVitals(x)) { ChangesNothing="they were imported before",OpenToAnybody=new[] { "importHealthHistory" } },
			new TrialAction("A message brings an allergy to a drug",x => {
				ArrangeMedications(x);
				AllergyDef allergyDef=new AllergyDef { Description="Trial metformin allergy",SnomedType=SnomedAllergy.DrugAllergy,MedicationNum=x.Keys["metformin"],UniiCode="" };
				AllergyDefs.Insert(allergyDef);
			},x => MessageParser.ProcessAL1(GetPatient(x),MakeSegmentDef("allergenType","allergenRxNorm"),new SegmentHL7("AL1|DA|6809^Metformin^RXNORM"))) { OpenToAnybody=new[] { "importHealthHistory" } },
			new TrialAction("A message brings a medication",ArrangeMedications,
				x => MessageParser.ProcessOBX(GetPatient(x),MakeSegmentDef("medicationRxNorm"),new SegmentHL7("OBX|6809^Metformin^RXNORM"))) { OpenToAnybody=new[] { "importHealthHistory" } },
			new TrialAction("A message brings a problem",ArrangeProblems,x => ReceiveProblem(x,"AD","")) { OpenToAnybody=new[] { "importHealthHistory" } },
			new TrialAction("A message ends a problem it brought before",x => {
				ArrangeProblems(x);
				ReceiveProblem(x,"AD","");
			},x => ReceiveProblem(x,"UP","20260315")) { OpenToAnybody=new[] { "importHealthHistory" } },
			#endregion What a form or a message brings

			#region Value sets
			//The last one: it replaces every code of the value sets.
			new TrialAction("The value sets of the measures are imported",x => {
				StartEhr(x);
				AddSnomed(EX_SMOKER,"Ex-smoker");
			},x => {
				string text=EhrValueSetImport.Import(MakePick(),out bool areRowsReplaced);
				ClinicalL.SetInvalid(InvalidType.EhrCodes,InvalidType.Prefs);//as the window does
				x.Say("The window's text",text);
				x.Say("Replaced",areRowsReplaced);
				EhrValueSetRelease ehrValueSetRelease=EhrValueSetImport.GetRelease();//its row holds the time, too
				x.Say("Release",ehrValueSetRelease.Label+", "+ehrValueSetRelease.FileName+", "+ehrValueSetRelease.Sha256);
			}) { User=TrialUser.Administrator,Permission=EnumPermType.Setup },
			#endregion Value sets
		};

		#region Events
		private static void ArrangeSmoking(TrialContext trialContext) {
			StartEhr(trialContext);
			ClinicalActions.AddTobaccoCodes();
			AddEhrCode(CqmCatalog.OID_TOBACCO_NON_USER,EX_SMOKER,"SNOMEDCT","Ex-smoker");
			AddEhrCode(CqmCatalog.OID_TOBACCO_USER,"77176002","SNOMEDCT","Smoker");
		}

		private static void ArrangeAssessment(TrialContext trialContext) {
			ArrangeSmoking(trialContext);
			trialContext.Keys["event"]=EhrMeasureEvents.Insert(new EhrMeasureEvent { PatNum=trialContext.Keys["patient"],DateTEvent=DateTime.Today.AddDays(-3).AddHours(10),
				EventType=EhrMeasureEventType.TobaccoUseAssessed,CodeValueEvent="72166-2",CodeSystemEvent="LOINC",CodeValueResult=EX_SMOKER,CodeSystemResult="SNOMEDCT",MoreInfo="" });
		}

		private static void EditEvent(TrialContext trialContext,Action<FormEhrMeasureEventEdit> action) {
			Show(trialContext,new FormEhrMeasureEventEdit(OpenPmsDentalBusiness.Crud.EhrMeasureEventCrud.SelectOne(trialContext.Keys["event"])) { MeasureDescript="Tobacco use" },action);
		}

		///<summary>Delete in the list of a window that shows the events of one kind.</summary>
		private static TrialAction DeleteEvent<T>(string name,EhrMeasureEventType ehrMeasureEventType,Func<Patient,T> makeForm,string grid) where T:Form {
			return new TrialAction(name,x => {
				StartEhr(x);
				x.Keys["event"]=EhrMeasureEvents.Insert(new EhrMeasureEvent { PatNum=x.Keys["patient"],DateTEvent=DateTime.Today.AddDays(-3).AddHours(10),EventType=ehrMeasureEventType,MoreInfo="",
					CodeValueEvent="",CodeSystemEvent="",CodeValueResult="",CodeSystemResult="" });
			},x => Show(x,makeForm(GetPatient(x)),form => {
				GridOD gridOD=Get<GridOD>(form,grid);
				x.Say("Events",gridOD.ListGridRows.Count);
				gridOD.SetSelected(0,true);
				Press(form,"butDelete_Click");
			})) {
				User=TrialUser.Administrator,
			};
		}
		#endregion Events

		#region Care plans, encounters, interventions
		private static void ArrangeCarePlan(TrialContext trialContext) {
			StartEhr(trialContext);
			AddSnomed(NUTRITION,"Diet education");
			trialContext.Keys["care plan"]=EhrCarePlans.Insert(new EhrCarePlan { PatNum=trialContext.Keys["patient"],SnomedEducation=NUTRITION,Instructions="Less sugar",DatePlanned=DateTime.Today.AddDays(-9) });
		}

		private static void ArrangeEncounter(TrialContext trialContext) {
			StartEhr(trialContext);
			AddSnomed("185349003","Encounter for check up");
			trialContext.Keys["encounter"]=Encounters.Insert(new Encounter { PatNum=trialContext.Keys["patient"],ProvNum=trialContext.Keys["provider"],CodeValue="185349003",CodeSystem="SNOMEDCT",Note="",
				DateEncounter=DateTime.Today.AddDays(-9) });
		}

		private static Encounter MakeEncounter(TrialContext trialContext) {
			return new Encounter { IsNew=true,PatNum=trialContext.Keys["patient"],ProvNum=trialContext.Keys["provider"],DateEncounter=DateTime.Today,CodeValue="185349003",CodeSystem="SNOMEDCT",Note="" };
		}

		private static void ArrangeIntervention(TrialContext trialContext) {
			StartEhr(trialContext);
			AddEhrCode(CqmCatalog.OID_COUNSELING_NUTRITION,NUTRITION,"SNOMEDCT","Diet education");
			AddEhrCode(CqmCatalog.OID_BMI_FOLLOW_UP_ABOVE,WEIGHT,"SNOMEDCT","Giving encouragement to exercise");
			trialContext.Keys["intervention"]=Interventions.Insert(new Intervention { PatNum=trialContext.Keys["patient"],ProvNum=trialContext.Keys["provider"],CodeValue=NUTRITION,CodeSystem="SNOMEDCT",
				Note="Talked about it",DateEntry=DateTime.Today.AddDays(-9),CodeSet=InterventionCodeSet.Nutrition });
		}

		private static void EditIntervention(TrialContext trialContext,Action<FormInterventionEdit> action) {
			Intervention intervention=Interventions.GetOne(trialContext.Keys["intervention"]);
			Show(trialContext,new FormInterventionEdit { InterventionCur=intervention,IsAllTypes=false,IsSelectionMode=false },action);
		}
		#endregion Care plans, encounters, interventions

		#region Observations and amendments
		private static void ArrangeObservation(TrialContext trialContext) {
			StartEhr(trialContext);
			trialContext.Keys["appointment"]=AppointmentT.CreateAppointment(trialContext.Keys["patient"],DateTime.Today.AddDays(30).AddHours(9),Rows.GetOperatory().OperatoryNum,trialContext.Keys["provider"]).AptNum;
			trialContext.Keys["observation"]=EhrAptObses.Insert(new EhrAptObs { AptNum=trialContext.Keys["appointment"],IdentifyingCode=EhrAptObsIdentifier.TriageNote,ValType=EhrAptObsType.Text,
				ValReported="Pain since Friday",UcumCode="",ValCodeSystem="" });
		}

		private static void InObservations(TrialContext trialContext,Action<FormEhrAptObses> action) {
			Show(trialContext,new FormEhrAptObses(Appointments.GetOneApt(trialContext.Keys["appointment"])),action);
		}

		private static void EditObservation(TrialContext trialContext,Action<Form> action) {
			InObservations(trialContext,form => {
				Answer(trialContext,nameof(FormEhrAptObsEdit),action);
				Press(form,"gridObservations_CellDoubleClick",form,At(0,0));
			});
		}

		private static void ArrangeAmendment(TrialContext trialContext) {
			StartEhr(trialContext);
			trialContext.Keys["amendment"]=EhrAmendments.Insert(new EhrAmendment { PatNum=trialContext.Keys["patient"],IsAccepted=YN.Unknown,Description="The birthdate is wrong",Source=AmendmentSource.Provider,
				SourceName="Dr. Example",FileName="",RawBase64="",DateTRequest=DateTime.Today.AddDays(-9).AddHours(9) });
		}

		private static void ArrangeAmendmentFile(TrialContext trialContext) {
			ArrangeAmendment(trialContext);
			EobAmendmentFiles.ReplaceAmendmentFile(EhrAmendments.GetOne(trialContext.Keys["amendment"]),MakePicture(trialContext,"first.png",Color.White));
		}

		private static void InAmendments(TrialContext trialContext,Action<FormEhrAmendments> action) {
			Show(trialContext,new FormEhrAmendments { PatientCur=GetPatient(trialContext) },action);
		}

		private static void EditAmendment(TrialContext trialContext,Action<Form> action) {
			InAmendments(trialContext,form => {
				Answer(trialContext,nameof(FormEhrAmendmentEdit),action);
				Press(form,"gridMain_CellDoubleClick",form,At(0,0));
			});
		}

		///<summary>As the window does with the page it got from the scanner.</summary>
		private static void ReplaceAmendmentFile(TrialContext trialContext,Color color) {
			EhrAmendment ehrAmendment=EhrAmendments.GetOne(trialContext.Keys["amendment"]);
			string path=MakePicture(trialContext,"page.png",color);
			trialContext.Say("Saved",ClinicalL.TrySave(() => EobAmendmentFiles.ReplaceAmendmentFile(ehrAmendment,path)));
		}

		private static string MakePicture(TrialContext trialContext,string fileName,Color color) {
			string path=Path.Combine(trialContext.Folder,fileName);
			using(Bitmap bitmap=new Bitmap(8,6)) {
				bitmap.SetPixel(2,2,color);
				bitmap.Save(path,ImageFormat.Png);
			}
			return path;
		}
		#endregion Observations and amendments

		#region Lists of the setup
		///<summary>A folder nobody has. The window asks whether to save all the same.</summary>

		private static TrialAction InSetup(string name,Action<TrialContext> arrange,Action<TrialContext> act,string changesNothing="") {
			return new TrialAction(name,arrange,act) { User=TrialUser.Administrator,Permission=EnumPermType.Setup,ChangesNothing=changesNothing };
		}

		private static void ArrangeTrigger(TrialContext trialContext) {
			StartEhr(trialContext);
			AddDiseaseDefs(trialContext);
			AddAllergyDefs(trialContext);
			CDSPermissions.GetAll();//makes the missing rows
			DataCore.NonQ("UPDATE cdspermission SET EditBibliography=1 WHERE UserNum="+POut.Long(Security.CurUser.UserNum));
			EhrTrigger ehrTrigger=MakeTrigger("Trial gout and latex");
			ehrTrigger.ProblemDefNumList=" "+trialContext.Keys["gout"]+" ";
			ehrTrigger.AllergyDefNumList=" "+trialContext.Keys["latex"]+" ";
			trialContext.Keys["trigger"]=EhrTriggers.Insert(ehrTrigger);
		}

		private static EhrTrigger MakeTrigger(string description) {
			return new EhrTrigger { Description=description,ProblemSnomedList="",ProblemIcd9List="",ProblemIcd10List="",ProblemDefNumList="",MedicationNumList="",RxCuiList="",CvxList="",AllergyDefNumList="",
				DemographicsList="",LabLoincList="",VitalLoincList="",Instructions="",Bibliography="",Cardinality=MatchCardinality.One };
		}

		private static EhrTrigger GetTrigger(TrialContext trialContext) {
			return EhrTriggers.GetAll().Single(x => x.EhrTriggerNum==trialContext.Keys["trigger"]);
		}

		private static void ArrangeReminderRule(TrialContext trialContext) {
			StartEhr(trialContext);
			AddDiseaseDefs(trialContext);
			trialContext.Keys["rule"]=ReminderRules.Insert(new ReminderRule { ReminderCriterion=EhrCriterion.Problem,CriterionFK=trialContext.Keys["asthma"],CriterionValue="",Message="Ask about it" });
		}

		private static void ArrangeEduResource(TrialContext trialContext) {
			StartEhr(trialContext);
			AddDiseaseDefs(trialContext);
			trialContext.Keys["resource"]=EduResources.Insert(new EduResource { DiseaseDefNum=trialContext.Keys["asthma"],LabResultID="",LabResultName="",LabResultCompare="",SmokingSnoMed="",
				ResourceUrl="https://www.example.com/asthma" });
		}

		///<summary>A vaccine, its manufacturer and a unit, none of them used.</summary>
		private static void ArrangeVaccineLists(TrialContext trialContext) {
			StartEhr(trialContext);
			trialContext.Keys["manufacturer"]=DrugManufacturers.Insert(new DrugManufacturer { ManufacturerName="Example Vaccines",ManufacturerCode="EXV" });
			DrugManufacturers.RefreshCache();
			trialContext.Keys["vaccine"]=VaccineDefs.Insert(new VaccineDef { CVXCode="135",VaccineName="Trial influenza",DrugManufacturerNum=trialContext.Keys["manufacturer"] });
			VaccineDefs.RefreshCache();
			if(Cvxs.GetByCode("115")==null) {
				Cvxs.Insert(new Cvx { CvxCode="115",Description="Trial Tdap",IsActive="" });
			}
			trialContext.Keys["unit"]=DrugUnits.Insert(new DrugUnit { UnitIdentifier="trial-mL",UnitText="milliliter" });
			DrugUnits.RefreshCache();
		}

		private static VaccineDef GetVaccineDef(TrialContext trialContext,string vaccine) {
			return VaccineDefs.GetOne(trialContext.Keys[vaccine]);
		}

		private static DrugManufacturer GetManufacturer(TrialContext trialContext) {
			return DrugManufacturers.GetOne(trialContext.Keys["manufacturer"]);
		}

		private static DrugUnit GetUnit(TrialContext trialContext) {
			return DrugUnits.GetOne(trialContext.Keys["unit"]);
		}

		private static void ArrangeProviderKey(TrialContext trialContext) {
			StartEhr(trialContext);
			trialContext.Keys["second provider"]=AddProvider("TrialK","Kim","Trialkey");
			Prefs.UpdateBool(PrefName.IsAlertRadiologyProcsEnabled,false);
			Prefs.RefreshCache();
			trialContext.Keys["key"]=EhrProvKeys.Insert(new EhrProvKey { LName="Trialkey",FName="Kim",YearValue=25,ProvKey="Made up for the trial",Notes="" });
		}

		private static long AddProvider(string abbr,string fName,string lName) {
			long provNum=ProviderT.CreateProvider(abbr,fName,lName);
			Providers.RefreshCache();
			return provNum;
		}

		///<summary>A click in the grid of rights: 2 is the first right.</summary>
		private static void ToggleRight(FormCDSSetup form,string userName,int col) {
			long userNum=Userods.GetUserByName(userName,false).UserNum;
			CDSPermission cdsPermission=Get<List<CDSPermission>>(form,"_listCDSPermissions").Single(x => x.UserNum==userNum);
			int row=Get<GridOD>(form,"gridMain").ListGridRows.FindIndex(x => x.Tag is long cdsPermissionNum && cdsPermissionNum==cdsPermission.CDSPermissionNum);
			Press(form,"gridMain_CellClick",form,At(col,row));
		}

		///<summary>Edit CDS is enough to save these rights (FormCdsTriggers), and the action has just given it to users who are then asked to be refused: nobody but the administrator has it.</summary>
		private static void TakeEditCds(TrialContext trialContext) {
			DataCore.NonQ("UPDATE cdspermission SET SetupCDS=0 WHERE UserNum!="+POut.Long(Userods.GetUserByName(TrialUser.Administrator,false).UserNum));
		}

		private static void SetOids() {
			OIDInternals.InsertMissingValues();
			foreach(IdentifierType identifierType in new[] { IdentifierType.LabOrder,IdentifierType.Patient,IdentifierType.Provider }) {
				DataCore.NonQ("UPDATE oidinternal SET IDRoot='"+OID+"."+POut.Int((int)identifierType)+"' WHERE IDType='"+identifierType+"'");
			}
		}

		///<summary>Turns the export of all clinics on or off. The window saves after it looked at the folders, on another thread.</summary>
		///<summary>Never due in a run (ExportSetting).</summary>
		private static void KeepExportTime(TrialContext trialContext) {
			trialContext.Keys["exporttime"]=HieClinics.Refresh().Single(x => x.ClinicNum==0).TimeOfDayExportCCD.Ticks;
		}

		private static void SaveHieSetup(TrialContext trialContext) {
			Show(trialContext,new FormHieSetup(),form => {
				OpenPmsDental.UI.CheckBox checkEnabled=Get<OpenPmsDental.UI.CheckBox>(form,"checkEnabled");
				checkEnabled.Checked=!checkEnabled.Checked;
				if(checkEnabled.Checked) {
					Type(form,"textExportPath",ExportSetting.PATH);
					Get<System.Windows.Forms.DateTimePicker>(form,"dateTimeOfExportCCD").Value=DateTime.Today+TimeSpan.FromTicks(trialContext.Keys["exporttime"]);
				}
				Press(form,"butSave_Click");
				Stopwatch stopwatch=Stopwatch.StartNew();
				while(form.DialogResult==DialogResult.None && stopwatch.Elapsed<TimeSpan.FromSeconds(60)) {
					Application.DoEvents();
					System.Threading.Thread.Sleep(20);
				}
			});
		}
		#endregion Lists of the setup

		#region Orders, panels, vaccines
		private static void ArrangeOrders(TrialContext trialContext) {
			StartEhr(trialContext);
			trialContext.Keys["lab"]=AddOrder(trialContext,MedicalOrderType.Laboratory,"Lipids");
			trialContext.Keys["radiology"]=AddOrder(trialContext,MedicalOrderType.Radiology,"Two bitewings");
		}

		private static MedicalOrder MakeOrder(TrialContext trialContext,MedicalOrderType medicalOrderType) {
			return new MedicalOrder { PatNum=trialContext.Keys["patient"],MedOrderType=medicalOrderType,DateTimeOrder=DateTime.Today.AddHours(9),ProvNum=trialContext.Keys["provider"],Description="" };
		}

		private static long AddOrder(TrialContext trialContext,MedicalOrderType medicalOrderType,string description) {
			MedicalOrder medicalOrder=MakeOrder(trialContext,medicalOrderType);
			medicalOrder.DateTimeOrder=DateTime.Today.AddDays(-9).AddHours(9);
			medicalOrder.Description=description;
			return MedicalOrders.Insert(medicalOrder);
		}

		private static void ArrangePanel(TrialContext trialContext) {
			ArrangeOrders(trialContext);
			trialContext.Keys["panel"]=LabPanels.Insert(new LabPanel { PatNum=trialContext.Keys["patient"],RawMessage="",LabNameAddress="Example Laboratory",SpecimenCondition="Good",SpecimenSource="",
				ServiceId="24331-1",ServiceName="Lipid panel" });
			trialContext.Keys["result"]=LabResults.Insert(new LabResult { LabPanelNum=trialContext.Keys["panel"],DateTimeTest=DateTime.Today.AddDays(-5).AddHours(9),TestName="HDL",TestID="2085-9",
				ObsValue="55",ObsUnits="mg/dL",ObsRange="40-60",AbnormalFlag=LabAbnormalFlag.Normal });
		}

		private static void TypeResult(object window,string testId,string testName,string value,string flag) {
			Type(window,"textTestID",testId);
			Type(window,"textTestName",testName);
			Type(window,"textObsValue",value);
			Type(window,"textObsUnits","mg/dL");
			Type(window,"textObsRange","0-100");
			Get<System.Windows.Forms.ComboBox>(window,"comboAbnormalFlag").SelectedIndex=(int)Enum.Parse(typeof(LabAbnormalFlag),flag);
			Press(window,"butSave_Click");
		}

		private static void ArrangeVaccine(TrialContext trialContext) {
			ArrangeVaccineLists(trialContext);
			trialContext.Keys["given vaccine"]=VaccinePats.Insert(new VaccinePat { VaccineDefNum=trialContext.Keys["vaccine"],DateTimeStart=DateTime.Today.AddDays(-20).AddHours(9),
				DateTimeEnd=DateTime.Today.AddDays(-20).AddHours(9).AddMinutes(5),AdministeredAmt=0.5f,DrugUnitNum=trialContext.Keys["unit"],LotNumber="EX-100",PatNum=trialContext.Keys["patient"],Note="",
				FilledCity="Salem",FilledST="OR",UserNum=Security.CurUser.UserNum,ProvNumOrdering=trialContext.Keys["provider"],ProvNumAdminister=trialContext.Keys["provider"],
				DateExpire=DateTime.Today.AddYears(1) });
			VaccineObs vaccineObs=new VaccineObs { VaccinePatNum=trialContext.Keys["given vaccine"],ValType=VaccineObsType.Text,IdentifyingCode=VaccineObsIdentifier.Reaction,ValReported="None",UcumCode="",
				MethodCode="",DateObs=DateTime.Today.AddDays(-20) };
			vaccineObs.VaccineObsNumGroup=VaccineObses.Insert(vaccineObs);
			VaccineObses.Update(vaccineObs);
		}

		private static void EditVaccine(TrialContext trialContext,Action<FormEhrVaccinePatEdit> action) {
			Show(trialContext,new FormEhrVaccinePatEdit { VaccinePatCur=OpenPmsDentalBusiness.Crud.VaccinePatCrud.SelectOne(trialContext.Keys["given vaccine"]) },action);
		}

		private static void TypeObservation(object window,VaccineObsIdentifier vaccineObsIdentifier,VaccineObsType vaccineObsType,string value) {
			Get<OpenPmsDental.UI.ComboBox>(window,"comboObservationQuestion").SelectedIndex=(int)vaccineObsIdentifier;
			Get<OpenPmsDental.UI.ListBox>(window,"listValueType").SetSelectedEnum(vaccineObsType);
			Press(window,"SetFlags");
			Type(window,"textValue",value);
			Type(window,"textDateObserved",DateTime.Today.AddDays(-1).ToShortDateString());
			Press(window,"butSave_Click");
		}
		#endregion Orders, panels, vaccines

		#region Labs
		private const string SPECIMEN="TRIAL-S100";

		///<summary>An order with the number A7.</summary>
		private static void ArrangeLabs(TrialContext trialContext) {
			StartEhr(trialContext);
			SetOids();
			DataCore.NonQ("DELETE FROM ehrlab WHERE PlacerOrderUniversalID LIKE '"+OID+"%'");//of the actions before: a number is taken once for all patients
			trialContext.Keys["order"]=EhrLabs.SaveToDB(new EhrLab { PatNum=trialContext.Keys["patient"],PlacerOrderNum="A7",PlacerOrderNamespace="Trial",PlacerOrderUniversalID=OID+".7",
				PlacerOrderUniversalIDType="ISO",FillerOrderNum="F7",FillerOrderNamespace="Lab",FillerOrderUniversalID=OID+".8",FillerOrderUniversalIDType="ISO",OrderingProviderID="57422",
				UsiID="2345-7",UsiText="Glucose",UsiCodeSystemName="LN",ResultDateTime="20260301100000-0800" }).EhrLabNum;
		}

		private static void InLabOrders(TrialContext trialContext,Action<FormEhrLabOrders> action) {
			Show(trialContext,new FormEhrLabOrders { PatCur=GetPatient(trialContext) },action);
		}

		private static void EditLabOrder(TrialContext trialContext,Action<FormEhrLabOrderEdit2014> action) {
			Show(trialContext,new FormEhrLabOrderEdit2014 { EhrLabCur=EhrLabs.GetOne(trialContext.Keys["order"]) },action);
		}

		private static void TypeOrderNumber(object window,string number) {
			Get<OpenPmsDental.UI.CheckBox>(window,"checkAutoID").Checked=false;
			Type(window,"textPlacerOrderNum",number);
			Type(window,"textPlacerOrderUniversalID",OID+".7");
			Type(window,"textPlacerOrderUniversalIDType","ISO");
			Type(window,"textPlacerOrderNamespace","Trial");
		}

		private static void TypeLabOrder(Form form) {
			Type(form,"textOrderingProvIdentifier","57422");
			Type(form,"textOrderingProvAAUID","2.16.840.1.113883.4.6");
			Type(form,"textOrderingProvLastName","Example");
			Type(form,"textUsiID","2345-7");
			Type(form,"textUsiText","Glucose");
			Type(form,"textResultDateTime",DateTime.Today.AddDays(-1).AddHours(9).ToString());
			Press(form,"butSave_Click");
		}

		private static long AddDocument(TrialContext trialContext) {
			return DocumentT.CreateDocument(GetPatient(trialContext),"Scan of the lab",DateTime.Today.AddDays(-2),Defs.GetFirstForCategory(DefCat.ImageCats,true).DefNum,"").DocNum;
		}

		///<summary>The import window with a message of a laboratory.</summary>
		private static void ImportLab(TrialContext trialContext,string patient,string placerNum,string fillerNum,string value) {
			string message=string.Join("\r\n",
				Segment("MSH",20,(1,"^~\\&"),(2,"Lab"),(3,"Example Laboratory"),(6,"20260302110000-0800"),(8,"ORU^R01^ORU_R01"),(9,"1"),(10,"T"),(11,"2.5.1"),(20,"2.16.840.1.113883.9.17")),
				Segment("PID",10,(1,"1"),(3,"100^^^Trial&"+OID+".9&ISO"),(5,"Example^Robin"),(7,"19800101"),(8,"M"),(10,"2106-3^White^HL70005")),
				Segment("ORC",12,(1,"RE"),(2,placerNum+"^Trial^"+OID+".7^ISO"),(3,fillerNum+"^Lab^"+OID+".8^ISO"),(12,"57422^Example^Kim^^^^^^NPI&2.16.840.1.113883.4.6&ISO^L^^^NPI")),
				Segment("OBR",29,(1,"1"),(3,fillerNum+"^Lab^"+OID+".8^ISO"),(4,"2345-7^Glucose^LN"),(7,"20260302090000-0800"),(13,"77386006^Pregnancy^SCT"),(22,"20260302100000-0800"),(25,"F"),
					(28,"57423^Example^Lee^^^^^^NPI&2.16.840.1.113883.4.6&ISO^L^^^NPI")),
				Segment("NTE",3,(1,"1"),(3,"Fasting")),
				Segment("OBX",25,(1,"1"),(2,"NM"),(3,"2345-7^Glucose^LN"),(5,value),(6,"mg/dL^milligrams per deciliter^UCUM"),(7,"70-105"),(11,"F"),(14,"20260302090000-0800"),
					(19,"20260302093000-0800"),(23,"Example Laboratory^L^^^^CLIA&2.16.840.1.113883.4.7&ISO^XX^^^00D0000000"),(24,"1 Example St^^Salem^OR^97301"),(25,"1234^Example^Alex")),
				Segment("NTE",3,(1,"1"),(3,"Seen twice")),
				Segment("SPM",25,(1,"1"),(4,"119364003^Serum^SCT"),(17,"20260302085500-0800"),(21,"RH^Broken container^HL70490"),(24,"HEM^Hemolyzed^HL70493")));
			Show(trialContext,new FormEhrLabOrderImport { PatCur=Patients.GetPat(trialContext.Keys[patient]),Hl7LabMessage=message },form => Press(form,"butSave_Click"));
		}

		///<summary>One segment of a message, with its fields up to the last one.</summary>
		private static string Segment(string name,int fieldLast,params (int index,string text)[] arrayFields) {
			string[] arrayTexts=Enumerable.Repeat("",fieldLast+1).ToArray();
			arrayTexts[0]=name;
			foreach((int index,string text) in arrayFields) {
				arrayTexts[index]=text;
			}
			return string.Join("|",arrayTexts);
		}

		///<summary>Two tests of one specimen, with a result each.</summary>
		private static void ArrangeMedLabs(TrialContext trialContext) {
			Start(trialContext);
			Prefs.UpdateBool(PrefName.MedLabReconcileDone,true);
			Prefs.RefreshCache();
			trialContext.Keys["second patient"]=Rows.NewPatient(fName:"Sam").PatNum;
			trialContext.Keys["second provider"]=AddProvider("TrialL","Lee","Trialname");
			DataCore.NonQ("DELETE FROM medlabresult WHERE MedLabNum IN (SELECT MedLabNum FROM medlab WHERE SpecimenID='"+SPECIMEN+"')");//of the actions before
			DataCore.NonQ("DELETE FROM medlab WHERE SpecimenID='"+SPECIMEN+"'");
			foreach(string test in new[] { "Glucose","Calcium" }) {
				MedLab medLab=new MedLab { PatNum=trialContext.Keys["patient"],ProvNum=trialContext.Keys["provider"],SpecimenID=SPECIMEN,SpecimenIDFiller=SPECIMEN,ObsTestID=test,ObsTestDescript=test,
					FileName="",DateTimeCollected=DateTime.Today.AddDays(-6).AddHours(8),DateTimeEntered=DateTime.Today.AddDays(-6).AddHours(9),DateTimeReported=DateTime.Today.AddDays(-5).AddHours(9) };
				trialContext.Keys[test]=MedLabs.Insert(medLab);
				MedLabResults.Insert(new MedLabResult { MedLabNum=trialContext.Keys[test],ObsID=test,ObsText=test,ObsValue="95",ObsUnits="mg/dL",ReferenceRange="70-105",
					DateTimeObs=DateTime.Today.AddDays(-5).AddHours(9),Note="" });
			}
		}

		private static void EnableMedLabInterface() {
			if(!HL7Defs.IsExistingHL7Enabled(0,true)) {
				HL7Def hL7Def=MedLabv2_3.GetDeepInternal(null);
				hL7Def.IsEnabled=true;
				OpenPmsDentalBusiness.Crud.HL7DefCrud.Insert(hL7Def);
			}
			HL7Defs.RefreshCache();
		}

		private static void InMedLab(TrialContext trialContext,Action<FormMedLabEdit> action) {
			Show(trialContext,new FormMedLabEdit { PatCur=GetPatient(trialContext),ListMedLabs=MedLabs.GetForPatAndSpecimen(trialContext.Keys["patient"],SPECIMEN,SPECIMEN) },action);
		}

		private static void PickProvider(TrialContext trialContext,string provider) {
			Answer(trialContext,nameof(FrmProviderPick),form => {
				WpfControls.UI.Grid gridMain=Get<WpfControls.UI.Grid>(form,"gridMain");
				int index=gridMain.ListGridRows.FindIndex(x => x.Tag.ToString()==POut.Long(trialContext.Keys[provider]));
				gridMain.SetSelected(index,true);
				Press(form,"butSave_Click");
			});
		}
		#endregion Labs

		#region Codes
		private static TrialAction ImportCpt(string name,params string[] arrayLines) {
			return new TrialAction(name,ArrangeCpt,x => {
				bool quit=false;
				RunCptImport(x,ref quit,arrayLines);
			}) { User=TrialUser.Administrator,Permission=EnumPermType.Setup };
		}

		///<summary>One code of last year's file.</summary>
		private static void ArrangeCpt(TrialContext trialContext) {
			StartEhr(trialContext);
			DataCore.NonQ("DELETE FROM cpt WHERE CptCode IN ('0001A','0002A','0003A','0004A','Copyr')");
			Cpts.Insert(new Cpt { CptCode="0001A",Description="Trial one",VersionIDs="2025" });
			if(DataCore.GetScalar("SELECT COUNT(*) FROM codesystem WHERE CodeSystemName='CPT'")=="0") {
				OpenPmsDentalBusiness.Crud.CodeSystemCrud.Insert(new CodeSystem { CodeSystemName="CPT",VersionCur="",VersionAvail="",HL7OID="",Note="" });
			}
			DataCore.NonQ("UPDATE codesystem SET VersionCur='2025' WHERE CodeSystemName='CPT'");
		}

		///<summary>As the import window does after the file is picked and the year typed.</summary>
		private static void RunCptImport(TrialContext trialContext,ref bool quit,params string[] arrayLines) {
			string path=Path.Combine(trialContext.Folder,"cpt.txt");
			File.WriteAllLines(path,arrayLines);
			CodeSystem codeSystem=OpenPmsDentalBusiness.Crud.CodeSystemCrud.SelectOne(PIn.Long(DataCore.GetScalar("SELECT CodeSystemNum FROM codesystem WHERE CodeSystemName='CPT'")));
			int countImported=0;
			int countUpdated=0;
			CodeSystems.ImportCpt(path,new CodeSystems.ProgressArgs((countDone,countAll) => { }),ref quit,ref countImported,ref countUpdated,"2026");
			CodeSystems.UpdateCurrentVersion(codeSystem,"2026");
			trialContext.Say("Imported",countImported);
			trialContext.Say("Updated",countUpdated);
			if(!quit) {
				ClinicalL.SetInvalid(InvalidType.EhrCodes);//as the window does when it closes after an import that was not stopped
			}
		}

		///<summary>A small release: one value set, one direct code, one version.</summary>
		private static EhrValueSetPick MakePick() {
			EhrValueSetFile MakeFile(EhrValueSetFileKind kind,string fileName) {
				return new EhrValueSetFile { Kind=kind,FileName=fileName,Sha256=new string('a',64),CountBytes=100 };
			}
			EhrValueSetPick pick=new EhrValueSetPick {
				FileValueSets=MakeFile(EhrValueSetFileKind.ValueSets,"trial_value_sets.xlsx"),
				FileDirectCodes=MakeFile(EhrValueSetFileKind.DirectReferenceCodes,"trial_direct_codes.xlsx"),
				FileCodeSystemVersions=MakeFile(EhrValueSetFileKind.CodeSystemVersions,"trial_versions.xlsx"),
			};
			pick.ListFiles.AddRange(new[] { pick.FileValueSets,pick.FileDirectCodes,pick.FileCodeSystemVersions });
			pick.FileValueSets.ListEhrCodes.Add(new EhrCode { MeasureIds="CMS138v15",ValueSetName="Tobacco Non-User",ValueSetOID=CqmCatalog.OID_TOBACCO_NON_USER,QDMCategory="Assessment",CodeValue=EX_SMOKER,
				Description="Ex-smoker",CodeSystem="SNOMEDCT",CodeSystemOID="2.16.840.1.113883.6.96" });
			pick.ListEhrCodesDirect.Add(new EhrCode { MeasureIds="CMS69v15",ValueSetName="Direct reference code",ValueSetOID=CqmCatalog.GetDirectCodeKey("CMS69",null),QDMCategory=CqmCatalog.DIRECT_CODE_CATEGORY,CodeValue="39156-5",Description="Body mass index",
				CodeSystem="LOINC",CodeSystemOID="2.16.840.1.113883.6.1" });
			pick.FileCodeSystemVersions.ListCodeSystemVersions.Add(new EhrCodeSystemVersion { CodeSystem="SNOMEDCT",CodeSystemOID="2.16.840.1.113883.6.96",Version="2026-03",CountCodes=1 });
			return pick;
		}
		#endregion Codes

		#region What a form or a message brings
		private static EFormField MakeField(EForm eForm,EnumEFormFieldType enumEFormFieldType,string dbLink,string value) {
			return new EFormField { PatNum=eForm.PatNum,EFormNum=eForm.EFormNum,FieldType=enumEFormFieldType,DbLink=dbLink,ValueString=value,ValueLabel="",AutoImport=true };
		}

		private static SheetField MakeSheetField(string fieldName) {
			return new SheetField { FieldType=SheetFieldType.CheckBox,FieldName=fieldName,FieldValue="X",RadioButtonValue="Y" };
		}

		private static void ImportVitals(TrialContext trialContext) {
			List<EFormVitalImport> listEFormVitalImports=new List<EFormVitalImport> {
				new EFormVitalImport { DbLink=EFormVitalSigns.DBLINK_HEIGHT,FieldDisplay=EFormVitalSigns.GetFieldDisplay(EFormVitalSigns.DBLINK_HEIGHT),Answer="68",Value=68 },
				new EFormVitalImport { DbLink=EFormVitalSigns.DBLINK_WEIGHT,FieldDisplay=EFormVitalSigns.GetFieldDisplay(EFormVitalSigns.DBLINK_WEIGHT),Answer="160",Value=160 },
				new EFormVitalImport { DbLink=EFormVitalSigns.DBLINK_PULSE,FieldDisplay=EFormVitalSigns.GetFieldDisplay(EFormVitalSigns.DBLINK_PULSE),Answer="64",Value=64 },
			};
			EFormVitalImportResult eFormVitalImportResult=new EFormVitalImportResult();
			trialContext.Say("Saved",ClinicalL.TrySave(() => eFormVitalImportResult=EFormVitalSigns.Import(trialContext.Keys["patient"],DateTime.Today.AddHours(8),listEFormVitalImports,
				"eForm #"+trialContext.Keys["eform"]+" (Medical history)",trialContext.Keys["eform"])));
			trialContext.Say("Was there",eFormVitalImportResult.IsDuplicate);
		}

		///<summary>The fields, in this order from the first.</summary>
		private static HL7DefSegment MakeSegmentDef(params string[] arrayFieldNames) {
			return new HL7DefSegment { hl7DefFields=arrayFieldNames.Select((x,i) => new HL7DefField { OrdinalPos=i+1,FieldName=x }).ToList() };
		}

		private static void ReceiveProblem(TrialContext trialContext,string problemAction,string dateStop) {
			HL7DefSegment hl7DefSegment=MakeSegmentDef("problemAction","problemCode","problemUniqueId","problemStartDate","problemStopDate");
			SegmentHL7 segmentHL7=new SegmentHL7("PRB|"+problemAction+"|90560007^Gout^SNM|"+trialContext.Keys["patient"]+"^^"+OID+".20|20260105|"+dateStop);
			MessageParser.ProcessPRB(GetPatient(trialContext),hl7DefSegment,segmentHL7,null!);
		}
		#endregion What a form or a message brings
	}
}
