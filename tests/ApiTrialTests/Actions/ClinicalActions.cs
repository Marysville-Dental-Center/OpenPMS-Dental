// The health history, as staff work with it in the Medical window and the practice's lists: allergies, problems, medications, the family's history, a reconciled list, what a patient entered as
// Other, and vital signs.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using UnitTestsCore;
using static ApiTrialTests.Actions.ClinicalRows;
using static ApiTrialTests.Actions.ClinicalWindows;
using static ApiTrialTests.WindowParts;

namespace ApiTrialTests.Actions {
	public static class ClinicalActions {
		public static readonly TrialAction[] Actions=new[] {
			#region Allergies
			new TrialAction("An allergy is added",ArrangeAllergies,x => InMedical(x,form => {
				Answer(x,nameof(FormAllergyEdit),y => {
					ChooseAllergyDef(x,y,"pollen");
					Type(y,"textDate",DateTime.Today.AddDays(-30).ToShortDateString());
					Type(y,"textReaction","Sneezing");
					Press(y,"butSave_Click");
				});
				Press(form,"butAddAllergy_Click");
			})),
			new TrialAction("An allergy gets another reaction and a date",ArrangeAllergies,x => EditAllergy(x,form => {
				Type(form,"textReaction","Rash and fever");
				Type(form,"textDate",DateTime.Today.AddDays(-10).ToShortDateString());
				Press(form,"butSave_Click");
			})),
			new TrialAction("An allergy is no longer active",ArrangeAllergies,x => EditAllergy(x,form => {
				Check(form,"checkActive",false);
				Press(form,"butSave_Click");
			})),
			new TrialAction("An allergy is saved without a change",ArrangeAllergies,x => EditAllergy(x,form => Press(form,"butSave_Click"))),
			new TrialAction("An allergy is deleted",ArrangeAllergies,x => EditAllergy(x,form => Press(form,"butDelete_Click"))),
			new TrialAction("An allergy somebody else changed meanwhile is saved",ArrangeAllergies,x => EditAllergy(x,form => {
				Type(form,"textReaction","Rash and fever");
				Press(form,"butSave_Click");
			})) {
				Read=x => x.Kept["allergy"]=GetAllergy(x.Keys["allergy"]),
				Between=x => DataCore.NonQ("UPDATE allergy SET Reaction='Swelling' WHERE AllergyNum="+POut.Long(x.Keys["allergy"])),
			},
			new TrialAction("An old allergy gets another reaction",Start,x => {
				Show(x,new FormAllergyEdit { AllergyCur=GetAllergy(x.Keys["allergy"]) },form => {
					TypeMore(form,"textReaction","rash and fever");
					Press(form,"butSave_Click");
				});
			}) { KindsOf="allergy" },
			new TrialAction("An allergy entered as Other gets its listed one",x => ArrangeOtherAllergy(x),x => ConvertAllergy(x,isTextKept:false)),
			new TrialAction("An allergy entered as Other gets its listed one and keeps the words",x => ArrangeOtherAllergy(x),x => ConvertAllergy(x,isTextKept:true)),
			new TrialAction("An allergy entered as Other is merged with one the patient has",x => {
				ArrangeOtherAllergy(x);
				AllergyT.CreateAllergy(x.Keys["patient"],x.Keys["pollen"],"Sneezing");
			},x => ConvertAllergy(x,isTextKept:false)),
			new TrialAction("An allergy entered as Other gets one that is made on the way",x => {
				ArrangeOtherAllergy(x);
				DataCore.NonQ("UPDATE allergy SET Reaction='Trial walnuts' WHERE AllergyNum="+POut.Long(x.Keys["allergy"]));
			},x => EditAllergy(x,form => {
				Answer(x,nameof(FormAllergyDefEdit),y => Press(y,"butSave_Click"));
				Answer(x,nameof(FormAllergySetup),y => Press(y,"butAdd_Click"));
				Press(form,"butConvertOther_Click");
			})),
			#endregion Allergies

			#region The list of allergies
			new TrialAction("An allergy is added to the practice's list",ArrangeAllergies,x => InAllergySetup(x,form => {
				Answer(x,nameof(FormAllergyDefEdit),y => {
					Type(y,"textDescription","Trial walnuts");
					Get<OpenPmsDental.UI.ComboBox>(y,"comboSnomedAllergyType").SelectedIndex=(int)SnomedAllergy.FoodAllergy;
					Type(y,"textUnii","ABCDE12345");
					Press(y,"butSave_Click");
				});
				Press(form,"butAdd_Click");
			})),
			new TrialAction("An allergy of the practice's list gets another name",ArrangeAllergies,x => EditAllergyDef(x,"penicillin",form => {
				Type(form,"textDescription","Trial penicillin and others like it");
				Press(form,"butSave_Click");
			})),
			new TrialAction("An allergy of the practice's list is hidden",ArrangeAllergies,x => EditAllergyDef(x,"penicillin",form => {
				Check(form,"checkHidden",true);
				Press(form,"butSave_Click");
			})),
			new TrialAction("An allergy of the practice's list is deleted",ArrangeAllergies,x => EditAllergyDef(x,"pollen",form => Press(form,"butDelete_Click"))),
			new TrialAction("An allergy of the practice's list that a patient has is deleted",ArrangeAllergies,x => EditAllergyDef(x,"penicillin",form => Press(form,"butDelete_Click"))) { ChangesNothing="it is in use, so the window refuses" },
			new TrialAction("Two allergies of the practice's list are merged",ArrangeAllergies,MergeAllergyDefs),
			new TrialAction("The allergy that means none and has a reminder is merged with another",x => {
				ArrangeAllergies(x);
				Prefs.UpdateLong(PrefName.AllergiesIndicateNone,x.Keys["penicillin"]);
				Prefs.RefreshCache();
				AddReminderRule(EhrCriterion.Allergy,x.Keys["penicillin"]);
			},MergeAllergyDefs),
			#endregion The list of allergies

			#region Problems
			new TrialAction("Two problems are added",ArrangeProblems,x => InMedical(x,form => {
				Answer(x,nameof(FormDiseaseDefs),y => {
					Select<DiseaseDef>(x,y,"gridMain",z => z.DiseaseDefNum==x.Keys["gout"],z => z.DiseaseDefNum==x.Keys["other"]);
					Press(y,"butOK_Click");
				});
				Press(form,"butAddProblem_Click");
			})),
			new TrialAction("A problem is made on the way while one is picked",ArrangeProblems,x => InMedical(x,form => {
				Answer(x,nameof(FormDiseaseDefEdit),y => {
					Type(y,"textName","Trial anemia");
					Press(y,"butSave_Click");
				});
				Answer(x,nameof(FormDiseaseDefs),y => {
					Press(y,"butAdd_Click");
					Select<DiseaseDef>(x,y,"gridMain",z => z.DiseaseName=="Trial anemia");
					Press(y,"butOK_Click");
				});
				Press(form,"butAddProblem_Click");
			})) { User=TrialUser.Administrator,OpenToAnybody=new[] { "createDisease" } },//the definition asks for a permission that few have, the patient's problem for one that most have
			new TrialAction("A problem gets a note and an end",ArrangeProblems,x => EditProblem(x,form => {
				Type(form,"textNote","Seen by the physician");
				Type(form,"textVDateStop",DateTime.Today.AddDays(-3).ToShortDateString());
				Get<WpfControls.UI.ComboBox>(form,"comboStatus").SelectedIndex=(int)ProblemStatus.Resolved;
				Press(form,"butSave_Click");
			})),
			new TrialAction("A problem is deleted",ArrangeProblems,x => EditProblem(x,form => Press(form,"butDelete_Click"))),
			new TrialAction("A problem somebody else changed meanwhile is saved",ArrangeProblems,x => EditProblem(x,form => {
				Type(form,"textNote","Seen by the physician");
				Press(form,"butSave_Click");
			})) {
				Read=x => x.Kept["problem"]=Diseases.GetOne(x.Keys["problem"]),
				Between=x => DataCore.NonQ("UPDATE disease SET PatNote='Better in summer' WHERE DiseaseNum="+POut.Long(x.Keys["problem"])),
			},
			new TrialAction("An old problem gets a note",Start,x => {
				Disease disease=Diseases.GetOne(x.Keys["disease"]);
				Patient patient=Patients.GetPat(disease.PatNum);
				Answer(x,nameof(FrmDiseaseEdit),form => {
					TypeMore(form,"textNote","seen by the physician");
					Press(form,"butSave_Click");
				});
				Show(x,new FormMedical(PatientNotes.Refresh(patient.PatNum,patient.Guarantor),patient),form => {
					Get<OpenPmsDental.UI.CheckBox>(form,"checkShowInactiveProblems").Checked=true;
					int index=Get<List<Disease>>(form,"_listDiseases").FindIndex(y => y.DiseaseNum==disease.DiseaseNum);
					Press(form,"gridDiseases_CellDoubleClick",form,At(0,index));//a problem without its definition: a message asks for Database Maintenance
				});
			}) { KindsOf="disease" },
			new TrialAction("A problem entered as Other gets its listed one",ArrangeOtherProblem,x => EditProblem(x,form => {
				PickProblem(x,"gout");
				Press(form,"butConvertOther_Click");
			})),
			new TrialAction("A problem entered as Other is merged with one the patient has",x => {
				ArrangeOtherProblem(x);
				DiseaseT.CreateDisease(x.Keys["patient"],x.Keys["gout"],DateTime.Today.AddYears(-1));
			},x => EditProblem(x,form => {
				PickProblem(x,"gout");
				Press(form,"butConvertOther_Click");
			})),
			#endregion Problems

			#region The list of problems
			new TrialAction("A problem is added to the practice's list",ArrangeProblems,x => InProblemList(x,form => {
				Answer(x,nameof(FormDiseaseDefEdit),y => {
					Type(y,"textName","Trial anemia");
					Press(y,"butSave_Click");
				});
				Press(form,"butAdd_Click");
			})) { User=TrialUser.Administrator },
			new TrialAction("A problem of the practice's list gets another name",ArrangeProblems,x => InProblemList(x,form => EditDiseaseDef(x,form,"asthma",y => {
				Type(y,"textName","Trial asthma since childhood");
				Press(y,"butSave_Click");
			}))) { User=TrialUser.Administrator },
			new TrialAction("A problem of the practice's list is hidden",ArrangeProblems,x => InProblemList(x,form => EditDiseaseDef(x,form,"asthma",y => {
				Check(y,"checkIsHidden",true);
				Press(y,"butSave_Click");
			}))) { User=TrialUser.Administrator },
			new TrialAction("A problem of the practice's list is deleted",ArrangeProblems,x => InProblemList(x,form => EditDiseaseDef(x,form,"gout",y => Press(y,"butDelete_Click")))) {
				User=TrialUser.Administrator,
			},
			new TrialAction("A problem moves up in the practice's list",ArrangeProblems,x => InProblemList(x,form => {
				Select<DiseaseDef>(x,form,"gridMain",y => y.DiseaseDefNum==x.Keys["gout"]);
				Press(form,"butUp_Click");
			})) { User=TrialUser.Administrator },
			new TrialAction("The practice's list of problems is put in the order of the alphabet",ArrangeProblems,x => InProblemList(x,form => Press(form,"butAlphabetize_Click"))) {
				User=TrialUser.Administrator,
			},
			new TrialAction("A list of problems with gaps in its order is looked at",x => {
				ArrangeProblems(x);
				DataCore.NonQ("UPDATE diseasedef SET ItemOrder=ItemOrder+3 WHERE DiseaseDefNum="+POut.Long(x.Keys["gout"]));
				DiseaseDefs.RefreshCache();
			},x => InProblemList(x,form => x.Say("The gout is the last",((DiseaseDef)Get<GridOD>(form,"gridMain").ListGridRows.Last().Tag).DiseaseDefNum==x.Keys["gout"]))) {
				ChangesNothing="the window only shows the list",
				User=TrialUser.Administrator,
			},
			new TrialAction("The practice's list of problems somebody else changed meanwhile is saved",ArrangeProblems,x => TasksCommlogWindows.InWindow(x,(FormDiseaseDefs)x.Kept["window"],
				form => EditDiseaseDef(x,form,"asthma",y => {
					Type(y,"textName","Trial asthma since childhood");
					Press(y,"butSave_Click");
				}))) {
				User=TrialUser.Administrator,
				Read=x => {
					FormDiseaseDefs formDiseaseDefs=new FormDiseaseDefs();
					formDiseaseDefs.Show();
					x.Kept["window"]=formDiseaseDefs;
				},
				Between=x => DataCore.NonQ("UPDATE diseasedef SET DiseaseName='Trial asthma of the winter' WHERE DiseaseDefNum="+POut.Long(x.Keys["asthma"])),
			},
			new TrialAction("Two problems of the practice's list are merged",x => {
				ArrangeProblems(x);
				AddReminderRule(EhrCriterion.Problem,x.Keys["diabetes"]);
				FamilyHealths.Insert(new FamilyHealth { PatNum=x.Keys["patient"],Relationship=FamilyRelationship.Parent,DiseaseDefNum=x.Keys["diabetes"],PersonName="Kim Example" });
				Prefs.UpdateLong(PrefName.ProblemsIndicateNone,x.Keys["diabetes"]);
				Prefs.RefreshCache();
			},x => InProblemList(x,form => {
				Answer(x,nameof(FormDiseaseDefMerge),y => {
					Get<RadioButton>(y,"radioKeep1").Checked=true;
					Press(y,"butOK_Click");
				});
				Select<DiseaseDef>(x,form,"gridMain",y => y.DiseaseDefNum==x.Keys["asthma"],y => y.DiseaseDefNum==x.Keys["diabetes"]);
				Press(form,"SetMergeEnabled");//the grid's MouseUp
				Press(form,"butMerge_Click");
			})) { User=TrialUser.Administrator },
			new TrialAction("The problems get the SNOMED CT codes of their ICD-9 codes",x => {
				ArrangeProblems(x);
				DataCore.NonQ("UPDATE diseasedef SET SnomedCode='',ICD9Code='001.1' WHERE DiseaseDefNum="+POut.Long(x.Keys["gout"]));
				DiseaseDefs.RefreshCache();
			},x => Show(x,new FormSnomeds(),form => Press(form,"butMapToSnomed_Click"))) { User=TrialUser.Administrator },
			#endregion The list of problems

			#region Medications
			new TrialAction("A medication is added to a patient",ArrangeMedications,x => InMedical(x,form => {
				PickMedication(x,"third");
				Answer(x,nameof(FormMedPat),y => {
					Type(y,"textPatNote","One a day");
					Type(y,"textDateStart",DateTime.Today.ToShortDateString());
					Press(y,"butSave_Click");
				});
				Press(form,"butAdd_Click");
			})),
			new TrialAction("A medication of a patient gets other instructions and another provider",ArrangeMedications,x => EditMedicationPat(x,form => {
				Type(form,"textPatNote","Two each morning");
				Get<OpenPmsDental.UI.ComboBox>(form,"comboProv").SelectedIndex=0;
				Press(form,"butSave_Click");
			})),
			new TrialAction("A medication of a patient ends today",ArrangeMedications,x => EditMedicationPat(x,form => {
				Press(form,"butTodayStop_Click");
				Press(form,"butSave_Click");
			})),
			new TrialAction("A medication is removed from a patient",ArrangeMedications,x => EditMedicationPat(x,form => Press(form,"butRemove_Click"))),
			new TrialAction("A medication a prescription made, without a number, is removed",x => {
				ArrangeMedications(x);
				x.Keys["medicationpat"]=MedicationPats.Insert(new MedicationPat { PatNum=x.Keys["patient"],MedDescript="Trial amoxicillin 500 mg",PatNote="",ErxGuid="TRIAL-1",RxCui=723,
					DateStart=DateTime.Today.AddDays(-5) });
			},x => EditMedicationPat(x,form => Press(form,"butRemove_Click"))),
			new TrialAction("A medication of a patient somebody else changed meanwhile is saved",ArrangeMedications,x => EditMedicationPat(x,form => {
				Type(form,"textPatNote","Two each morning");
				Press(form,"butSave_Click");
			})) {
				Read=x => x.Kept["medicationpat"]=MedicationPats.GetOne(x.Keys["medicationpat"]),
				Between=x => DataCore.NonQ("UPDATE medicationpat SET PatNote='With food' WHERE MedicationPatNum="+POut.Long(x.Keys["medicationpat"])),
			},
			new TrialAction("An old medication of a patient gets other instructions",Start,x => {
				MedicationPat medicationPat=MedicationPats.GetOne(x.Keys["medicationpat"]);
				Show(x,new FormMedPat { MedicationPatCur=medicationPat },form => {
					TypeMore(form,"textPatNote","two each morning");
					Press(form,"butSave_Click");
				});
			}) { KindsOf="medicationpat" },
			#endregion Medications

			#region The list of medications
			new TrialAction("A generic medication is added to the practice's list",ArrangeMedications,x => InMedicationList(x,form => {
				Answer(x,nameof(FormMedicationEdit),y => {
					Type(y,"textMedName","Trial ibuprofen");
					Type(y,"textNotes","Ask about the stomach");
					Press(y,"butSave_Click");
				});
				Press(form,"butAddGeneric_Click");
			})),
			new TrialAction("A new generic medication is given up",ArrangeMedications,x => InMedicationList(x,form => {
				Answer(x,nameof(FormMedicationEdit),y => Press(y,"butDelete_Click"));
				Press(form,"butAddGeneric_Click");
			})),
			new TrialAction("A brand is added to the practice's list",ArrangeMedications,x => InMedicationList(x,form => {
				Answer(x,nameof(FormMedicationEdit),y => {
					Type(y,"textMedName","Trial brand of lisinopril");
					Press(y,"butSave_Click");
				});
				Select<Medication>(x,form,"gridAllMedications",y => y.MedicationNum==x.Keys["lisinopril"]);
				Press(form,"butAddBrand_Click");
			})),
			new TrialAction("A medication of the practice's list gets other notes and is hidden",ArrangeMedications,x => EditMedication(x,"lisinopril",form => {
				Type(form,"textNotes","Ask about the blood pressure");
				Check(form,"checkHidden",true);
				Press(form,"butSave_Click");
			})),
			new TrialAction("A medication of the practice's list is deleted",ArrangeMedications,x => EditMedication(x,"third",form => Press(form,"butDelete_Click"))),
			new TrialAction("A medication of the practice's list that a patient takes is deleted",ArrangeMedications,x => EditMedication(x,"lisinopril",form => Press(form,"butDelete_Click"))) { ChangesNothing="it is in use, so the window refuses" },
			new TrialAction("A medication gets its code in the list",ArrangeMedications,x => PickRxNorm(x,"third","1191")),
			new TrialAction("A medication gets a code in the list that another medication has",ArrangeMedications,x => PickRxNorm(x,"third","6809")),
			new TrialAction("An old medication of the practice's list is hidden or shown again",Start,x => Show(x,new FormMedicationEdit { MedicationCur=Medications.GetMedication(x.Keys["medication"]) },form => {
				Check(form,"checkHidden",!Get<OpenPmsDental.UI.CheckBox>(form,"checkHidden").Checked);
				Press(form,"butSave_Click");
			})) { KindsOf="medication" },
			new TrialAction("Two medications of the practice's list are merged",ArrangeMedications,MergeMedications) { User=TrialUser.Administrator },
			new TrialAction("The medication that means none and has a reminder is merged with another",x => {
				ArrangeMedications(x);
				Prefs.UpdateLong(PrefName.MedicationsIndicateNone,x.Keys["third"]);
				Prefs.RefreshCache();
				AddReminderRule(EhrCriterion.Medication,x.Keys["third"]);
				AddMedicationPat(x,"third","One a day");
			},MergeMedications) { User=TrialUser.Administrator },
			new TrialAction("Medications are read from a file",ArrangeMedications,x => {
				//The window's own handler asks for the file first; the rest is what it does.
				string fileName=Path.Combine(x.Folder,"medications.txt");
				File.WriteAllText(fileName,"Trial naproxen\tTrial naproxen\tWith food\t7258\r\nTrial brand of naproxen\tTrial naproxen\t\t0\r\nTrial lisinopril\tTrial lisinopril\t\t29046\r\n");
				List<Medication> listMedications=MedicationL.GetMedicationsFromFile(fileName);
				x.Say("In the file",listMedications.Count);
				int countAdded=0;
				x.Say("Saved",ClinicalL.TrySave(() => countAdded=MedicationL.ImportMedications(listMedications,Medications.GetList())));
				ClinicalL.SetInvalid(InvalidType.Medications);
				x.Say("Added",countAdded);
			}),
			new TrialAction("A medication is found by its code or made",x => {
				StartEhr(x);
				AddTobaccoCodes();
			},x => InMedical(x,form => {
				Answer(x,nameof(FormMedPat),y => Press(y,"butSave_Click"));
				ChooseIntervention(x,form,"198029");
				Press(form,"butIntervention_Click");
			})),
			#endregion The list of medications

			#region The family's history
			new TrialAction("The health history of a parent is added",ArrangeProblems,x => {
				Show(x,new FormFamilyHealthEdit { FamilyHealthCur=new FamilyHealth { PatNum=x.Keys["patient"],IsNew=true } },form => {
					PickProblem(x,"diabetes");
					Press(form,"butPick_Click");
					Type(form,"textName","Kim Example");
					Press(form,"butSave_Click");
				});
			}),
			new TrialAction("The health history of a sibling gets another problem",ArrangeFamilyHealth,x => EditFamilyHealth(x,form => {
				PickProblem(x,"asthma");
				Press(form,"butPick_Click");
				Press(form,"butSave_Click");
			})),
			new TrialAction("The health history of a sibling is deleted",ArrangeFamilyHealth,x => EditFamilyHealth(x,form => Press(form,"butDelete_Click"))),
			#endregion The family's history

			#region The Medical window
			new TrialAction("The notes of the health history are changed",Start,x => InMedical(x,form => {
				Type(form,"textMedUrgNote","Uses a wheelchair");
				Type(form,"textMedical","Had surgery in spring");
				Type(form,"textMedicalComp","Asked by telephone");
				Type(form,"textService","Prefers mornings");
				Check(form,"checkPremed",true);
				Press(form,"butSave_Click");
			})),
			new TrialAction("The health history is saved without a change",Start,x => InMedical(x,form => Press(form,"butSave_Click"))),
			new TrialAction("The current medications are documented",x => {
				StartEhr(x);
				AddDirectCode(CqmCatalog.ROLE_CMS68_MEDS_DOCUMENTED,"428191000124101","Documentation of current medications");
			},x => InMedical(x,form => {
				Get<RadioButton>(form,"radioMedsDocumentedYes").Checked=true;
				Get<System.Windows.Forms.ComboBox>(form,"comboSmokeStatus").SelectedIndex=4;
				Press(form,"butSave_Click");
			})),
			new TrialAction("The current medications are documented before the codes are imported",x => {
				StartEhr(x);
				DataCore.NonQ("DELETE FROM ehrcode");
				EhrCodes.UpdateList();
			},x => InMedical(x,form => {
				Get<RadioButton>(form,"radioMedsDocumentedYes").Checked=true;
				Press(form,"butSave_Click");
			})),
			new TrialAction("The current medications were not documented after all",x => {
				StartEhr(x);
				AddDirectCode(CqmCatalog.ROLE_CMS68_MEDS_DOCUMENTED,"428191000124101","Documentation of current medications");
				AddEhrCode(CqmCatalog.OID_REASON_ACUTE_HEALTH_CRISIS,"397776000","SNOMEDCT","Acute illness");
				EhrMeasureEvents.Insert(new EhrMeasureEvent { PatNum=x.Keys["patient"],DateTEvent=DateTime.Today.AddMinutes(1),EventType=EhrMeasureEventType.CurrentMedsDocumented,
					CodeValueEvent="428191000124101",CodeSystemEvent="SNOMEDCT",CodeValueResult="",CodeSystemResult="",MoreInfo="",TobaccoCessationDesire=0 });
			},x => InMedical(x,form => {
				Answer(x,nameof(FormEhrNotPerformedEdit),y => {
					Get<System.Windows.Forms.ComboBox>(y,"comboCodeReason").SelectedIndex=1;
					Type(y,"textNote","Came with a fever");
					Press(y,"butSave_Click");
				});
				Get<RadioButton>(form,"radioMedsDocumentedNo").Checked=true;
				Press(form,"butSave_Click");
			})),
			#endregion The Medical window

			#region Reconcile
			new TrialAction("The allergies are reconciled",ArrangeAllergies,x => Show(x,MakeReconcileAllergy(x),form => {
				RemoveReconciled<Allergy>(form,"_listAllergiesReconcile","gridAllergyReconcile",y => y.AllergyNum==x.Keys["second allergy"]);
				Press(form,"butSave_Click");
			})),
			new TrialAction("The allergies are reconciled to none",ArrangeAllergies,x => Show(x,MakeReconcileAllergy(x),form => {
				RemoveReconciled<Allergy>(form,"_listAllergiesReconcile","gridAllergyReconcile",y => true);
				Press(form,"butSave_Click");
			})),
			new TrialAction("The allergies are reconciled while somebody adds one",ArrangeAllergies,x => TasksCommlogWindows.InWindow(x,(FormReconcileAllergy)x.Kept["window"],form => {
				RemoveReconciled<Allergy>(form,"_listAllergiesReconcile","gridAllergyReconcile",y => y.AllergyNum==x.Keys["second allergy"]);
				Press(form,"butSave_Click");
			})) {
				Read=x => {
					FormReconcileAllergy formReconcileAllergy=MakeReconcileAllergy(x);
					formReconcileAllergy.Show();
					x.Kept["window"]=formReconcileAllergy;
				},
				Between=x => DataCore.NonQ("INSERT INTO allergy (AllergyDefNum,PatNum,Reaction,StatusIsActive) VALUES ("+POut.Long(x.Keys["other"])+","+POut.Long(x.Keys["patient"])+",'Dust',1)"),
			},
			new TrialAction("The problems are reconciled",ArrangeProblems,x => {
				FormReconcileProblem formReconcileProblem=new FormReconcileProblem(GetPatient(x));
				formReconcileProblem.ListDiseasesNew=new List<Disease> { new Disease { IsNew=true,ProbStatus=ProblemStatus.Active,DateStart=DateTime.Today.AddDays(-20),PatNote="",SnomedProblemType="" } };
				formReconcileProblem.ListDiseaseDefsNew=new List<DiseaseDef> { new DiseaseDef { IsNew=true,DiseaseName="Trial anemia",SnomedCode="271737000",ICD9Code="",Icd10Code="" } };
				Show(x,formReconcileProblem,form => {
					RemoveReconciled<Disease>(form,"_listDiseasesReconcile","gridProbReconcile",y => y.DiseaseNum==x.Keys["second problem"]);
					Press(form,"butSave_Click");
				});
			}),
			new TrialAction("The medications are reconciled",x => {
				ArrangeMedications(x);
				MedicationPats.Insert(new MedicationPat { PatNum=x.Keys["patient"],MedicationNum=x.Keys["third"],PatNote="",MedDescript="",ErxGuid="",DateStart=DateTime.Today.AddYears(-2),
					DateStop=DateTime.Today.AddYears(-1) });
				DataCore.NonQ("UPDATE medicationpat SET DateTStamp=NOW()-INTERVAL 40 DAY WHERE PatNum="+POut.Long(x.Keys["patient"]));
			},x => {
				FormReconcileMedication formReconcileMedication=new FormReconcileMedication(GetPatient(x));
				formReconcileMedication.ListMedicationPatsNew=new List<MedicationPat> { new MedicationPat { IsNew=true,PatNum=x.Keys["patient"],MedDescript="Trial atorvastatin",RxCui=83367,
					PatNote="In the evening",ErxGuid="",DateStart=DateTime.Today.AddDays(-7) } };
				Show(x,formReconcileMedication,form => {
					RemoveReconciled<MedicationPat>(form,"_listMedicationPatsReconcile","gridMedReconcile",y => y.MedicationPatNum==x.Keys["second medicationpat"]);
					Press(form,"butSave_Click");
				});
			}),
			#endregion Reconcile

			#region Vital signs
			new TrialAction("Vital signs are added",ArrangeVitals,x => Show(x,MakeNewVitals(x),form => {
				Type(form,"textHeight","68");
				Type(form,"textWeight","165");
				TypeBloodPressure(form);
			})),
			new TrialAction("Vital signs get another weight and a note",ArrangeVitals,x => EditVitals(x,form => {
				Type(form,"textWeight","170.5");
				Type(form,"textNotes","With shoes");
				Press(form,"butSave_Click");
			})),
			new TrialAction("Vital signs are deleted",ArrangeVitals,x => EditVitals(x,form => Press(form,"butDelete_Click"))),
			new TrialAction("Vital signs of a pregnant patient, with the definition the practice has",x => {
				ArrangeVitals(x);
				x.Keys["pregnant"]=AddDiseaseDef("Trial pregnancy",PREGNANT);
			},x => Show(x,MakeNewVitals(x),form => {
				TickPregnant(form);
				TypeBloodPressure(form);
			})),
			new TrialAction("Vital signs of a pregnant patient, with a definition made for it",x => {
				ArrangeVitals(x);
				RemovePregnancyDefs();
			},x => Show(x,MakeNewVitals(x),form => {
				TickPregnant(form);
				TypeBloodPressure(form);
			})),
			new TrialAction("Pregnant is ticked and the vital signs are given up",x => {
				ArrangeVitals(x);
				RemovePregnancyDefs();
			},x => {
				Show(x,MakeNewVitals(x),TickPregnant);
				x.Say("Definitions",DataCore.GetScalar("SELECT COUNT(*) FROM diseasedef WHERE DiseaseName='Pregnant'")=="0" ? "none" : "one");
			}),
			new TrialAction("Vital signs of a pregnant patient whose code the list has no column for",x => {
				ArrangeVitals(x);
				RemovePregnancyDefs();
				Prefs.UpdateString(PrefName.PregnancyDefaultCodeSystem,"LOINC");
				Prefs.RefreshCache();
			},x => Show(x,MakeNewVitals(x),form => {
				TickPregnant(form);
				TypeBloodPressure(form);
			})),
			new TrialAction("A height and a weight were not measured",ArrangeNotPerformed,x => Show(x,MakeNewVitals(x),form => {
				AnswerNotPerformed(x);
				Check(form,"checkNotPerf",true);
				TypeBloodPressure(form);
			})),
			new TrialAction("A height and a weight were measured after all",ArrangeVitalsNotPerformed,x => EditVitals(x,form => {
				Check(form,"checkNotPerf",false);
				Type(form,"textWeight","165");
				Press(form,"butSave_Click");
			})),
			new TrialAction("What was not measured gets another note",ArrangeVitalsNotPerformed,x => EditNotPerformed(x,form => {
				Type(form,"textNote","The scale is broken");
				Press(form,"butSave_Click");
			})),
			new TrialAction("What was not measured is deleted, and the vital signs lose it",ArrangeVitalsNotPerformed,x => EditNotPerformed(x,form => Press(form,"butDelete_Click"))),
			new TrialAction("Vital signs with what was not measured are deleted",ArrangeVitalsNotPerformed,x => EditVitals(x,form => Press(form,"butDelete_Click"))),
			new TrialAction("Old vital signs get another weight",x => {
				Start(x);
				AddVitalsCodes();
			},x => {
				Vitalsign vitalsign=Vitalsigns.GetOne(x.Keys["vitalsign"]);
				if(Patients.GetPat(vitalsign.PatNum)==null) {
					x.Say("Not possible","the patient is gone, so no window shows it");
					return;
				}
				Show(x,new FormVitalsignEdit2014 { VitalsignCur=vitalsign },form => {
					Type(form,"textDateTaken",DateTime.Today.AddDays(-1).ToShortDateString());
					Type(form,"textHeight","68");
					Type(form,"textWeight","165");
					Press(form,"butSave_Click");
				});
			}) { KindsOf="vitalsign" },
			#endregion Vital signs
		};

