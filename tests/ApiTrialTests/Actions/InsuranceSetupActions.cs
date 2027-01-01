// The insurance setup and fees area: what staff do in Edit Insurance Plan, the Family module and the list of plans (docs/specs/api-insurance-setup.md; port note
// MA-ROUTE-INS). Fees, lists and maintenance: the InsuranceSetup files beside this one.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using UnitTestsCore;
using static ApiTrialTests.Actions.InsuranceSetupRows;
using static ApiTrialTests.WindowParts;

namespace ApiTrialTests.Actions {
	public static class InsuranceSetupActions {
		public static readonly TrialAction[] Actions=new[] {
			#region Benefits
			MakeCoverage("The yearly maximum of a plan is changed",EnumPermType.InsPlanEdit,ArrangePlan,
				x => EditCoverage(x,form => EditBenefits(x,form,y => Type(y,"textAnnualMax","2000")))),
			MakeCoverage("The deductible of a plan is changed",EnumPermType.InsPlanEdit,ArrangePlan,x => EditCoverage(x,form => EditBenefits(x,form,y => Type(y,"textDeductible","100")))),
			MakeCoverage("The family maximum and deductible of a plan are entered",EnumPermType.InsPlanEdit,ArrangePlan,x => EditCoverage(x,form => EditBenefits(x,form,y => {
				Type(y,"textAnnualMaxFam","3000");
				Type(y,"textDeductibleFam","150");
			}))),
			MakeCoverage("The percentages of a plan are changed",EnumPermType.InsPlanEdit,ArrangePlan,x => EditCoverage(x,form => EditBenefits(x,form,y => {
				Type(y,"textCrowns","60");
				Type(y,"textRoutinePrev","80");
				Type(y,"textEndo","70");
			}))),
			MakeCoverage("The percentage of crowns is emptied",EnumPermType.InsPlanEdit,ArrangePlan,x => EditCoverage(x,form => EditBenefits(x,form,y => Type(y,"textCrowns","")))),
			MakeCoverage("The benefits of a plan run from July",EnumPermType.InsPlanEdit,ArrangePlan,x => EditCoverage(x,form => EditBenefits(x,form,y => {
				Get<OpenPmsDental.UI.CheckBox>(y,"checkCalendarYear").Checked=false;
				Press(y,"checkCalendarYear_Click");
				Type(y,"textMonth","7");
			}))),
			MakeCoverage("The orthodontic benefits of a plan are entered",EnumPermType.InsPlanEdit,ArrangePlan,x => EditCoverage(x,form => EditBenefits(x,form,y => {
				Type(y,"textOrthoMax","1500");
				Type(y,"textOrthoPercent","50");
				Type(y,"textOrthoAge","19");
			}))),
			MakeCoverage("The waiting periods of a plan are entered",EnumPermType.InsPlanEdit,ArrangePlan,x => EditCoverage(x,form => EditBenefits(x,form,y => {
				Type(y,"textWaitCrowns","12");
				Type(y,"textWaitProsth","12");
			}))),
			MakeCoverage("The percentage of one code is added to a plan",EnumPermType.InsPlanEdit,ArrangePlan,x => EditCoverage(x,form => EditBenefits(x,form,y => {
				x.Windows[nameof(FormBenefitEdit)]=formBenefit => {
					Get<System.Windows.Forms.RadioButton>(formBenefit,"radioProcCode").Checked=true;
					Type(formBenefit,"textProcCode",CROWN);
					Get<OpenPmsDental.UI.ComboBox>(formBenefit,"listBenefitType").SelectedIndex=(int)InsBenefitType.CoInsurance;
					Type(formBenefit,"textPercent","20");
					Press(formBenefit,"butSave_Click");
				};
				Press(y,"butAddBenefit_Click");
			}))),
			MakeCoverage("A benefit of this patient alone is added",EnumPermType.InsPlanEdit,ArrangePlan,x => EditCoverage(x,form => EditBenefits(x,form,y => {
				x.Windows[nameof(FormBenefitEdit)]=formBenefit => {
					Get<OpenPmsDental.UI.CheckBox>(formBenefit,"checkPat").Checked=true;
					Get<System.Windows.Forms.RadioButton>(formBenefit,"radioProcCode").Checked=true;
					Type(formBenefit,"textProcCode",CROWN);
					Get<OpenPmsDental.UI.ComboBox>(formBenefit,"listBenefitType").SelectedIndex=(int)InsBenefitType.CoInsurance;
					Type(formBenefit,"textPercent","35");
					Press(formBenefit,"butSave_Click");
				};
				Press(y,"butAddBenefit_Click");
			}))),
			MakeCoverage("How often a code group is paid is added to a plan",EnumPermType.InsPlanEdit,ArrangePlan,x => EditCoverage(x,form => EditBenefits(x,form,y => {
				x.Windows[nameof(FormBenefitFrequencyEdit)]=formFrequency => {
					Get<OpenPmsDental.UI.ListBox>(formFrequency,"listBoxCodeGroup").SelectedIndex=0;
					Get<OpenPmsDental.UI.ListBox>(formFrequency,"listBoxTimePeriod").SelectedIndex=0;
					Type(formFrequency,"textNumber","2");
					Press(formFrequency,"butSave_Click");
				};
				Press(y,"butAddFrequency_Click");
			}))),
			MakeCoverage("All benefits of a plan are deleted",EnumPermType.InsPlanEdit,ArrangePlan,x => EditCoverage(x,form => EditBenefits(x,form,y => Press(y,"butClear_Click")))),
			MakeCoverage("The benefits of a plan of two families are changed",EnumPermType.InsPlanEdit,ArrangeSharedPlan,x => EditCoverage(x,form => {
				Get<RadioButton>(form,"radioChangeAll").Checked=true;
				EditBenefits(x,form,y => Type(y,"textCrowns","30"));
			})),
			MakeCoverage("The benefits are changed for this subscriber only",EnumPermType.InsPlanEdit,ArrangeSharedPlan,x => EditCoverage(x,form => {
				Get<RadioButton>(form,"radioCreateNew").Checked=true;
				EditBenefits(x,form,y => Type(y,"textCrowns","30"));
			})),
			MakeCoverage("The benefits of an old plan are changed",EnumPermType.InsPlanEdit,x => { },x => {
				Benefit benefit=OpenPmsDentalBusiness.Crud.BenefitCrud.SelectOne(x.Keys["benefit"]);
				InsPlan? insPlan=InsPlans.GetPlan(benefit.PlanNum,null);
				if(insPlan==null) {
					x.Say("No plan",benefit.PlanNum);
					return;
				}
				x.Keys["plan"]=insPlan.PlanNum;
				//The old rows share plans: a value that the plan has not got yet.
				string annualMax=Benefits.GetForPlanOrPatPlan(insPlan.PlanNum,0).Any(y => y.MonetaryAmt==1750) ? "1800" : "1750";
				EditPlan(x,form => EditBenefits(x,form,y => Type(y,"textAnnualMax",annualMax)));
			}).On("benefit").Idle("the plan or the subscription of the row is gone, and no window opens"),
			#endregion Benefits
			#region The plan
			MakeCoverage("The group and employer of a plan are changed",EnumPermType.InsPlanEdit,ArrangePlan,x => EditCoverage(x,form => {
				Type(form,"textGroupName","Example Group");
				Type(form,"textGroupNum","G-100");
				Type(form,"textEmployer","Example Tools Inc");
			})),
			MakeCoverage("The notes of a plan and of a subscriber are changed",EnumPermType.InsPlanEdit,ArrangePlan,x => EditCoverage(x,form => {
				Type(form,"textPlanNote","Calls are answered from 8 to 5.\r\nAsk for the \"group\" desk's file \\ 100% of them.");
				Type(form,"textSubscNote","The card is on file.");
			})),
			MakeCoverage("The group of a plan of two families is changed for all",EnumPermType.InsPlanEdit,ArrangeSharedPlan,x => EditCoverage(x,form => {
				Get<RadioButton>(form,"radioChangeAll").Checked=true;
				Type(form,"textGroupNum","G-200");
			})),
			MakeCoverage("The group of a plan is changed for this subscriber only",EnumPermType.InsPlanEdit,ArrangeSharedPlan,x => EditCoverage(x,form => {
				Get<RadioButton>(form,"radioCreateNew").Checked=true;
				Type(form,"textGroupNum","G-200");
			})),
			MakeCoverage("The address of a plan's carrier is changed",EnumPermType.InsPlanEdit,ArrangePlan,x => EditCoverage(x,form => {
				Type(form,"textAddress","200 Second Street");
				Type(form,"textCity","Albany");
				Type(form,"textState","OR");
				Type(form,"textZip","97321");
			})),
			MakeCoverage("A plan gets a new carrier by name",EnumPermType.InsPlanEdit,ArrangePlan,x => EditCoverage(x,form => Type(form,"textCarrier","Another Example Plan"))),
			MakeCoverage("The carrier of a plan with a paid claim is changed",EnumPermType.InsPlanEdit,ArrangePaidClaim,x => EditCoverage(x,form => Type(form,"textCarrier","Third Example Plan"))),
			MakeCoverage("The carrier of a plan with a paid claim is left as it is",EnumPermType.InsPlanEdit,ArrangePaidClaim,x => {
				x.Answers["will have the carrier changed"]=DialogResult.Cancel;
				EditCoverage(x,form => Type(form,"textCarrier","Another Example Plan"));
			}).Idle("Cancel is pressed when the window asks"),
			MakeCoverage("A plan becomes a PPO plan with a fee schedule",EnumPermType.InsPlanEdit,ArrangePlanAndFees,x => EditCoverage(x,form => {
				SetPlanType(form,1);
				Get<OpenPmsDental.UI.ComboBox>(form,"comboFeeSched").SetSelectedKey<FeeSched>(x.Keys["feesched"],y => y.FeeSchedNum);
			})),
			MakeCoverage("A plan becomes a capitation plan",EnumPermType.InsPlanEdit,ArrangePlanAndFees,x => EditCoverage(x,form => SetPlanType(form,4))),
			MakeCoverage("A plan becomes a flat co-pay plan",EnumPermType.InsPlanEdit,ArrangePlanAndFees,x => EditCoverage(x,form => {
				SetPlanType(form,3);
				Get<OpenPmsDental.UI.ComboBox>(form,"comboCopay").SetSelectedKey<FeeSched>(x.Keys["copay"],y => y.FeeSchedNum);
			})),
			MakeCoverage("The out of network fee schedule of a plan is set",EnumPermType.InsPlanEdit,ArrangePlanAndFees,x => EditCoverage(x,form => 
				Get<OpenPmsDental.UI.ComboBox>(form,"comboOutOfNetwork").SetSelectedKey<FeeSched>(x.Keys["allowed"],y => y.FeeSchedNum))),
			MakeCoverage("What is paid a visit is entered",EnumPermType.InsPlanEdit,ArrangePlan,x => EditCoverage(x,form => {
				Type(form,"textPerVisitPatAmount","20");
				Type(form,"textPerVisitInsAmount","15");
			})),
			MakeCoverage("The options of a plan are changed",EnumPermType.InsPlanEdit,ArrangePlan,x => EditCoverage(x,form => {
				Get<OpenPmsDental.UI.CheckBox>(form,"checkCodeSubst").Checked=true;
				Get<OpenPmsDental.UI.CheckBox>(form,"checkClaimsUseUCR").Checked=true;
				Get<OpenPmsDental.UI.CheckBox>(form,"checkDontVerify").Checked=true;
				Get<OpenPmsDental.UI.ComboBox>(form,"comboCobRule").SelectedIndex=1;
			})),
			MakeCoverage("A plan is hidden from its window",EnumPermType.InsPlanEdit,ArrangePlan,x => EditPlan(x,form => Get<OpenPmsDental.UI.CheckBox>(form,"checkIsHidden").Checked=true)),
			MakeCoverage("A substitution code is added to a plan",EnumPermType.InsPlanEdit,ArrangePlan,x => EditCoverage(x,form => {
				x.Windows[nameof(FormProcCodes)]=formProcCodes => {
					Set(formProcCodes,"CodeNumSelected",CodeNum(CROWN));
					formProcCodes.DialogResult=DialogResult.OK;
				};
				EditSubstitutions(x,form,y => {
					Press(y,"ButAdd_Click");
					GridOD gridOD=Get<GridOD>(y,"gridMain");
					int row=gridOD.SelectedCell.Y;
					Press(y,"gridMain_CellEnter",y,Click(3,row));
					gridOD.ListGridRows[row].Cells[3].Text="D2751";
					Press(y,"gridMain_CellLeave",y,Click(3,row));
				});
			})),
			MakeCoverage("A substitution code of a plan is deleted",EnumPermType.InsPlanEdit,x => {
				ArrangePlan(x);
				SubstitutionLinkT.CreateSubstitutionLink(CodeNum(CROWN),"D2751",SubstitutionCondition.Always,x.Keys["plan"]);
			},x => EditCoverage(x,form => EditSubstitutions(x,form,y => {
				GridOD gridOD=Get<GridOD>(y,"gridMain");
				gridOD.SetSelected(new System.Drawing.Point(3,gridOD.ListGridRows.ToList().FindIndex(z => ((InsPlanSubstitution)z.Tag).SubLink!=null)));
				Press(y,"butDelete_Click");
			}))),
			MakeCoverage("The group of an old plan is changed",EnumPermType.InsPlanEdit,x => { },x => EditPlan(x,form => Type(form,"textGroupNum","G-300"),plan:"insplan")).On("insplan"),
			MakeCoverage("The group of a plan is changed while somebody else changes its note",EnumPermType.InsPlanEdit,ArrangePlan,x => SaveKeptWindow(x,form => Type(form,"textGroupNum","G-400")))
				.While(OpenKeptWindow,x => ChangePlan(x,y => y.PlanNote="Changed by somebody else.")).Idle("the window refuses a plan that somebody else changed"),
			MakeCoverage("The group of a plan is changed while somebody else changes it",EnumPermType.InsPlanEdit,ArrangePlan,x => SaveKeptWindow(x,form => Type(form,"textGroupNum","G-400")))
				.While(OpenKeptWindow,x => ChangePlan(x,y => y.GroupNum="G-900")).Idle("the window refuses a plan that somebody else changed"),
			MakeCoverage("A plan is saved that somebody else deleted",EnumPermType.InsPlanEdit,ArrangePlan,x => SaveKeptWindow(x,form => Type(form,"textGroupNum","G-400")))
				.While(OpenKeptWindow,x => InsPlans.DeleteAndUpdateAppts(InsPlans.GetPlan(x.Keys["plan"],null),x.Keys["patient"])).Idle("the window refuses a plan that is gone"),
			#endregion The plan
			#region The coverage
			MakeCoverage("The subscriber's ID and dates are changed",EnumPermType.FamilyModule,ArrangePlan,x => EditCoverage(x,form => {
				Type(form,"textSubscriberID","EX-987");
				Type(form,"textDateEffect",DateTime.Today.AddMonths(-3).ToShortDateString());
				Type(form,"textDateTerm",DateTime.Today.AddMonths(9).ToShortDateString());
			})),
			MakeCoverage("The coverage of a plan has ended",EnumPermType.FamilyModule,ArrangePlan,x => EditCoverage(x,form => {
				Type(form,"textDateEffect",DateTime.Today.AddYears(-1).ToShortDateString());
				Type(form,"textDateTerm",DateTime.Today.AddDays(-1).ToShortDateString());
			})),
			new TrialAction("The payment goes to the patient",x => {
				ArrangePlan(x);
				x.Kept["inssub"]=OpenPmsDentalBusiness.Crud.InsSubCrud.SelectOne(x.Keys["inssub"]);
			},x => EditCoverage(x,form => {
				OpenPmsDental.UI.CheckBox checkAssign=Get<OpenPmsDental.UI.CheckBox>(form,"checkAssign");
				checkAssign.Checked=!checkAssign.Checked;
			})) { Permission=EnumPermType.InsPlanChangeAssign,ChangeBack=x => OpenPmsDentalBusiness.Crud.InsSubCrud.Update((InsSub)x.Kept["inssub"]) },
			MakeCoverage("The release of information is taken off",EnumPermType.FamilyModule,ArrangePlan,x => EditCoverage(x,form => {
				OpenPmsDental.UI.CheckBox checkRelease=Get<OpenPmsDental.UI.CheckBox>(form,"checkRelease");
				checkRelease.Checked=!checkRelease.Checked;
			})),
			MakeCoverage("The patient ID and relationship of coverage are changed",EnumPermType.FamilyModule,ArrangePlan,x => EditCoverage(x,form => {
				Type(form,"textPatID","P-55");
				Get<OpenPmsDental.UI.ComboBox>(form,"comboRelationship").SelectedIndex=(int)Relat.Spouse;
			})),
			MakeCoverage("Coverage is marked as pending",EnumPermType.FamilyModule,ArrangePlan,x => EditCoverage(x,form => Get<OpenPmsDental.UI.CheckBox>(form,"checkIsPending").Checked=true)),
			MakeCoverage("The second insurance becomes the first",EnumPermType.FamilyModule,ArrangeTwoCoverages,x => EditCoverage(x,form => Type(form,"textOrdinal","1"),patPlan:"second_patplan")),
			MakeCoverage("The coverage and benefits of a plan are verified today",EnumPermType.InsuranceVerification,ArrangePlan,x => EditCoverage(x,form => {
				Press(form,"butVerifyPatPlan_Click");
				Press(form,"butVerifyBenefits_Click");
			})),
			MakeCoverage("Insurance that was verified long ago is verified today",EnumPermType.InsuranceVerification,x => { },x => {
				InsVerify insVerify=OpenPmsDentalBusiness.Crud.InsVerifyCrud.SelectOne(x.Keys["insverify"]);
				if(insVerify.VerifyType==VerifyTypes.InsuranceBenefit) {
					x.Keys["plan"]=insVerify.FKey;
					if(InsPlans.GetPlan(insVerify.FKey,null)==null) {
						x.Say("No plan",insVerify.FKey);
						return;
					}
					EditPlan(x,form => Press(form,"butVerifyBenefits_Click"));
					return;
				}
				x.Keys["patplan"]=insVerify.FKey;
				if(PatPlans.GetByPatPlanNum(insVerify.FKey)==null) {
					x.Say("No coverage",insVerify.FKey);
					return;
				}
				EditCoverage(x,form => Press(form,"butVerifyPatPlan_Click"));
			}).On("insverify").Idle("the plan or the coverage that was verified is gone, and no window opens"),
			MakeCoverage("The group of a plan with old payments of the blue book is changed",EnumPermType.InsPlanEdit,x => { },x => {
				x.Keys["plan"]=OpenPmsDentalBusiness.Crud.InsBlueBookCrud.SelectOne(x.Keys["insbluebook"]).PlanNum;
				EditPlan(x,form => Type(form,"textGroupNum","G-900"));
			}).On("insbluebook"),
			MakeCoverage("The orthodontic fee of a patient is entered",EnumPermType.InsPlanEdit,x => {
				ArrangePlan(x);
				DataCore.NonQ("UPDATE insplan SET OrthoType="+POut.Int((int)OrthoClaimType.InitialPlusPeriodic)+" WHERE PlanNum="+POut.Long(x.Keys["plan"]));
			},x => {
				x.Windows[nameof(FormOrthoPat)]=form => {
					Get<OpenPmsDental.UI.CheckBox>(form,"checkUseDefaultFee").Checked=false;
					Type(form,"textFee","150");
					Press(form,"butSave_Click");
				};
				EditCoverage(x,form => Press(form,"butPatOrtho_Click"));
			}),
			MakeCoverage("The orthodontic fee of a patient is changed in the Account",EnumPermType.AccountModule,x => {
				ArrangePlan(x);
				DataCore.NonQ("UPDATE insplan SET OrthoType="+POut.Int((int)OrthoClaimType.InitialPlusPeriodic)+" WHERE PlanNum="+POut.Long(x.Keys["plan"]));
			},x => {
				x.Windows[nameof(FormOrthoPat)]=form => {
					Get<OpenPmsDental.UI.CheckBox>(form,"checkUseDefaultFee").Checked=false;
					Type(form,"textFee","175");
					Press(form,"butSave_Click");
				};
				WithOrtho(() => {
					using Form formHost=new Form { ShowInTaskbar=false };
					using ControlAccount controlAccount=new ControlAccount();
					formHost.Controls.Add(controlAccount);//its Load asks for its parent
					controlAccount.InitializeOnStartup();
					controlAccount.ModuleSelected(x.Keys["patient"]);
					WindowParts.WaitForReads();
					Press(controlAccount,"gridAutoOrtho_CellDoubleClick",controlAccount,Click(0,0));
				});
			}),
			MakeCoverage("The patient ID of old coverage is changed",EnumPermType.FamilyModule,x => { },x => EditCoverage(x,form => Type(form,"textPatID","P-77"))).On("patplan").Idle("the plan or the subscription of the row is gone, and no window opens"),
			MakeCoverage("Old coverage is dropped",EnumPermType.FamilyModule,x => { },x => EditCoverage(x,form => { },"butDrop_Click")).On("patplan").Idle("the plan or the subscription of the row is gone, and no window opens"),
			MakeCoverage("An old subscription is repaired where its patient is opened",EnumPermType.None,x => { },x => x.Say("In order",InsSubs.ValidatePlanNum(x.Keys["inssub"]))).On("inssub").Idle("the subscription has its plan, and needs no repair"),
			#endregion The coverage
			#region Added
			MakeCoverage("Insurance is added to a patient",EnumPermType.FamilyModule,ArrangePatient,x => {
				OnPlan(x,form => {
					Type(form,"textCarrier","First Example Plan");//each action has a new one of its own
					Type(form,"textSubscriberID","EX-123");
					Type(form,"textGroupNum","G-500");
				});
				InFamily(x,y => Press(y,"ToolButIns_Click"));
			}),
			MakeCoverage("Insurance is added with a plan of the list",EnumPermType.FamilyModule,ArrangePlanOfAnother,x => {
				x.Windows["FrmInsPlanSelect"]=form => PickPlan(form,x.Keys["other_plan"]);
				OnPlan(x,form => {
					Press(form,"butPick_Click");
					Type(form,"textSubscriberID","EX-123");
				});
				InFamily(x,y => Press(y,"ToolButIns_Click"));
			}),
			MakeCoverage("New insurance is given up",EnumPermType.FamilyModule,ArrangePatient,x => {
				OnPlan(x,form => Type(form,"textCarrier",CARRIER),"");
				InFamily(x,y => Press(y,"ToolButIns_Click"));
			}),
			MakeCoverage("A family member gets the insurance of the guarantor",EnumPermType.FamilyModule,ArrangeFamily,AddCoverageOfGuarantor),
			MakeCoverage("A family member gets the insurance of the guarantor and it is given up",EnumPermType.FamilyModule,ArrangeFamily,x => {
				ChooseGuarantorsPlan(x);
				OnPlan(x,form => { },"");
				InFamily(x,y => Press(y,"ToolButIns_Click"),"member");
			}),
			MakeCoverage("A second insurance is added",EnumPermType.FamilyModule,ArrangePlan,x => {
				x.Windows["FrmInsSelectSubscr"]=form => Press(form,"butNew_Click");
				OnPlan(x,form => {
					Type(form,"textCarrier","Additional Example Plan");
					Type(form,"textSubscriberID","EX-456");
				});
				InFamily(x,y => Press(y,"ToolButIns_Click"));
			}),
			MakeCoverage("The plan of a patient is changed for one of the list",EnumPermType.InsPlanPickListExisting,ArrangeTwoPlans,x => {
				x.Windows["FrmInsPlanSelect"]=form => PickPlan(form,x.Keys["second_plan"]);
				EditCoverage(x,form => Press(form,"butPick_Click"));
			}),
			MakeCoverage("The plan of a patient is changed for a blank one",EnumPermType.InsPlanPickListExisting,ArrangeSharedPlan,x => {
				x.Windows["FrmInsPlanSelect"]=form => Press(form,"butBlank_Click");
				EditCoverage(x,form => {
					Press(form,"butPick_Click");
					Type(form,"textCarrier","Blank Example Plan");
				});
			}),
			MakeCoverage("The super family guarantor's insurance is added to a family",EnumPermType.FamilyModule,ArrangeSuperFamily,x => {
				OnPlan(x,form => Type(form,"textSubscriberID","EX-SF"));
				InFamily(x,y => Press(y,"AddSuperGuarPriInsToFam",x.Keys["member"]),"member");
			}),
			MakeCoverage("The super family guarantor's insurance is added and given up",EnumPermType.FamilyModule,ArrangeSuperFamily,x => {
				OnPlan(x,form => { },"");
				InFamily(x,y => Press(y,"AddSuperGuarPriInsToFam",x.Keys["member"]),"member");
			}),
			MakeCoverage("The clone of a patient gets the insurance",EnumPermType.PatientEdit,x => {
				ArrangePlan(x);
				Patient patient=Patients.GetPat(x.Keys["patient"]);
				x.Keys["clone"]=Patients.CreateCloneAndSynch(patient,primaryProvNum:patient.PriProv).PatNum;
				PatPlans.Refresh(x.Keys["clone"]).ForEach(y => TakeCoverage(y.PatPlanNum));
			},x => Patients.SynchClonesWithPatient(Patients.GetPat(x.Keys["patient"]))),
			MakeCoverage("The clone of a patient loses the insurance the patient lost",EnumPermType.PatientEdit,x => {
				ArrangePlan(x);
				Patient patient=Patients.GetPat(x.Keys["patient"]);
				x.Keys["clone"]=Patients.CreateCloneAndSynch(patient,primaryProvNum:patient.PriProv).PatNum;
				TakeCoverage(x.Keys["patplan"]);
			},x => Patients.SynchClonesWithPatient(Patients.GetPat(x.Keys["patient"]))),
			#endregion Added
			#region Taken away
			MakeCoverage("Insurance is dropped",EnumPermType.FamilyModule,ArrangePlan,x => EditCoverage(x,form => { },"butDrop_Click")),
			MakeCoverage("The first of two insurances is dropped",EnumPermType.FamilyModule,ArrangeTwoCoverages,x => EditCoverage(x,form => { },"butDrop_Click")),
			MakeCoverage("Insurance with a claim of today is dropped",EnumPermType.FamilyModule,ArrangeClaimToday,x => EditCoverage(x,form => { },"butDrop_Click"))
				.Idle("the window refuses while there is a claim of today"),
			MakeCoverage("The subscription of one of two subscribers is deleted",EnumPermType.InsPlanEdit,ArrangeSharedPlan,x => EditCoverage(x,form => { },"butDelete_Click")),
			MakeCoverage("A plan with one subscriber is deleted",EnumPermType.InsPlanEdit,ArrangePlan,x => EditCoverage(x,form => { },"butDelete_Click")),
			MakeCoverage("A plan with a paid claim is deleted",EnumPermType.InsPlanEdit,ArrangePaidClaim,x => EditCoverage(x,form => { },"butDelete_Click"))
				.Idle("the window refuses a plan with claims"),
			Make("A plan with substitution codes and a billing override is deleted",EnumPermType.InsPlanEdit,x => {
				ArrangePlan(x);
				AddPlanExtras(x.Keys["plan"]);
			},x => EditCoverage(x,form => { },"butDelete_Click")),
			MakeCoverage("A plan is deleted from the list of plans",EnumPermType.InsPlanEdit,x => {
				ArrangePlan(x);
				TakeSubscription(x.Keys["inssub"]);
			},x => EditPlan(x,form => { },"butDelete_Click")),
			//A copy of it: one plan stands for several kinds of old rows, and can be deleted once.
			MakeCoverage("An old plan is deleted from the list of plans",EnumPermType.InsPlanEdit,CopyPlan,x => EditPlan(x,form => { },"butDelete_Click","copy")).On("insplan"),
			#endregion Taken away
			#region The list of plans
			MakeCoverage("Two plans are merged",EnumPermType.InsPlanMerge,ArrangeTwoPlans,x => MergePlans(x,"second_plan")),
			Make("Two plans with substitution codes and billing overrides are merged",EnumPermType.InsPlanMerge,x => {
				ArrangeTwoPlans(x);
				AddPlanExtras(x.Keys["plan"]);
				AddPlanExtras(x.Keys["second_plan"]);
			},x => MergePlans(x,"second_plan")),
			MakeCoverage("Two plans with a paid claim are merged",EnumPermType.InsPlanMerge,x => {
				ArrangePaidClaim(x);
				ArrangeSecondPlan(x);
			},x => MergePlans(x,"second_plan")),
			MakeCoverage("Two plans that differ are not merged after the warning",EnumPermType.InsPlanMerge,ArrangeTwoPlans,x => MergePlans(x,"second_plan",isCombined:false))
				.Idle("the warning is not accepted"),
			MakeCoverage("The subscribers of a plan are moved to another",EnumPermType.InsPlanChangeSubsc,ArrangeTwoPlans,MoveSubscribers),
			MakeCoverage("The subscribers of a plan with a paid claim are moved to another",EnumPermType.InsPlanChangeSubsc,x => {
				ArrangePaidClaim(x);
				ArrangeSecondPlan(x);
			},MoveSubscribers),
			MakeCoverage("The subscribers of a plan that has none any more are moved",EnumPermType.InsPlanChangeSubsc,x => {
				ArrangeTwoPlans(x);
				InsSubs.MoveSubscribers(x.Keys["plan"],x.Keys["second_plan"]);
			},MoveSubscribers).Idle("a plan without subscribers cannot be picked"),
			#endregion The list of plans
		};