		public static readonly TrialRace[] Races=new[] {
			new TrialRace("Two add an allergy to one patient",ArrangeAllergies,x => AddAllergyAtOnce(x,"pollen","Sneezing"),x => AddAllergyAtOnce(x,"other","Dust"),SayAllergies),
			new TrialRace("One changes an allergy while another deletes the second",ArrangeAllergies,x => EditAllergy(x,form => {
				Type(form,"textReaction","Rash and fever");
				Press(form,"butSave_Click");
			}),x => Show(x,new FormAllergyEdit { AllergyCur=GetAllergy(x.Keys["second allergy"]) },form => Press(form,"butDelete_Click")),SayAllergies),
			new TrialRace("Two give a patient the same medication that the practice's list does not have",x => {
				StartEhr(x);
				AddTobaccoCodes();
			},FindMedicationAtOnce,FindMedicationAtOnce,x => x.Say("In the list",DataCore.GetScalar("SELECT COUNT(*) FROM medication WHERE RxCui=198029"))),
		};

		#region Allergies
		private static Allergy GetAllergy(long allergyNum) {
			return Allergies.GetOne(allergyNum);
		}

		private static void EditAllergy(TrialContext trialContext,Action<FormAllergyEdit> action) {
			Allergy allergy=trialContext.Kept.TryGetValue("allergy",out object? kept) ? (Allergy)kept : GetAllergy(trialContext.Keys["allergy"]);
			Show(trialContext,new FormAllergyEdit { AllergyCur=allergy },action);
		}

		private static void ChooseAllergyDef(TrialContext trialContext,object window,string allergyDef) {
			Get<OpenPmsDental.UI.ComboBox>(window,"comboAllergies").SelectedIndex=Get<List<AllergyDef>>(window,"_listAllergyDefs")
				.FindIndex(x => x.AllergyDefNum==trialContext.Keys[allergyDef]);
		}

		private static void ArrangeOtherAllergy(TrialContext trialContext) {
			ArrangeAllergies(trialContext);
			trialContext.Keys["allergy"]=AllergyT.CreateAllergy(trialContext.Keys["patient"],trialContext.Keys["other"],"pollen").AllergyNum;
		}

		private static void ConvertAllergy(TrialContext trialContext,bool isTextKept) {
			EditAllergy(trialContext,form => {
				Answer(trialContext,nameof(FormAllergySetup),x => {
					Get<GridOD>(x,"gridMain").SetSelected(Get<List<AllergyDef>>(x,"_listAllergyDefs").FindIndex(y => y.AllergyDefNum==trialContext.Keys["pollen"]),true);
					Press(x,"butOK_Click");
				});
				Check(form,"checkKeepOtherText",isTextKept);
				Press(form,"butConvertOther_Click");
			});
		}

		private static void InAllergySetup(TrialContext trialContext,Action<FormAllergySetup> action) {
			Show(trialContext,new FormAllergySetup(),action);
		}