		public static readonly TrialRace[] Races=new[] {
			new TrialRace("Two save one plan, each another field",ArrangePlan,x => EditUntilSaved(x,form => Type(form,"textGroupNum","G-1")),
				x => EditUntilSaved(x,form => Type(form,"textPlanNote","The card is on file.")),SayPlan) { Permission=EnumPermType.InsPlanEdit },
			new TrialRace("Two change the benefits of one plan",ArrangePlan,x => EditUntilSaved(x,form => EditBenefits(x,form,y => Type(y,"textCrowns","60"))),
				x => EditUntilSaved(x,form => EditBenefits(x,form,y => Type(y,"textAnnualMax","2000"))),SayPlan) { Permission=EnumPermType.InsPlanEdit },
			new TrialRace("Two merge the same plans, each into the other",ArrangeTwoPlans,x => MergePlans(x,"second_plan"),x => MergePlans(x,"plan"),x => {
				x.Say("Plans left",new[] { "plan","second_plan" }.Count(y => InsPlans.GetPlan(x.Keys[y],null)!=null));
				SaySubscriptions(x);
			}) { Permission=EnumPermType.InsPlanMerge },
			new TrialRace("A plan is merged while a family member gets it",x => {
				ArrangeFamily(x);
				ArrangeSecondPlan(x);
			},x => MergePlans(x,"second_plan"),AddCoverageOfGuarantor,x => {
				x.Say("Plans left",new[] { "plan","second_plan" }.Count(y => InsPlans.GetPlan(x.Keys[y],null)!=null));
				x.Say("Coverage of the family member",PatPlans.Refresh(x.Keys["member"]).Count);
				SaySubscriptions(x);
			}) { Permission=EnumPermType.InsPlanMerge },
			new TrialRace("A plan is deleted while a family member gets it",x => {
				ArrangeFamily(x);
				KeepOneBenefit(x.Keys["plan"]);
			},x => EditCoverage(x,form => { },"butDelete_Click"),AddCoverageOfGuarantor,SayFamily) { Permission=EnumPermType.InsPlanEdit },
			new TrialRace("Two add the same new carrier",x => {
				ArrangePatient(x);
				DataCore.NonQ("UPDATE carrier SET CarrierName=CONCAT('Example Carrier ',CarrierNum) WHERE CarrierName='Brand New Example Plan'");//of the order before
				x.Keys["second_patient"]=Rows.NewPatient("Another","Chris").PatNum;
			},x => AddInsurance(x,"patient"),x => AddInsurance(x,"second_patient"),x => {
				x.Say("Carriers of the name",Carriers.GetCarriers(GetPlans(x,"patient").Concat(GetPlans(x,"second_patient")).Select(y => y.CarrierNum).Distinct().ToList()).Count);
			}) { Permission=EnumPermType.InsPlanEdit },
			new TrialRace("One insurance of two is dropped while the other is changed",ArrangeTwoCoverages,x => EditCoverage(x,form => { },"butDrop_Click"),
				x => EditUntilSaved(x,form => Type(form,"textPatID","P-88"),"second_patplan"),x => {
				foreach(PatPlan patPlan in PatPlans.Refresh(x.Keys["patient"])) {
					x.Say("Ordinal and patient ID",patPlan.Ordinal+", "+patPlan.PatID);
				}
				SayEstimates(x,x.Keys["patient"]);
			}) { Permission=EnumPermType.InsPlanEdit },
		};