		private static void EditAllergyDef(TrialContext trialContext,string allergyDef,Action<Form> action) {
			InAllergySetup(trialContext,form => {
				Answer(trialContext,nameof(FormAllergyDefEdit),action);
				int index=IndexOfAllergyDef(trialContext,form,allergyDef);
				Get<GridOD>(form,"gridMain").SetSelected(index,true);
				Press(form,"gridMain_CellDoubleClick",form,At(0,index));
			});
		}

		private static int IndexOfAllergyDef(TrialContext trialContext,object window,string allergyDef) {
			return Get<List<AllergyDef>>(window,"_listAllergyDefs").FindIndex(x => x.AllergyDefNum==trialContext.Keys[allergyDef]);
		}

		///<summary>The first of the list is kept, latex; penicillin goes.</summary>
		private static void MergeAllergyDefs(TrialContext trialContext) {
			InAllergySetup(trialContext,form => {
				Get<GridOD>(form,"gridMain").SetSelected(IndexOfAllergyDef(trialContext,form,"latex"),true);
				Get<GridOD>(form,"gridMain").SetSelected(IndexOfAllergyDef(trialContext,form,"penicillin"),true);
				Press(form,"buttonMerge_Click");
			});
		}

		private static void AddAllergyAtOnce(TrialContext trialContext,string allergyDef,string reaction) {
			Show(trialContext,new FormAllergyEdit { AllergyCur=new Allergy { PatNum=trialContext.Keys["patient"],StatusIsActive=true,IsNew=true } },form => {
				ChooseAllergyDef(trialContext,form,allergyDef);
				Type(form,"textReaction",reaction);
				Press(form,"butSave_Click");
			});
		}