		#region Rows
		private static void ArrangePlanAndFees(TrialContext trialContext) {
			ArrangePlan(trialContext);
			trialContext.Keys["feesched"]=NewFeeSched(FeeScheduleType.Normal,"Example PPO",900,70);
			trialContext.Keys["copay"]=NewFeeSched(FeeScheduleType.CoPay,"Example Copay",100,10);
			trialContext.Keys["allowed"]=NewFeeSched(FeeScheduleType.OutNetwork,"Example Allowed",800,60);
		}

		private static void ArrangePlanOfAnother(TrialContext trialContext) {
			ArrangePatient(trialContext);
			trialContext.Keys["other_patient"]=Rows.NewPatient("Another","Chris").PatNum;
			Cover(trialContext,trialContext.Keys["other_patient"],CARRIER,"other_");
		}

		///<summary>A plan of another family beside the one there is.</summary>
		private static void ArrangeSecondPlan(TrialContext trialContext) {
			trialContext.Keys["second_patient"]=Rows.NewPatient("Another","Chris").PatNum;
			ProcedureT.CreateProcedure(Patients.GetPat(trialContext.Keys["second_patient"]),CROWN,ProcStat.TP,"14",1200,clinicNum:Rows.CLINIC);
			Cover(trialContext,trialContext.Keys["second_patient"],CARRIER+" East","second_",40);
		}

		private static void ArrangeTwoCoverages(TrialContext trialContext) {
			ArrangePlan(trialContext);
			Cover(trialContext,trialContext.Keys["patient"],"Second Example Plan","second_",80,2);
		}

		///<summary>The guarantor with a plan, and a child without one.</summary>
		private static void ArrangeFamily(TrialContext trialContext) {
			ArrangePlan(trialContext);
			ArrangeMember(trialContext,trialContext.Keys["patient"],0);
		}

		///<summary>Of a plan that is made and deleted in one race: of several benefits nothing but the order of the edit log says which one is which on the other side.</summary>
		private static void KeepOneBenefit(long planNum) {
			string others=" IN (SELECT BenefitNum FROM (SELECT BenefitNum FROM benefit WHERE PlanNum="+POut.Long(planNum)+" ORDER BY BenefitNum LIMIT 1,100) others)";
			DataCore.NonQ("DELETE FROM inseditlog WHERE LogType="+POut.Enum(InsEditLogType.Benefit)+" AND FKey"+others);
			DataCore.NonQ("DELETE FROM benefit WHERE BenefitNum"+others);
		}

		///<summary>A family of its own in the super family of the guarantor, who has a plan.</summary>
		private static void ArrangeSuperFamily(TrialContext trialContext) {
			ArrangePlan(trialContext);
			long patNumHead=trialContext.Keys["patient"];
			SetSuperFamily(patNumHead,patNumHead);
			ArrangeMember(trialContext,0,patNumHead);
		}