		private static void SayAllergies(TrialContext trialContext) {
			trialContext.Say("Reactions",Join(Allergies.Refresh(trialContext.Keys["patient"]).Select(x => x.Reaction).OrderBy(x => x,StringComparer.Ordinal)));
		}
		#endregion Allergies

		#region Problems
		private static void EditProblem(TrialContext trialContext,Action<Form> action) {
			Disease disease=trialContext.Kept.TryGetValue("problem",out object? kept) ? (Disease)kept : Diseases.GetOne(trialContext.Keys["problem"]);
			ShowFrm(trialContext,new FrmDiseaseEdit(disease),action);
		}

		private static void ArrangeOtherProblem(TrialContext trialContext) {
			ArrangeProblems(trialContext);
			trialContext.Keys["problem"]=DiseaseT.CreateDisease(trialContext.Keys["patient"],trialContext.Keys["other"],DateTime.Today.AddYears(-1),patNote:"gout").DiseaseNum;
		}

		private static void InProblemList(TrialContext trialContext,Action<FormDiseaseDefs> action) {
			Show(trialContext,new FormDiseaseDefs(),action);
		}

		private static void EditDiseaseDef(TrialContext trialContext,FormDiseaseDefs form,string problem,Action<Form> action) {
			Answer(trialContext,nameof(FormDiseaseDefEdit),action);
			Select<DiseaseDef>(trialContext,form,"gridMain",x => x.DiseaseDefNum==trialContext.Keys[problem]);
			Press(form,"gridMain_CellDoubleClick",form,At(0,0));//it takes the chosen row
		}