		private static void ArrangeMember(TrialContext trialContext,long guarantor,long superFamily) {
			Patient patient=Rows.NewPatient("Example","Jamie",guarantor);
			trialContext.Keys["member"]=patient.PatNum;
			SetSuperFamily(patient.PatNum,superFamily);
			trialContext.Keys["member_procedure"]=ProcedureT.CreateProcedure(patient,FILLING,ProcStat.TP,"19",220,clinicNum:Rows.CLINIC).ProcNum;
		}

		private static void SetSuperFamily(long patNum,long superFamily) {
			Patient patient=Patients.GetPat(patNum);
			Patient patientOld=patient.Copy();
			patient.SuperFamily=superFamily;
			Patients.Update(patient,patientOld);
		}

		///<summary>A claim of last month that the insurance paid.</summary>
		private static void ArrangePaidClaim(TrialContext trialContext) {
			ArrangeClaim(trialContext,DateTime.Today.AddMonths(-1),isPaid:true);
		}

		private static void ArrangeClaimToday(TrialContext trialContext) {
			ArrangeClaim(trialContext,DateTime.Today,isPaid:false);
		}

		private static void ArrangeClaim(TrialContext trialContext,DateTime date,bool isPaid) {
			ArrangePlan(trialContext);
			Patient patient=Patients.GetPat(trialContext.Keys["patient"]);
			Procedure procedure=ProcedureT.CreateProcedure(patient,CROWN,ProcStat.C,"30",1200,date,provNum:patient.PriProv,clinicNum:Rows.CLINIC);
			InsuranceInfo insuranceInfo=GetInsurance(patient.PatNum);
			ProcedureT.ComputeEstimates(patient,insuranceInfo);
			Claim claim=ClaimT.CreateClaim(new List<Procedure> { procedure },insuranceInfo,"P");
			trialContext.Keys["claim"]=claim.ClaimNum;
			if(isPaid) {
				List<ClaimProc> listClaimProcs=ClaimProcs.RefreshForClaim(claim.ClaimNum);
				listClaimProcs.ForEach(x => x.InsPayAmt=600);
				ClaimT.ReceiveClaim(claim,listClaimProcs);
			}
		}