		private static void ArrangeFamilyHealth(TrialContext trialContext) {
			ArrangeProblems(trialContext);
			trialContext.Keys["family health"]=FamilyHealths.Insert(new FamilyHealth { PatNum=trialContext.Keys["patient"],Relationship=FamilyRelationship.Sibling,
				DiseaseDefNum=trialContext.Keys["diabetes"],PersonName="Sam Example" });
		}

		private static void EditFamilyHealth(TrialContext trialContext,Action<FormFamilyHealthEdit> action) {
			FamilyHealth familyHealth=FamilyHealths.GetFamilyHealthForPat(trialContext.Keys["patient"]).Single(x => x.FamilyHealthNum==trialContext.Keys["family health"]);
			Show(trialContext,new FormFamilyHealthEdit { FamilyHealthCur=familyHealth },action);
		}
		#endregion Problems

		#region Medications
		private static void EditMedicationPat(TrialContext trialContext,Action<FormMedPat> action) {
			MedicationPat medicationPat=trialContext.Kept.TryGetValue("medicationpat",out object? kept) ? (MedicationPat)kept : MedicationPats.GetOne(trialContext.Keys["medicationpat"]);
			Show(trialContext,new FormMedPat { MedicationPatCur=medicationPat },action);
		}

		private static void InMedicationList(TrialContext trialContext,Action<FormMedications> action) {
			Show(trialContext,new FormMedications(),action);
		}