		///<summary>What only the plan's own windows show: a code of its own and an adjustment type that is not billed.</summary>
		private static void AddPlanExtras(long planNum) {
			SubstitutionLinkT.CreateSubstitutionLink(CodeNum(CROWN),"D2751",SubstitutionCondition.Always,planNum);
			InsPlanPreference insPlanPreference=new InsPlanPreference { PlanNum=planNum,FKey=CodeNum(CLEANING),FKeyType=InsPlanPrefFKeyType.ProcCodeNoBillIns,ValueString="1" };
			InsPlanPreferences.Insert(insPlanPreference);
		}
		#endregion Rows

		#region What staff do
		private static void SetPlanType(Form formInsPlan,int index) {
			Get<OpenPmsDental.UI.ComboBox>(formInsPlan,"comboPlanType").SelectedIndex=index;
			Press(formInsPlan,"comboPlanType_SelectionChangeCommitted");
		}

		private static void EditSubstitutions(TrialContext trialContext,Form formInsPlan,Action<Form> action) {
			trialContext.Windows[nameof(FormInsPlanSubstitution)]=form => {
				action(form);
				Press(form,"butSave_Click");
			};
			Press(formInsPlan,"butSubstCodes_Click");
		}

		///<summary>Edit Insurance Plan stands open while somebody else works.</summary>
		private static void OpenKeptWindow(TrialContext trialContext) {
			FormInsPlan formInsPlan=NewPlanWindow(trialContext)!;
			formInsPlan.Show();
			trialContext.Kept["window"]=formInsPlan;
		}

		private static void SaveKeptWindow(TrialContext trialContext,Action<Form> action) {
			using FormInsPlan formInsPlan=(FormInsPlan)trialContext.Kept["window"];
			action(formInsPlan);
			Press(formInsPlan,"butSave_Click");
			trialContext.Say("Closed with",formInsPlan.DialogResult);
			formInsPlan.Close();
		}

		///<summary>The program knows a change by the time stamp, to the second: made in the second of the save before, it is no change to the window.</summary>
		private static void ChangePlan(TrialContext trialContext,Action<InsPlan> action) {
			InsPlan insPlan=InsPlans.GetPlan(trialContext.Keys["plan"],null);
			while(MiscData.GetNowDateTime()<insPlan.SecDateTEdit.AddSeconds(1)) {
				System.Threading.Thread.Sleep(100);
			}
			InsPlan insPlanOld=insPlan.Copy();
			action(insPlan);
			InsPlans.Update(insPlan,insPlanOld);
		}

		///<summary>As staff who are told that somebody else was first: they open the plan again.</summary>
		private static void EditUntilSaved(TrialContext trialContext,Action<Form> action,string patPlan="patplan") {
			for(int i=0;i<3 && EditCoverage(trialContext,action,patPlan:patPlan)==DialogResult.Cancel;i++) {
			}
		}