		private static int IndexOfMedication(TrialContext trialContext,object window,string medication) {
			return Get<GridOD>(window,"gridAllMedications").ListGridRows.FindIndex(x => ((Medication)x.Tag).MedicationNum==trialContext.Keys[medication]);
		}

		private static void EditMedication(TrialContext trialContext,string medication,Action<Form> action) {
			InMedicationList(trialContext,form => {
				Answer(trialContext,nameof(FormMedicationEdit),action);
				Press(form,"gridAllMedications_CellDoubleClick",form,At(0,IndexOfMedication(trialContext,form,medication)));
			});
		}

		///<summary>The click on the RxNorm column, and the code that is searched there.</summary>
		private static void PickRxNorm(TrialContext trialContext,string medication,string code) {
			InMedicationList(trialContext,form => {
				Answer(trialContext,nameof(FormRxNorms),x => {
					Type(x,"textCode",code);
					Check(x,"checkIgnore",false);
					Press(x,"FillGrid",true);
					Get<GridOD>(x,"gridMain").SetSelected(0,true);
					Press(x,"butOK_Click");
				});
				Press(form,"gridAllMedications_CellClick",form,At(3,IndexOfMedication(trialContext,form,medication)));
			});
		}

		///<summary>The third medication becomes the first.</summary>
		private static void MergeMedications(TrialContext trialContext) {
			Show(trialContext,new FormMedicationMerge(),form => {
				PickMedication(trialContext,"lisinopril");
				Press(form,"butChangeMedInto_Click");
				PickMedication(trialContext,"third");
				Press(form,"butChangeMedFrom_Click");
				Press(form,"butMerge_Click");
			});
		}

		///<summary>What the Tobacco Use tab needs to be there: a screening, and a medication for stopping that the practice's list does not have.</summary>
		internal static void AddTobaccoCodes() {
			AddEhrCode(CqmCatalog.OID_TOBACCO_SCREENING,"72166-2","LOINC","Tobacco smoking status");
			AddEhrCode(CqmCatalog.OID_TOBACCO_PHARMACOTHERAPY,"198029","RXNORM","Trial nicotine patch");
			AddEhrCode(CqmCatalog.OID_TOBACCO_COUNSELING,"171055003","SNOMEDCT","Pregnancy smoking education");
			DataCore.NonQ("DELETE FROM medication WHERE RxCui=198029");
			Medications.RefreshCache();
		}

		private static void ChooseIntervention(TrialContext trialContext,FormMedical form,string code) {
			Get<RadioButton>(form,"radioAllInterventions").Checked=true;
			int index=Get<List<EhrCode>>(form,"_listEhrCodesInterventions").FindIndex(x => x.CodeValue==code);
			if(index<0) {
				trialContext.Say("Not in the list","comboInterventionCode");
				return;
			}
			Get<System.Windows.Forms.ComboBox>(form,"comboInterventionCode").SelectedIndex=index;
		}