		private static void AddInsurance(TrialContext trialContext,string patient) {
			OnPlan(trialContext,form => {
				Type(form,"textCarrier","Brand New Example Plan");
				Type(form,"textSubscriberID","EX-123");
			});
			InFamily(trialContext,x => Press(x,"ToolButIns_Click"),patient);
		}

		private static void ChooseGuarantorsPlan(TrialContext trialContext) {
			trialContext.Answers["Is this patient the subscriber?"]=DialogResult.No;
			trialContext.Windows[nameof(FormSubscriberSelect)]=form => {
				Get<OpenPmsDental.UI.ListBox>(form,"listPats").SelectedIndex=0;
				Press(form,"butOK_Click");
			};
			trialContext.Windows["FrmInsSelectSubscr"]=form => {
				Get<WpfControls.UI.ListBox>(form,"listPlans").SelectedIndex=0;
				Press(form,"butOK_Click");
			};
		}

		private static void AddCoverageOfGuarantor(TrialContext trialContext) {
			ChooseGuarantorsPlan(trialContext);
			OnPlan(trialContext,form => Get<OpenPmsDental.UI.ComboBox>(form,"comboRelationship").SelectedIndex=(int)Relat.Child);
			InFamily(trialContext,x => Press(x,"ToolButIns_Click"),"member");
		}

		///<summary>Lists, Insurance Plans: both are picked and combined into one.</summary>
		private static void MergePlans(TrialContext trialContext,string planInto,bool isCombined=true) {
			long[] arrayPlanNums=new[] { trialContext.Keys["plan"],trialContext.Keys["second_plan"] };
			trialContext.Windows[nameof(FormInsPlansMerge)]=form => {
				InsPlan[] arrayInsPlans=Get<InsPlan[]>(form,"InsPlanArrayAll");
				Get<GridOD>(form,"gridMain").SetSelected(Array.FindIndex(arrayInsPlans,x => x.PlanNum==trialContext.Keys[planInto]),true);
				Press(form,"butOK_Click");
			};
			trialContext.Windows[nameof(FormInsPlansMergeWarning)]=form => Press(form,isCombined ? "butCombine_Click" : "butCancel_Click");
			trialContext.Windows["FrmFriendlyException"]=form => trialContext.Say("Stopped with",Get<string>(form,"_friendlyMessage"));
			Show(trialContext,new FormInsPlans(),form => {
				Type(form,"textCarrier",CARRIER);
				Press(form,"FillGrid",true);
				SelectRows(form,"gridMain",x => arrayPlanNums.Contains(PIn.Long(((DataRow)x)["PlanNum"].ToString())));
				Press(form,"butMerge_Click");
			});
		}

		private static void MoveSubscribers(TrialContext trialContext) {
			Show(trialContext,new FormSubscriberMove(),form => {
				trialContext.Windows["FrmInsPlanSelect"]=y => PickPlan(y,trialContext.Keys["plan"]);
				Press(form,"butChangePatientFrom_Click");
				trialContext.Windows["FrmInsPlanSelect"]=y => PickPlan(y,trialContext.Keys["second_plan"]);
				Press(form,"butChangePatientInto_Click");
				Press(form,"butSave_Click");
			});
		}
		#endregion What staff do

		#region After a race
		private static IEnumerable<InsPlan> GetPlans(TrialContext trialContext,string patient) {
			return PatPlans.Refresh(trialContext.Keys[patient]).Select(x => InsPlans.GetPlan(InsSubs.GetOne(x.InsSubNum).PlanNum,null));
		}

		private static void SayPlan(TrialContext trialContext) {
			InsPlan insPlan=InsPlans.GetPlan(trialContext.Keys["plan"],null);
			trialContext.Say("Group and note",insPlan.GroupNum+", "+insPlan.PlanNote);
			foreach(string benefit in Benefits.GetForPlanOrPatPlan(insPlan.PlanNum,0).Select(x => x.BenefitType+" "+x.CovCatNum+" "+x.Percent+" "+x.MonetaryAmt).OrderBy(x => x,StringComparer.Ordinal)) {
				trialContext.Say("Benefit",benefit);
			}
			SayEstimates(trialContext,trialContext.Keys["patient"]);
		}

		private static void SaySubscriptions(TrialContext trialContext) {
			List<InsSub> listInsSubs=new[] { "patient","second_patient" }.SelectMany(x => InsSubs.GetListForSubscriber(trialContext.Keys[x])).ToList();
			trialContext.Say("Subscriptions",listInsSubs.Count);
			trialContext.Say("Without a plan",listInsSubs.Count(x => InsPlans.GetPlan(x.PlanNum,null)==null));
		}

		private static void SayFamily(TrialContext trialContext) {
			List<PatPlan> listPatPlans=PatPlans.Refresh(trialContext.Keys["patient"]).Concat(PatPlans.Refresh(trialContext.Keys["member"])).ToList();
			trialContext.Say("Coverage without a subscription",listPatPlans.Count(x => InsSubs.GetOne(x.InsSubNum)==null));
			trialContext.Say("Subscriptions without a plan",InsSubs.GetListForSubscriber(trialContext.Keys["patient"]).Count(x => InsPlans.GetPlan(x.PlanNum,null)==null));
		}

		private static void SayEstimates(TrialContext trialContext,long patNum) {
			trialContext.Say("Estimates",string.Join(", ",ClaimProcs.Refresh(patNum).Select(x => x.InsEstTotal.ToString("F2")).OrderBy(x => x,StringComparer.Ordinal)));
		}
		#endregion After a race
	}
}