		private static void FindMedicationAtOnce(TrialContext trialContext) {
			Medication? medication=Medications.GetMedicationFromDbByRxCui(198029);
			if(medication==null) {//as the Medical window finds or makes it
				if(OpenPmsDentalBusiness.Api.Clinical.ClinicalCalls.IsOn()) {
					OpenPmsDentalBusiness.Api.Clinical.HealthSaves.FindOrCreateMedication(198029);
				}
				else {
					medication=new Medication { MedName="Trial nicotine patch",RxCui=198029,Notes="" };
					medication.GenericNum=Medications.Insert(medication);
					Medications.Update(medication);
				}
			}
			trialContext.Said.Clear();
		}
		#endregion Medications

		#region Reconcile
		///<summary>A received allergy the patient does not have, with a definition the practice does not have.</summary>
		private static FormReconcileAllergy MakeReconcileAllergy(TrialContext trialContext) {
			return new FormReconcileAllergy(GetPatient(trialContext)) {
				ListAllergiesNew=new List<Allergy> { new Allergy { IsNew=true,Reaction="Hives",StatusIsActive=true,SnomedReaction="",DateAdverseReaction=DateTime.Today.AddDays(-20) } },
				ListAllergyDefsNew=new List<AllergyDef> { new AllergyDef { IsNew=true,Description="Trial codeine",SnomedType=SnomedAllergy.DrugAllergy,UniiCode="TRIALUNII1" } },
			};
		}

		private static void RemoveReconciled<T>(object window,string field,string grid,Func<T,bool> which) {
			List<T> listRows=Get<List<T>>(window,field);
			for(int i=0;i<listRows.Count;i++) {
				Get<GridOD>(window,grid).SetSelected(i,which(listRows[i]));
			}
			Press(window,"butRemoveRec_Click");
		}
		#endregion Reconcile

		#region Vital signs
		private static void ArrangeVitals(TrialContext trialContext) {
			ArrangeProblems(trialContext);
			AddVitalsCodes();
			trialContext.Keys["vital signs"]=Vitalsigns.Insert(new Vitalsign { PatNum=trialContext.Keys["patient"],DateTaken=DateTime.Today.AddDays(-30),Height=68,Weight=160,BpSystolic=118,
				BpDiastolic=76,Pulse=64,HeightExamCode="8302-2",WeightExamCode="29463-7",BMIExamCode="",WeightCode="",Documentation="" });
		}

		private static void AddVitalsCodes() {
			AddLoinc("8302-2","Body height");
			AddLoinc("29463-7","Body weight");
		}

		private static FormVitalsignEdit2014 MakeNewVitals(TrialContext trialContext) {
			return new FormVitalsignEdit2014 { VitalsignCur=new Vitalsign { PatNum=trialContext.Keys["patient"],DateTaken=DateTime.Today,IsNew=true } };
		}

		private static void EditVitals(TrialContext trialContext,Action<FormVitalsignEdit2014> action) {
			Show(trialContext,new FormVitalsignEdit2014 { VitalsignCur=Vitalsigns.GetOne(trialContext.Keys["vital signs"]) },action);
		}

		private static void TypeBloodPressure(FormVitalsignEdit2014 form) {
			Type(form,"textBPs","124");
			Type(form,"textBPd","80");
			Type(form,"textPulse","66");
			Press(form,"butSave_Click");
		}

		private static void TickPregnant(FormVitalsignEdit2014 form) {
			Check(form,"checkPregnant",true);
		}

		private static void RemovePregnancyDefs() {
			DataCore.NonQ("UPDATE diseasedef SET SnomedCode='' WHERE SnomedCode='"+PREGNANT+"'");
			DiseaseDefs.RefreshCache();
		}

		///<summary>A direct reference code of a measure, by its role.</summary>
		internal static void AddDirectCode(string role,string code,string description) {
			CqmDirectCodeRole directCodeRole=CqmCatalog.GetDirectCodeRole(role);
			AddEhrCode(CqmCatalog.GetDirectCodeKey(directCodeRole.CmsId,directCodeRole.Role),code,directCodeRole.CodeSystem,description);
		}

		private static void ArrangeNotPerformed(TrialContext trialContext) {
			ArrangeVitals(trialContext);
			AddDirectCode(CqmCatalog.ROLE_CMS69_BMI,"39156-5","Body mass index (BMI) [Ratio]");
			AddEhrCode(CqmCatalog.OID_REASON_PATIENT_DECLINED,"105480006","SNOMEDCT","Refused by the patient");
		}

		private static void AnswerNotPerformed(TrialContext trialContext) {
			Answer(trialContext,nameof(FormEhrNotPerformedEdit),form => {
				Get<System.Windows.Forms.ComboBox>(form,"comboCodeReason").SelectedIndex=Get<System.Windows.Forms.ComboBox>(form,"comboCodeReason").Items.Count-1;
				Type(form,"textNote","Did not want to");
				Press(form,"butSave_Click");
			});
		}

		private static void ArrangeVitalsNotPerformed(TrialContext trialContext) {
			ArrangeNotPerformed(trialContext);
			trialContext.Keys["not performed"]=EhrNotPerformeds.Insert(new EhrNotPerformed { PatNum=trialContext.Keys["patient"],ProvNum=trialContext.Keys["provider"],CodeValue="39156-5",
				CodeSystem="LOINC",CodeValueReason="105480006",CodeSystemReason="SNOMEDCT",Note="Did not want to",DateEntry=DateTime.Today.AddDays(-30) });
			DataCore.NonQ("UPDATE vitalsign SET Height=0,Weight=0,EhrNotPerformedNum="+POut.Long(trialContext.Keys["not performed"])+" WHERE VitalsignNum="+POut.Long(trialContext.Keys["vital signs"]));
		}

		///<summary>From the list of what was not performed.</summary>
		private static void EditNotPerformed(TrialContext trialContext,Action<FormEhrNotPerformedEdit> action) {
			EhrNotPerformed ehrNotPerformed=EhrNotPerformeds.GetOne(trialContext.Keys["not performed"]);
			Show(trialContext,new FormEhrNotPerformedEdit { EhrNotPerfCur=ehrNotPerformed,SelectedItemIndex=(int)EhrNotPerformedItem.BMIExam },action);
		}
		#endregion Vital signs
	}
}
