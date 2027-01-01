// The insurance setup and fees area: carriers, discount plans, verification, the lists behind insurance (categories, filing codes, payers, claim forms, clearinghouses,
// blue book rules), and what comes in from outside: pending insurance, an 834 file, Trojan and the Canadian carrier list.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using CodeBase;
using Newtonsoft.Json;
using OpenPmsDental;
using OpenPmsDental.Bridges;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Eclaims;
using UnitTestsCore;
using static ApiTrialTests.Actions.InsuranceSetupRows;
using static ApiTrialTests.WindowParts;

namespace ApiTrialTests.Actions {
	public static class InsuranceSetupListsActions {
		private const string TROJAN_ID="EX1234";

		public static readonly TrialAction[] Actions=new[] {
			#region Carriers
			Make("A carrier is added",EnumPermType.CarrierCreate,x => { },x => EditCarrier(x,0,form => {
				TypeCarrier(form,"Example Mutual");
				Press(form,"butSave_Click");
			})),
			Make("A carrier is changed",EnumPermType.CarrierEdit,ArrangePlan,x => EditCarrier(x,x.Keys["carrier"],form => {
				TypeCarrier(form,"Example Mutual \"West\"");
				Press(form,"butSave_Click");
			})),
			Make("A carrier is hidden",EnumPermType.CarrierEdit,ArrangeUnusedCarrier,x => EditCarrier(x,x.Keys["carrier"],form => {
				Get<OpenPmsDental.UI.CheckBox>(form,"checkIsHidden").Checked=true;
				Press(form,"butSave_Click");
			})),
			Make("A carrier is deleted",EnumPermType.CarrierEdit,ArrangeUnusedCarrier,x => EditCarrier(x,x.Keys["carrier"],form => Press(form,"butDelete_Click"))),
			Make("A carrier in use is not deleted",EnumPermType.CarrierEdit,ArrangePlan,x => EditCarrier(x,x.Keys["carrier"],form => Press(form,"butDelete_Click"))).Idle("the window refuses a carrier in use"),
			Make("An old carrier is changed",EnumPermType.CarrierEdit,x => { },x => EditCarrier(x,x.Keys["carrier"],form => {
				Type(form,"textPhone","(503)555-0155");
				Press(form,"butSave_Click");
			})).On("carrier"),
			Make("Two carriers are combined",EnumPermType.InsCarrierCombine,ArrangeTwoPlans,x => CombineCarriers(x,"second_carrier")),
			#endregion Carriers
			#region Discount plans
			MakeSetup("A discount plan is added",EnumPermType.InsPlanEdit,ArrangeDiscountPlan,x => {
				x.Windows[nameof(FormDiscountPlanEdit)]=form => {
					Type(form,"textDescript","Example New Discounts");
					Set(form,"_feeSchedCur",FeeScheds.GetFirst(y => y.FeeSchedNum==x.Keys["feesched"]));
					Get<OpenPmsDental.UI.ComboBox>(form,"comboBoxAdjType").SelectedIndex=0;
					Type(form,"textAnnualMax","1000");
					Press(form,"butSave_Click");
				};
				Show(x,new FormDiscountPlans(),form => Press(form,"butAdd_Click"));
			}),
			MakeSetup("A discount plan is changed",EnumPermType.InsPlanEdit,ArrangeSubscriber,x => EditDiscountPlan(x,form => {
				Type(form,"textDescript","Example Discounts Renamed");
				Type(form,"textPlanNote","Cleanings twice a year.");
				Type(form,"textDiscountExamFreq","2");
				Press(form,"butSave_Click");
			})),
			MakeSetup("A discount plan is hidden",EnumPermType.InsPlanEdit,ArrangeDiscountPlan,x => EditDiscountPlan(x,form => {
				Get<OpenPmsDental.UI.CheckBox>(form,"checkHidden").Checked=true;
				Press(form,"butSave_Click");
			})),
			MakeSetup("Two discount plans are merged",EnumPermType.InsPlanEdit,x => {
				ArrangeSubscriber(x);
				x.Keys["second_discountplan"]=NewDiscountPlan(x,"Example Discounts Two");
			},x => Show(x,new FormDiscountPlanMerge(),form => {
				Set(form,"_discountPlanFrom",DiscountPlans.GetPlan(x.Keys["discountplan"]));
				Set(form,"_discountPlanInto",DiscountPlans.GetPlan(x.Keys["second_discountplan"]));
				Press(form,"CheckUIState");
				Press(form,"butMerge_Click");
			})),
			MakeSetup("A patient joins a discount plan",EnumPermType.FamilyModule,ArrangeDiscountPlan,x => {
				x.Windows[nameof(FormDiscountPlans)]=form => {
					int row=Get<GridOD>(form,"gridMain").ListGridRows.ToList().FindIndex(y => ((DiscountPlan)y.Tag).DiscountPlanNum==x.Keys["discountplan"]);
					Get<GridOD>(form,"gridMain").SetSelected(row,true);
					Press(form,"gridMain_CellDoubleClick",form,Click(0,row));
				};
				x.Windows[nameof(FormDiscountPlanSubEdit)]=form => {
					Type(form,"textDateEffective",DateTime.Today.AddDays(-5).ToShortDateString());
					Type(form,"textSubNote","Paid for a year.");
					Press(form,"butSave_Click");
				};
				InFamily(x,y => Press(y,"ToolButDiscount_Click"));
			}),
			MakeSetupCoverage("The dates of a discount plan's member are changed",EnumPermType.FamilyModule,ArrangeSubscriber,x => {
				x.Windows[nameof(FormDiscountPlanSubEdit)]=form => {
					Type(form,"textDateTerm",DateTime.Today.AddMonths(6).ToShortDateString());
					Press(form,"butSave_Click");
				};
				InFamily(x,y => Press(y,"ToolButDiscount_Click"));
			}),
			MakeSetupCoverage("A discount plan is dropped in its window",EnumPermType.FamilyModule,ArrangeSubscriber,x => {
				x.Windows[nameof(FormDiscountPlanSubEdit)]=form => Press(form,"butDrop_Click");
				InFamily(x,y => Press(y,"ToolButDiscount_Click"));
			}),
			MakeSetupCoverage("A discount plan is dropped from the menu",EnumPermType.FamilyModule,ArrangeSubscriber,x => InFamily(x,y => Press(y,"menuItemRemoveDiscount_Click"))),
			MakeSetupCoverage("A discount plan is dropped and its note is not kept",EnumPermType.FamilyModule,ArrangeSubscriber,x => {
				x.Answers["Save Subscriber Note"]=DialogResult.No;
				InFamily(x,y => Press(y,"menuItemRemoveDiscount_Click"));
			}),
			Make("A discount plan goes when the patient has insurance",EnumPermType.FamilyModule,x => {
				ArrangeSubscriber(x);
				Cover(x,x.Keys["patient"],CARRIER,"");
			},x => InFamily(x,y => y.ModuleSelected(x.Keys["patient"]))),
			//The treatment plans' type and the discounts come with each save of the window: through the API there is no other call for them.
			MakeCoverage("The treatment plans follow a discount plan, another one, none, and insurance",EnumPermType.FamilyModule,ArrangeTreatPlans,x => {
				JoinDiscountPlan(x);
				SayTreatPlans(x,"With a discount plan");
				x.Windows[nameof(FormDiscountPlans)]=form => PickDiscountPlan(form,x.Keys["second_discountplan"]);
				x.Windows[nameof(FormDiscountPlanSubEdit)]=form => {
					Press(form,"butDiscountPlans_Click");
					Press(form,"butSave_Click");
				};
				InFamily(x,y => Press(y,"ToolButDiscount_Click"));
				SayTreatPlans(x,"With another one");
				InFamily(x,y => Press(y,"menuItemRemoveDiscount_Click"));
				SayTreatPlans(x,"Without");
				OnPlan(x,form => {
					Type(form,"textCarrier","Example Plan after a Discount");
					Type(form,"textSubscriberID","EX-123");
				});
				InFamily(x,y => Press(y,"ToolButIns_Click"));
				SayTreatPlans(x,"With insurance");
			}),
			Make("The treatment plans follow when a discount plan goes for insurance",EnumPermType.FamilyModule,x => {
				ArrangeTreatPlans(x);
				DiscountPlanSub discountPlanSub=DiscountPlanSubT.CreateDiscountPlanSub(x.Keys["patient"],x.Keys["discountplan"],DateTime.Today.AddMonths(-2));
				DiscountPlanSubs.UpdateAssociatedDiscountPlanAmts(new List<DiscountPlanSub> { discountPlanSub });
				DataCore.NonQ("UPDATE treatplan SET TPType="+POut.Int((int)TreatPlanType.Discount)+" WHERE PatNum="+POut.Long(x.Keys["patient"])+" AND TPStatus<>"+POut.Int((int)TreatPlanStatus.Saved));
				Cover(x,x.Keys["patient"],CARRIER,"");
			},x => {
				InFamily(x,y => y.ModuleSelected(x.Keys["patient"]));
				SayTreatPlans(x,"With insurance");
			}),
			MakeSetup("An old discount plan is changed",EnumPermType.InsPlanEdit,x => { },x => EditDiscountPlan(x,form => {
				Type(form,"textPlanNote","Cleanings twice a year.");
				Press(form,"butSave_Click");
			})).On("discountplan"),
			MakeSetupCoverage("An old discount plan is dropped",EnumPermType.FamilyModule,x => { },x => {
				DiscountPlanSub discountPlanSub=OpenPmsDentalBusiness.Crud.DiscountPlanSubCrud.SelectOne(x.Keys["discountplansub"]);
				if(Patients.GetPat(discountPlanSub.PatNum)==null) {
					x.Say("No patient",discountPlanSub.PatNum);
					return;
				}
				x.Keys["patient"]=discountPlanSub.PatNum;
				InFamily(x,y => Press(y,"menuItemRemoveDiscount_Click"));
			}).On("discountplansub"),
			#endregion Discount plans
			#region Verification
			Make("Insurance to verify is given to somebody",EnumPermType.InsuranceVerification,ArrangeToVerify,x => InVerification(x,"tabAssignStandard",form => {
				Set(form,"_userNumAssign",Security.CurUser.UserNum);
				Press(form,"butAssignUser_Click");
			})),
			Make("Insurance to verify is taken from everybody",EnumPermType.InsuranceVerification,x => {
				ArrangeToVerify(x);
				foreach(InsVerify insVerify in GetVerifies(x)) {
					insVerify.UserNum=Userods.GetUserByName(TrialUser.Administrator,false).UserNum;
					insVerify.DateLastAssigned=DateTime.Today.AddDays(-2);
					InsVerifies.Update(insVerify);
				}
			},x => InVerification(x,"tabAssignStandard",form => {
				Set(form,"_userNumAssign",0L);
				Press(form,"butAssignUser_Click");
			})),
			Make("Insurance to verify gets a status and a note",EnumPermType.InsuranceVerification,ArrangeToVerify,x => InVerification(x,"tabVerify",form => {
				x.Windows["InputBox"]=y => {
					Get<List<System.Windows.Controls.UserControl>>(y,"ListControls").OfType<WpfControls.UI.TextBox>().First().Text="Waiting for a call back.";
					Press(y,"butOK_Click");
				};
				Press(form,"SetStatus",x.Keys["status"],true);
			})),
			Make("A plan is verified in the list",EnumPermType.InsuranceVerification,ArrangeToVerify,x => InVerification(x,"tabVerify",form => Press(form,"butVerifyPlan_Click"))),
			Make("A patient's coverage is verified in the list",EnumPermType.InsuranceVerification,ArrangeToVerify,x => InVerification(x,"tabVerify",form => Press(form,"butVerifyPat_Click"))),
			Make("Assignments of old visits are cleared where the list opens",EnumPermType.InsuranceVerification,x => {
				ArrangeToVerify(x);
				DataCore.NonQ("UPDATE appointment SET AptDateTime=AptDateTime-INTERVAL 30 DAY WHERE AptNum="+POut.Long(x.Keys["appointment"]));
				foreach(InsVerify insVerify in GetVerifies(x)) {
					insVerify.UserNum=Security.CurUser.UserNum;
					insVerify.DefNum=x.Keys["status"];
					insVerify.DateLastAssigned=DateTime.Today.AddDays(-40);
					InsVerifies.Update(insVerify);
				}
			},x => Show(x,new FormInsVerificationList(),form => { })),
			#endregion Verification
			#region Categories
			MakeSetup("An insurance category is added",EnumPermType.Setup,x => { },x => {
				x.Windows[nameof(FormInsCatEdit)]=form => {
					Type(form,"textDescription","Example Category");
					Type(form,"textPercent","50");
					Press(form,"butSave_Click");
				};
				Show(x,new FormInsCatsSetup(),form => Press(form,"butAddCat_Click"));
			}),
			MakeSetup("An insurance category is changed",EnumPermType.Setup,x => { },x => {
				x.Windows[nameof(FormInsCatEdit)]=form => {
					Type(form,"textDescription","Example Category Renamed");
					Type(form,"textPercent","55");
					Press(form,"butSave_Click");
				};
				InCategories(x,typeof(CovCat),1,(form,row) => Press(form,"gridMain_CellDoubleClick",form,Click(0,row)));
			}),
			MakeSetup("An insurance category is moved up",EnumPermType.Setup,x => { },x => InCategories(x,typeof(CovCat),2,(form,row) => Press(form,"butUp_Click"))),
			MakeSetup("An insurance category is moved down",EnumPermType.Setup,x => { },x => InCategories(x,typeof(CovCat),1,(form,row) => Press(form,"butDown_Click"))),
			MakeSetup("Codes are added to an insurance category",EnumPermType.Setup,x => { },x => {
				x.Windows[nameof(FormInsSpanEdit)]=form => {
					Type(form,"textFrom","D2740");
					Type(form,"textTo","D2794");
					Press(form,"butSave_Click");
				};
				InCategories(x,typeof(CovCat),1,(form,row) => Press(form,"butAddSpan_Click"));
			}),
			MakeSetup("The codes of an insurance category are changed",EnumPermType.Setup,x => { },x => {
				x.Windows[nameof(FormInsSpanEdit)]=form => {
					Type(form,"textTo","D9989");
					Press(form,"butSave_Click");
				};
				InCategories(x,typeof(CovSpan),1,(form,row) => Press(form,"gridMain_CellDoubleClick",form,Click(0,row)));
			}),
			MakeSetup("Codes are taken from an insurance category",EnumPermType.Setup,x => { },x => {
				x.Windows[nameof(FormInsSpanEdit)]=form => Press(form,"butDelete_Click");
				InCategories(x,typeof(CovSpan),1,(form,row) => Press(form,"gridMain_CellDoubleClick",form,Click(0,row)));
			}),
			MakeSetup("An old insurance category is changed",EnumPermType.Setup,x => { },x => {
				using FormInsCatEdit formInsCatEdit=new FormInsCatEdit(OpenPmsDentalBusiness.Crud.CovCatCrud.SelectOne(x.Keys["covcat"]));
				Show(x,formInsCatEdit,form => {
					Type(form,"textPercent","45");
					Press(form,"butSave_Click");
				});
				OpenPmsDental.InsuranceL.SetInvalid(InvalidType.InsCats);//as the list of categories does when it closes
			}).On("covcat"),
			MakeSetup("The old codes of an insurance category are changed",EnumPermType.Setup,x => { },x => {
				using FormInsSpanEdit formInsSpanEdit=new FormInsSpanEdit(OpenPmsDentalBusiness.Crud.CovSpanCrud.SelectOne(x.Keys["covspan"]));
				Show(x,formInsSpanEdit,form => {
					Type(form,"textTo","Z9999");//the old rows have codes of their own
					Press(form,"butSave_Click");
				});
				if(formInsSpanEdit.DialogResult==DialogResult.OK) {
					OpenPmsDental.InsuranceL.SetInvalid(InvalidType.InsCats);//as the list of categories does when it closes
				}
			}).On("covspan").Idle("the window refuses codes of which one is empty"),
			#endregion Categories
			#region Filing codes
			MakeSetup("A filing code is added",EnumPermType.Setup,x => { },x => EditFilingCode(x,-1,form => {
				Type(form,"textDescription","Example Filing Code");
				Type(form,"textEclaimCode","XX");
				Press(form,"butSave_Click");
			})),
			MakeSetup("A filing code is changed",EnumPermType.Setup,x => { },x => EditFilingCode(x,2,form => {
				Type(form,"textDescription","Example Filing Code Renamed");
				Press(form,"butSave_Click");
			})),
			MakeSetup("A filing code is deleted",EnumPermType.Setup,x => { },x => EditFilingCode(x,2,form => Press(form,"butDelete_Click"))),
			MakeSetup("A filing code is moved up",EnumPermType.Setup,x => { },x => InFilingCodes(x,2,form => Press(form,"butUp_Click"))),
			MakeSetup("A filing code is moved down",EnumPermType.Setup,x => { },x => InFilingCodes(x,1,form => Press(form,"butDown_Click"))),
			MakeSetup("A subtype of a filing code is added",EnumPermType.Setup,x => { },x => {
				x.Windows["FrmInsFilingCodeSubtypeEdit"]=form => {
					Type(form,"textDescription","Example Subtype");
					Press(form,"butSave_Click");
				};
				EditFilingCode(x,2,form => Press(form,"butAdd_Click"));
			}),
			MakeSetup("A subtype of a filing code is changed",EnumPermType.Setup,ArrangeSubtype,x => {
				x.Windows["FrmInsFilingCodeSubtypeEdit"]=form => {
					Type(form,"textDescription","Example Subtype Renamed");
					Press(form,"butSave_Click");
				};
				EditFilingCode(x,2,form => Press(form,"gridInsFilingCodeSubtypes_CellDoubleClick",form,Click(0,0)));
			}),
			MakeSetup("A subtype of a filing code is deleted",EnumPermType.Setup,ArrangeSubtype,x => {
				x.Windows["FrmInsFilingCodeSubtypeEdit"]=form => Press(form,"butDelete_Click");
				EditFilingCode(x,2,form => Press(form,"gridInsFilingCodeSubtypes_CellDoubleClick",form,Click(0,0)));
			}),
			MakeSetup("An old filing code is changed",EnumPermType.Setup,x => { },x => Show(x,
				new FormInsFilingCodeEdit { InsFilingCodeCur=OpenPmsDentalBusiness.Crud.InsFilingCodeCrud.SelectOne(x.Keys["insfilingcode"]) },form => {
				Type(form,"textDescription","Example Filing Code Renamed");
				Press(form,"butSave_Click");
			})).On("insfilingcode"),
			MakeSetup("An old subtype of a filing code is changed",EnumPermType.Setup,x => { },x => {
				x.Windows[nameof(FrmInsFilingCodeSubtypeEdit)]=form => {
					Type(form,"textDescription","Example Subtype Renamed");
					Press(form,"butSave_Click");
				};
				InsFilingCodeSubtype insFilingCodeSubtype=OpenPmsDentalBusiness.Crud.InsFilingCodeSubtypeCrud.SelectOne(x.Keys["insfilingcodesubtype"]);
				Show(x,new FormInsFilingCodeEdit { InsFilingCodeCur=OpenPmsDentalBusiness.Crud.InsFilingCodeCrud.SelectOne(insFilingCodeSubtype.InsFilingCodeNum) },form => {
					int row=Get<List<InsFilingCodeSubtype>>(form,"_listInsFilingCodeSubtypes").FindIndex(y => y.InsFilingCodeSubtypeNum==insFilingCodeSubtype.InsFilingCodeSubtypeNum);
					Press(form,"gridInsFilingCodeSubtypes_CellDoubleClick",form,Click(0,row));
				});
				InsuranceL.SetInvalid(InvalidType.InsFilingCodes);//as the list of filing codes does when it closes
			}).On("insfilingcodesubtype"),
			#endregion Filing codes
			#region Payers
			MakeSetup("A payer is added",EnumPermType.Setup,x => { },AddPayer),
			MakeSetup("A payer is changed",EnumPermType.Setup,ArrangePayer,x => EditPayer(x,form => {
				Type(form,"textCarrierName","Example Payer Renamed");
				Get<OpenPmsDental.UI.CheckBox>(form,"checkIsMedicaid").Checked=true;
				Press(form,"butSave_Click");
			})),
			MakeSetup("An old payer is changed",EnumPermType.Setup,x => { },x => EditPayer(x,form => {
				Type(form,"textComments","Checked.");
				Press(form,"butSave_Click");
			})).On("electid"),
			//Not the buttons that ask the clearinghouse: what they do with its answer.
			MakeSetup("The payers of one clearinghouse come in",EnumPermType.Setup,x => { },x => {
				ElectIDs.UpsertFromEDS(new List<IdNameAttributes> { new IdNameAttributes { ID="EX100",Name="Example Payer One",Attributes="1,2" },
					new IdNameAttributes { ID="NULL",Name="Example Payer Without",Attributes="" },new IdNameAttributes { ID="EX101",Name="Example Payer Two",Attributes="" } });
				ElectIDs.RefreshCache();
				x.Say("Payers",ElectIDs.GetWhere(y => y.CommBridge==EclaimsCommBridge.EDS && y.PayorID.StartsWith("EX10")).Count);
			}),
			MakeSetup("The payers of another clearinghouse come in again",EnumPermType.Setup,x => {
				ElectIDs.Insert(new ElectID { PayorID="EX200",CarrierName="Example Payer Three",CommBridge=EclaimsCommBridge.ClaimConnect,Attributes="1",Comments="" });
				ElectIDs.RefreshCache();
			},x => {
				ElectIDs.UpsertFromDentalXChange(new List<OpenPmsDentalBusiness.Dentalxchange2016.supportedTransPayer> {
					new OpenPmsDentalBusiness.Dentalxchange2016.supportedTransPayer { PayerIDCode="EX200",Name="Example Payer Three" },
					new OpenPmsDentalBusiness.Dentalxchange2016.supportedTransPayer { PayerIDCode="EX201",Name="Example Payer Four" } });
				ElectIDs.RefreshCache();
				x.Say("Payers",ElectIDs.GetWhere(y => y.CommBridge==EclaimsCommBridge.ClaimConnect && y.PayorID.StartsWith("EX20")).Count);
			}),
			Make("The IDs of a payer are marked as Medicaid",EnumPermType.CarrierEdit,ArrangePayer,x => OpenPmsApiPayerList.SaveMedicaid(4,new List<string> { "EX001","EX002" },"Example Payer",true)),
			#endregion Payers
			#region Claim forms
			MakeSetup("A claim form is copied",EnumPermType.Setup,x => { },x => Show(x,new FormClaimForms(),form => {
				Get<GridOD>(form,"gridInternal").SetSelected(0,true);
				Press(form,"butCopy_Click");
			})),
			MakeSetup("A claim form is added",EnumPermType.Setup,x => { },x => {
				x.Windows[nameof(FormClaimFormItemEdit)]=AddItem;
				x.Windows[nameof(FormClaimFormEdit)]=form => {
					Type(form,"textDescription","Example Claim Form");
					Press(form,"butAdd_Click");
					Press(form,"butSave_Click");
				};
				Show(x,new FormClaimForms(),form => Press(form,"butAdd_Click"));
			}),
			MakeSetup("A claim form is changed",EnumPermType.Setup,ArrangeClaimForm,x => {
				x.Windows[nameof(FormClaimFormItemEdit)]=AddItem;
				EditClaimForm(x,form => {
					Type(form,"textDescription","Example Claim Form Renamed");
					Type(form,"textOffsetX","3");
					Press(form,"butAdd_Click");
					Press(form,"butSave_Click");
				});
			}),
			MakeSetup("A field is added to a claim form and the form is not saved",EnumPermType.Setup,ArrangeClaimForm,x => {
				x.Windows[nameof(FormClaimFormItemEdit)]=AddItem;
				EditClaimForm(x,form => Press(form,"butAdd_Click"));
			}),
			MakeSetup("A field of a claim form is deleted",EnumPermType.Setup,ArrangeClaimForm,x => {
				x.Windows[nameof(FormClaimFormItemEdit)]=form => Press(form,"butDelete_Click");
				EditClaimForm(x,form => {
					Get<OpenPmsDental.UI.ListBox>(form,"listItems").SelectedIndex=0;
					Press(form,"listItems_DoubleClick");
					Press(form,"butSave_Click");
				});
			}),
			MakeSetup("A claim form is duplicated",EnumPermType.Setup,ArrangeClaimForm,x => InClaimForms(x,form => Press(form,"butDuplicate_Click"))),
			MakeSetup("A claim form is deleted",EnumPermType.Setup,ArrangeClaimForm,x => InClaimForms(x,form => Press(form,"butDelete_Click"))),
			MakeSetup("The plans of a claim form get another form",EnumPermType.Setup,x => {
				ArrangePlan(x);
				ArrangeClaimForm(x);
				InsPlan insPlan=InsPlans.GetPlan(x.Keys["plan"],null);
				InsPlan insPlanOld=insPlan.Copy();
				insPlan.ClaimFormNum=x.Keys["claimform"];
				InsPlans.Update(insPlan,insPlanOld);
			},x => InClaimForms(x,form => {
				Get<OpenPmsDental.UI.ComboBox>(form,"comboReassign").SelectedIndex=0;
				Press(form,"butReassign_Click");
			})),
			MakeSetup("An old claim form is changed",EnumPermType.Setup,x => { },x => EditClaimForm(x,form => {
				Type(form,"textDescription","Example Claim Form Renamed");
				Press(form,"butSave_Click");
			})).On("claimform"),
			MakeSetup("An old field of a claim form is changed",EnumPermType.Setup,x => { },x => {
				ClaimFormItem claimFormItem=GetOldField(x);
				x.Keys["claimform"]=claimFormItem.ClaimFormNum;
				x.Windows[nameof(FormClaimFormItemEdit)]=form => {
					Type(form,"textFormatString","MM/dd/yyyy");
					Press(form,"butSave_Click");
				};
				EditClaimForm(x,form => {
					Type(form,"textDescription","Example Claim Form");//the form of the old fields has none
					Get<OpenPmsDental.UI.ListBox>(form,"listItems").SelectedIndex=Get<ClaimForm>(form,"_claimForm").Items.FindIndex(y => y.ClaimFormItemNum==claimFormItem.ClaimFormItemNum);
					Press(form,"listItems_DoubleClick");
					Press(form,"butSave_Click");
				});
				//The program writes all fields anew, the API changes the one: said here, because the rows cannot be compared.
				x.Say("Fields",string.Join(" | ",DataCore.GetTable("SELECT COALESCE(FieldName,''),COALESCE(FormatString,''),COALESCE(ImageFileName,''),XPos,YPos FROM claimformitem WHERE ClaimFormNum="
					+POut.Long(claimFormItem.ClaimFormNum)+" ORDER BY FieldName,FormatString").Select().Select(y => string.Join(",",y.ItemArray))));
			}).On("claimformitem"),
			#endregion Claim forms
			#region Clearinghouses
			//No user name or password: a value that is one must be in no result.
			MakeSetup("A clearinghouse is added",EnumPermType.Setup,x => { },x => {
				x.Windows[nameof(FormClearinghouseEdit)]=form => {
					Type(form,"textDescription","Example Clearinghouse");
					Type(form,"textPayors","EX001,EX002");
					Press(form,"butSave_Click");
				};
				Show(x,new FormClearinghouses(),form => Press(form,"butAdd_Click"));
			}),
			MakeSetup("A clearinghouse is changed",EnumPermType.Setup,ArrangeClearinghouse,x => EditClearinghouse(x,form => {
				Type(form,"textDescription","Example Clearinghouse Renamed");
				Press(form,"butSave_Click");
			})),
			MakeSetup("A clearinghouse is deleted",EnumPermType.Setup,ArrangeClearinghouse,x => EditClearinghouse(x,form => Press(form,"butDelete_Click"))),
			#endregion Clearinghouses
			#region Blue book
			MakeSetup("The blue book is turned on",EnumPermType.Setup,x => { },x => {
				x.Answers["anonymously share"]=DialogResult.No;
				SaveBlueBook(x,AllowedFeeSchedsAutomate.BlueBook,form => Type(form,"textUcrFeePercent","80"));
			}),
			MakeSetup("The rules of the blue book are put in another order",EnumPermType.Setup,x => { },x => SaveBlueBook(x,null,form => {
				Get<GridOD>(form,"gridInsBlueBookRules").SetSelected(1,true);
				Press(form,"ButUp_Click");
			})),
			MakeSetup("Allowed fee schedules are made for the carriers",EnumPermType.Setup,ArrangePlan,x => SaveBlueBook(x,AllowedFeeSchedsAutomate.LegacyBlueBook,form => { })),
			#endregion Blue book
			#region From outside
			//Each category at a place of its own: of two for diagnostic work at one place, either may get the plan's benefit.
			MakeSetup("A new family is entered with its insurance",EnumPermType.FamilyModule,x => {
				List<CovCat> listCovCats=CovCats.GetDeepCopy().OrderBy(y => y.CovOrder).ThenBy(y => y.CovCatNum).ToList();
				for(int i=0;i<listCovCats.Count;i++) {
					DataCore.NonQ("UPDATE covcat SET CovOrder="+POut.Int(i)+" WHERE CovCatNum="+POut.Long(listCovCats[i].CovCatNum));
				}
				CovCats.RefreshCache();
			},x => {
				x.Windows["FrmPatientAddAll"]=form => {
					for(int i=1;i<=5;i++) {
						Get<WpfControls.UI.ComboClinic>(form,"comboClinic"+i).ClinicNumSelected=Rows.CLINIC;
					}
					Type(form,"textLName1","Newfamily");
					Type(form,"textFName1","Robin");
					Type(form,"textLName2","Newfamily");
					Type(form,"textFName2","Sam");
					Get<WpfControls.UI.ComboBox>(form,"comboSubscriber1").SelectedIndex=1;
					Type(form,"textSubscriberID1","EX-555");
					Type(form,"textCarrier1","Example Family Plan");
					Type(form,"textPhone1","(503)555-0180");
					Get<WpfControls.UI.CheckBox>(form,"checkInsOne1").Checked=true;
					Get<WpfControls.UI.CheckBox>(form,"checkInsOne2").Checked=true;
					Press(form,"butSave_Click");
				};
				new FrmPatientAddAll().ShowDialog();
			}),
			Make("Pending insurance is corrected",EnumPermType.InsPlanEdit,ArrangePending,x => InPending(x,form => {
				Type(form,"textGroupNum","G-700");
				Press(form,"butSaveEdits_Click");
			})),
			Make("Pending insurance is deleted",EnumPermType.InsPlanEdit,ArrangePending,x => InPending(x,form => Press(form,"butDelete_Click"))),
			Make("Pending insurance becomes insurance",EnumPermType.InsPlanEdit,ArrangePending,x => InPending(x,form => Press(form,"butConvert_Click"))),
			Make("Pending insurance of an existing plan becomes insurance",EnumPermType.InsPlanEdit,x => {
				ArrangePending(x);
				x.Keys["other_patient"]=Rows.NewPatient("Another","Chris").PatNum;
				Cover(x,x.Keys["other_patient"],"Example Pending Plan","other_");
				InsPlan insPlan=InsPlans.GetPlan(x.Keys["other_plan"],null);
				InsPlan insPlanOld=insPlan.Copy();
				insPlan.GroupNum="G-600";
				InsPlans.Update(insPlan,insPlanOld);
			},x => InPending(x,form => Press(form,"butConvert_Click"))),
			Make("Old pending insurance is corrected",EnumPermType.InsPlanEdit,x => { },x => InPending(x,form => {
				Type(form,"textGroupNum","G-700");
				Press(form,"butSaveEdits_Click");
			})).On("inspending"),
			Make("Insurance of a web form waits for a look",EnumPermType.InsPlanEdit,ArrangePatient,x => InsPendings.Insert(NewPending(x.Keys["patient"]))).Open("createInsPending"),
			Make("Insurance comes in with an 834 file",EnumPermType.InsPlanEdit,ArrangePatient,x => Import834(x,"001",isDropping:false)),
			Make("An 834 file ends the insurance",EnumPermType.InsPlanEdit,x => {
				ArrangePatient(x);
				Import834(x,"001",isDropping:false);
				x.Said.Clear();
			},x => Import834(x,"002",isDropping:false)),
			Make("An 834 file brings a new patient with a new employer",EnumPermType.InsPlanEdit,x => { },x => Import834(x,new Patient { LName="Newcomer",FName="Dana",
				Birthdate=new DateTime(1990,5,6),Address="12 Second Street",City="Salem",State="OR",Zip="97301" },"001",isDropping:false,isNew:true)).Open("createEmployer"),//the list of employers asks no right
			MakeSetup("The subscriber of an eForm's insurance is no patient yet",EnumPermType.FamilyModule,ArrangePatient,x => {
				x.Windows[nameof(FrmEFormPatientAdd)]=form => {
					Type(form,"textFName","Casey");
					Type(form,"textLName","Subscriberton");
					Type(form,"textBirthdate",new DateTime(1980,3,4).ToShortDateString());
					Press(form,"butOK_Click");
				};
				FrmEFormPatientAdd frmEFormPatientAdd=new FrmEFormPatientAdd(x.Keys["patient"],eFormNum:0);
				x.Say("Closed with",frmEFormPatientAdd.ShowDialog());
				x.SayKey("New person","patient",frmEFormPatientAdd.PatNumCreated);
			}),
			Make("An 834 file drops insurance that it does not have",EnumPermType.InsPlanEdit,ArrangePlan,x => Import834(x,"001",isDropping:true)),
			//The program does these when it starts, whoever has signed in.
			Make("A plan is updated by Trojan",EnumPermType.None,ArrangeTrojan,x => x.Say("Updated",Trojan.ProcessTrojanPlan(NewTrojanPlan(),updateBenefits:true,updateNoteAutomatic:true))),
			Make("A plan is updated by Trojan without its benefits",EnumPermType.None,ArrangeTrojan,
				x => x.Say("Updated",Trojan.ProcessTrojanPlan(NewTrojanPlan("Example Second"),updateBenefits:false,updateNoteAutomatic:true))),
			Make("A plan is dropped by Trojan",EnumPermType.None,ArrangeTrojan,DropByTrojan),
			MakeSetup("Canadian carriers come in",EnumPermType.CarrierCreate,x => {
				CarrierT.CreateCarrier("Example Old Life",electID:"000901");
				DataCore.NonQ("UPDATE carrier SET IsCDA=1 WHERE ElectID='000901'");
				Carriers.RefreshCache();
			},x => InCanada(() => ItransNCpl.UpdateCarriersFromJsonList(JsonConvert.DeserializeObject<ItransNCpl>("{\"Carriers\":["+GetCanadianCarrier("Example Life","000901","TGB")+","
				+GetCanadianCarrier("Example New Life","000902","TGB")+"]}")!,isAutomatic:false,
				ItransImportFields.Phone|ItransImportFields.Address|ItransImportFields.AddMissing))),
			MakeSetup("A Canadian carrier of an unknown network comes in",EnumPermType.CarrierCreate,x => { },x => InCanada(() => ItransNCpl.UpdateCarriersFromJsonList(
				JsonConvert.DeserializeObject<ItransNCpl>("{\"Carriers\":["+GetCanadianCarrier("Example Other Life","000903","TEST")+"]}")!,isAutomatic:false,ItransImportFields.AddMissing))),
			#endregion From outside
			#region What a window does besides
			Make("The carrier of a plan's label is a new one",EnumPermType.CarrierEdit,ArrangePlan,x => FindCarrier(x,"Example Label Carrier")),
			Make("The carrier of a plan's label is there",EnumPermType.CarrierEdit,ArrangePlan,x => FindCarrier(x,CARRIER)).Idle("the carrier is found"),
			Make("The plans of a family are shown and one is gone",EnumPermType.None,x => {
				ArrangePlan(x);
				DataCore.NonQ("DELETE FROM insplan WHERE PlanNum="+POut.Long(x.Keys["plan"]));
			},x => Show(x,new FormPlansForFamily { FamilyCur=Patients.GetFamily(x.Keys["patient"]) },form => { })),
			#endregion What a window does besides
		};

		///<summary>These change every plan of the practice, so they come after all others.</summary>
		public static readonly TrialAction[] WholePractice=new[] {
			Make("Unused plans are hidden",EnumPermType.InsPlanEdit,x => {
				ArrangePlan(x);
				InsuranceT.AddInsurance(Patients.GetPat(x.Keys["patient"]),"Example Unused Plan",ordinal:2);
				InsPlan insPlan=InsPlans.GetByCarrierName("Example Unused Plan").Single();
				InsSubs.GetListForPlanNum(insPlan.PlanNum).ForEach(y => {
					TakeSubscription(y.InsSubNum);
				});
			},x => Show(x,new FormInsPlans(),form => Press(form,"butHide_Click"))),
			MakeSetup("All subscriptions pay the patient",EnumPermType.InsPlanChangeAssign,ArrangePlan,x => ClickPreference("checkInsDefaultAssignmentOfBenefits",false)),
			MakeSetup("All subscriptions pay the office",EnumPermType.InsPlanChangeAssign,ArrangePlan,x => ClickPreference("checkInsDefaultAssignmentOfBenefits",true)),
			MakeSetup("All plans show the office's fees on claims",EnumPermType.Setup,ArrangePlan,x => ClickPreference("checkInsDefaultShowUCRonClaims",true)),
			MakeSetup("All plans get one rule for two insurances",EnumPermType.Setup,ArrangePlan,x => {
				using UserControlFamilyInsurance userControlFamilyInsurance=new UserControlFamilyInsurance();
				userControlFamilyInsurance.FillFamilyInsurance();
				OpenPmsDental.UI.ComboBox comboCobRule=Get<OpenPmsDental.UI.ComboBox>(userControlFamilyInsurance,"comboCobRule");
				if(comboCobRule.Items.Count==0) {
					comboCobRule.Items.AddEnums<EnumCobRule>();
				}
				comboCobRule.SelectedIndex=(int)EnumCobRule.Standard;
				Press(userControlFamilyInsurance,"comboCobRule_SelectionChangeCommitted");
			}),
			MakeSetup("All percentage plans become PPO plans",EnumPermType.SecurityAdmin,ArrangePlan,x => {
				using FormDatabaseMaintenance formDatabaseMaintenance=new FormDatabaseMaintenance();
				Press(formDatabaseMaintenance,"ChangeToPercentageInsurancePlanType");
			}),
			MakeSetup("All PPO plans become percentage plans",EnumPermType.SecurityAdmin,ArrangePlan,x => {
				using FormDatabaseMaintenance formDatabaseMaintenance=new FormDatabaseMaintenance();
				Press(formDatabaseMaintenance,"ChangeToCategoryInsurancePlanType");
			}),
			//The defaults of the categories: every plan's benefits stand on them.
			MakeSetup("The insurance categories are reset",EnumPermType.Setup,x => {
				//The button wants one category of each kind.
				DataCore.NonQ("UPDATE covcat c JOIN (SELECT EbenefitCat,MIN(CovCatNum) AS CovCatNum FROM covcat WHERE IsHidden=0 GROUP BY EbenefitCat) kept ON kept.EbenefitCat=c.EbenefitCat "
					+"SET c.EbenefitCat=0 WHERE c.CovCatNum<>kept.CovCatNum");
				CovCats.RefreshCache();
			},x => Show(x,new FormInsCatsSetup(),form => Press(form,"butDefaultsReset_Click"))),
		};

		public static readonly TrialRace[] Races=new[] {
			new TrialRace("Two combine the same carriers, each into the other",ArrangeTwoPlans,x => CombineCarriers(x,"second_carrier"),x => CombineCarriers(x,"carrier"),x => {
				x.Say("Carriers left",OpenPmsDentalBusiness.Crud.CarrierCrud.SelectMany("SELECT * FROM carrier WHERE CarrierNum IN("+POut.Long(x.Keys["carrier"])+","
					+POut.Long(x.Keys["second_carrier"])+")").Count);
				x.Say("Plans without a carrier",new[] { "plan","second_plan" }.Count(y => OpenPmsDentalBusiness.Crud.CarrierCrud.SelectOne(InsPlans.GetPlan(x.Keys[y],null).CarrierNum)==null));
			}) { Permission=EnumPermType.InsCarrierCombine },
			new TrialRace("A patient joins a discount plan twice",x => ArrangeInRace(x,ArrangeDiscountPlan),JoinDiscountPlan,JoinDiscountPlan,
				x => x.Say("Memberships",OpenPmsDentalBusiness.Crud.DiscountPlanSubCrud.SelectMany("SELECT * FROM discountplansub WHERE PatNum="+POut.Long(x.Keys["patient"])).Count)) { User=TrialUser.Administrator,Permission=EnumPermType.DiscountPlanAddDrop },
			new TrialRace("Two make insurance of the same pending insurance",ArrangePending,x => InPending(x,form => Press(form,"butConvert_Click")),
				x => InPending(x,form => Press(form,"butConvert_Click")),x => {
				x.Say("Coverage",PatPlans.Refresh(x.Keys["patient"]).Count);
				x.Say("Still pending",InsPendings.GetForPat(x.Keys["patient"]).Count);
			}) { Permission=EnumPermType.InsPlanEdit },
		};

		#region Rows
		private static void ArrangeUnusedCarrier(TrialContext trialContext) {
			trialContext.Keys["carrier"]=CarrierT.CreateCarrier("Example Unused Carrier").CarrierNum;
			Carriers.RefreshCache();
		}

		private static void ArrangeDiscountPlan(TrialContext trialContext) {
			ArrangePatient(trialContext);
			trialContext.Keys["feesched"]=NewFeeSched(FeeScheduleType.Normal,"Example Discount Fees",950,60);
			trialContext.Keys["discountplan"]=NewDiscountPlan(trialContext,"Example Discounts");
		}

		private static long NewDiscountPlan(TrialContext trialContext,string description) {
			DiscountPlan discountPlan=DiscountPlanT.CreateDiscountPlan(description,SetupListsActions.NewDefinition(DefCat.AdjTypes,"Example "+description,"dp"),trialContext.Keys["feesched"]);
			return discountPlan.DiscountPlanNum;
		}

		///<summary>A patient with an active, an inactive and a saved treatment plan, a crown and a cleaning on the active one, and two discount plans with other fees.</summary>
		private static void ArrangeTreatPlans(TrialContext trialContext) {
			TreatmentPlansActions.ArrangeInactive(trialContext);
			long patNum=trialContext.Keys["patient"];
			trialContext.Keys["cleaning"]=ProcedureT.CreateProcedure(Patients.GetPat(patNum),CLEANING,ProcStat.TP,"",95,clinicNum:Rows.CLINIC).ProcNum;
			TreatPlans.AuditPlans(patNum,TreatPlanType.Insurance);
			trialContext.Keys["saved"]=TreatPlanT.CreateTreatPlan(patNum,"Saved plan",new List<Procedure> { Procedures.GetOneProc(trialContext.Keys["cleaning"],false) },TreatPlanStatus.Saved,note:"").TreatPlanNum;
			trialContext.Keys["feesched"]=NewFeeSched(FeeScheduleType.Normal,"Example Fees of the Second",800,40);
			trialContext.Keys["second_discountplan"]=NewDiscountPlan(trialContext,"Example Discounts Two");
			trialContext.Keys["feesched"]=NewFeeSched(FeeScheduleType.Normal,"Example Discount Fees",950,60);
			trialContext.Keys["discountplan"]=NewDiscountPlan(trialContext,"Example Discounts");
		}

		///<summary>The plans' types, and the fees of the procedures on them, at this moment: a later step changes them again.</summary>
		private static void SayTreatPlans(TrialContext trialContext,string when) {
			string patient=" WHERE PatNum="+POut.Long(trialContext.Keys["patient"]);
			trialContext.Say(when+", plans",DataCore.GetScalar("SELECT GROUP_CONCAT(CONCAT('status ',TPStatus,' type ',TPType) ORDER BY TreatPlanNum SEPARATOR '; ') FROM treatplan"+patient));
			trialContext.Say(when+", procedures",DataCore.GetScalar("SELECT GROUP_CONCAT(CONCAT('status ',ProcStatus,' fee ',ROUND(ProcFee,2),' discount ',ROUND(DiscountPlanAmt,2)) ORDER BY ProcNum SEPARATOR '; ') "
				+"FROM procedurelog"+patient));
		}

		private static void ArrangeSubscriber(TrialContext trialContext) {
			ArrangeDiscountPlan(trialContext);
			DiscountPlanSub discountPlanSub=DiscountPlanSubT.CreateDiscountPlanSub(trialContext.Keys["patient"],trialContext.Keys["discountplan"],DateTime.Today.AddMonths(-2),
				subNote:"Paid for a year.");
			DiscountPlanSubs.UpdateAssociatedDiscountPlanAmts(new List<DiscountPlanSub> { discountPlanSub });
		}

		///<summary>An insured patient with a visit in two days.</summary>
		private static void ArrangeToVerify(TrialContext trialContext) {
			ArrangePlan(trialContext);
			trialContext.Keys["status"]=DefT.CreateDefinition(DefCat.InsuranceVerificationStatus,"Example Called","").DefNum;
			trialContext.Keys["appointment"]=AppointmentT.CreateAppointment(trialContext.Keys["patient"],DateTime.Today.AddDays(2).AddHours(10),Rows.GetOperatory().OperatoryNum,
				Patients.GetPat(trialContext.Keys["patient"]).PriProv,clinicNum:Rows.CLINIC).AptNum;
			DataCore.NonQ("UPDATE insplan SET HideFromVerifyList=0 WHERE PlanNum="+POut.Long(trialContext.Keys["plan"]));
		}

		private static List<InsVerify> GetVerifies(TrialContext trialContext) {
			return new[] { InsVerifies.GetOneByFKey(trialContext.Keys["plan"],VerifyTypes.InsuranceBenefit),InsVerifies.GetOneByFKey(trialContext.Keys["patplan"],VerifyTypes.PatientEnrollment) }
				.Where(x => x!=null).ToList();
		}

		private static void ArrangeSubtype(TrialContext trialContext) {
			InsFilingCode insFilingCode=InsFilingCodes.GetDeepCopy()[2];
			InsFilingCodeSubtypes.Insert(new InsFilingCodeSubtype { InsFilingCodeNum=insFilingCode.InsFilingCodeNum,Descript="A First Example Subtype" });
			InsFilingCodeSubtypes.RefreshCache();
		}

		private static void ArrangePayer(TrialContext trialContext) {
			trialContext.Keys["electid"]=ElectIDs.Insert(new ElectID { PayorID="EX001",CarrierName="Example Payer",Comments="",Attributes="",ProviderTypes="" });
			ElectIDs.RefreshCache();
		}

		private static void ArrangeClaimForm(TrialContext trialContext) {
			ClaimForm claimForm=ClaimForms.GetInternalClaims()[0];
			claimForm.Description="Example Claim Form";
			ClaimForms.Insert(claimForm,includeClaimFormItems:true);
			trialContext.Keys["claimform"]=claimForm.ClaimFormNum;
			ClaimFormItems.RefreshCache();
			ClaimForms.RefreshCache();
		}

		private static void ArrangeClearinghouse(TrialContext trialContext) {
			trialContext.Keys["clearinghouse"]=Clearinghouses.Insert(new Clearinghouse { Description="Example Clearinghouse",Payors="EX001",ExportPath="",ResponsePath="",Password="",
				LoginID="",ClientProgram="",ISA02="",ISA04="",ISA05="ZZ",ISA07="ZZ",ISA08="",ISA15="P",GS03="",ISA16="",SeparatorData="",SeparatorSegment="",SenderTIN="",SenderName="",
				SenderTelephone="" });
			Clearinghouses.RefreshCache();
		}

		private static void ArrangePending(TrialContext trialContext) {
			ArrangePatient(trialContext);
			trialContext.Keys["inspending"]=InsPendings.Insert(NewPending(trialContext.Keys["patient"]));
		}

		private static InsPending NewPending(long patNum) {
			return new InsPending { PatNum=patNum,PatNumSubscriber=patNum,Ordinal=1,Relationship=Relat.Self,CarrierName="Example Pending Plan",Phone="(503)555-0160",GroupName="",GroupNum="G-600",
				Employer="",SubscriberID="EX-321" };
		}

		private static void ArrangeTrojan(TrialContext trialContext) {
			DataCore.NonQ("UPDATE insplan SET TrojanID='' WHERE TrojanID='"+TROJAN_ID+"'");//an earlier action's
			ArrangePlan(trialContext);
			InsPlan insPlan=InsPlans.GetPlan(trialContext.Keys["plan"],null);
			InsPlan insPlanOld=insPlan.Copy();
			insPlan.TrojanID=TROJAN_ID;
			InsPlans.Update(insPlan,insPlanOld);
		}

		///<summary>Trojan's file of deleted plans, read when the program starts.</summary>
		private static void DropByTrojan(TrialContext trialContext) {
			string path=Path.Combine(Path.GetTempPath(),"ApiTrialTrojan"+Guid.NewGuid().ToString("N")+".txt");
			File.WriteAllText(path,TROJAN_ID+"\tF\t\tP\t\t\t\t\r\n");
			try {
				Trojan.ProcessDeletedPlans(path,(table,collectionRecords,isTrojan) => trialContext.Say("Printed",table.Rows.Count),text => trialContext.Say("Shown",text));
				trialContext.Say("The file is there",File.Exists(path));
			}
			finally {
				File.Delete(path);
			}
		}

		///<summary>What the button Label of the plan window does before it prints.</summary>
		private static void FindCarrier(TrialContext trialContext,string name) {
			Carrier carrier=Carriers.GetIdentical(new Carrier { CarrierName=name,Phone="",Address="",Address2="",City="",State="",Zip="",ElectID="" });
			trialContext.SayKey("Carrier","carrier",carrier.CarrierNum);
		}

		private static TrojanObject NewTrojanPlan(string name="Example") {
			return new TrojanObject { TROJANID=TROJAN_ID,ENAME=name+" Works",PLANDESC="Example Group",POLICYNO="G-800",ELIGPHONE="(503)555-0170",ECLAIMS=true,PAYERID="EX300",
				MAILTO=name+" Trojan Carrier",MAILTOST="300 Third Street",MAILCITYONLY="Salem",MAILSTATEONLY="OR",MAILZIPONLY="97301",BenefitNotes="Two cleanings a year.",
				PlanNote="From the file.",MonthRenewal=1,BenefitList=new List<Benefit> {
					new Benefit { BenefitType=InsBenefitType.CoInsurance,CovCatNum=CovCats.GetForEbenCat(EbenefitCategory.Crowns).CovCatNum,Percent=60,MonetaryAmt=-1,
						TimePeriod=BenefitTimePeriod.CalendarYear },
					new Benefit { BenefitType=InsBenefitType.Limitations,Percent=-1,MonetaryAmt=1200,TimePeriod=BenefitTimePeriod.CalendarYear,CoverageLevel=BenefitCoverageLevel.Individual },
				} };
		}

		private static string GetCanadianCarrier(string name,string electID,string networkFolder) {
			return "{\"Name\":{\"En\":\""+name+"\",\"Fr\":\"Exemple Vie\"},\"Bin\":\""+electID+"\",\"Versions\":[\"04\"],\"Claim_11\":\"Y\",\"Telephone\":[],"
				+"\"Address\":[{\"Street1\":\"1 Test St\",\"City\":\"Sampletown\",\"Province\":\"ON\",\"Postal_Code\":\"A1A 1A1\"}],\"Network\":[{\"Network_Folder\":\""+networkFolder+"\"}]}";
		}

		///<summary>maintenance: 001 a change, 002 the end of the coverage.</summary>
		private static void Import834(TrialContext trialContext,string maintenance,bool isDropping) {
			Import834(trialContext,Patients.GetPat(trialContext.Keys["patient"]),maintenance,isDropping,isNew:false);
		}

		///<summary>isNew: the file brings the patient, and an employer.</summary>
		private static void Import834(TrialContext trialContext,Patient patient,string maintenance,bool isDropping,bool isNew) {
			string text="ISA*00*          *00*          *ZZ*SENDER         *ZZ*RECEIVER       *201209*0602*=*00501*001423769*0*P*>~\n"
				+"GS*BE*SENDER*RECEIVER*20201209*0602*1*X*005010X220A1~\nST*834*1*005010X220A1~\nBGN*00*1*20201209*0602****2~\n"
				+"N1*P5*Example Import Plan*FI*930000000~\nN1*IN*Example Import Plan*FI*930000000~\n"
				+"INS*Y*18*001*33*A~\nREF*0F*EX834~\nREF*1L*G834~\nREF*23*EX834~\n"
				+"NM1*IL*1*"+patient.LName+"*"+patient.FName+"****34*000000000~\nN3*"+patient.Address+"~\nN4*"+patient.City+"*"+patient.State+"*"+patient.Zip+"~\n"
				+"DMG*D8*"+patient.Birthdate.ToString("yyyyMMdd")+"*U**N~\n"
				+(isNew ? "NM1*36*2*Example Import Employer~\nPER*EP**TE*5035550188~\nN3*400 Fourth Street~\nN4*Salem*OR*97301~\n" : "")
				+"HD*"+maintenance+"**DEN*N*IND~\nDTP*348*D8*20200101~\nDTP*349*D8*20301231~\nSE*"+(isNew ? "19" : "15")+"*1~\nGE*1*1~\nIEA*1*001423769~";
			X834 x834=new X834(new X12object(text));
			string folder=Path.Combine(Path.GetTempPath(),"ApiTrial834"+Guid.NewGuid().ToString("N"));//the import moves the file to an Archive folder beside it
			x834.FilePath=Path.Combine(folder,"example.834");
			Directory.CreateDirectory(folder);
			File.WriteAllText(x834.FilePath,text);
			try {
				List<PatientFor834Import> listPatients=isNew ? Patients.GetAllPatsFor834Imports() : new List<PatientFor834Import> { new PatientFor834Import(patient) };
				listPatients.Sort();//as the window does
				EtransL.ImportInsurancePlansReturnData returnData=EtransL.ImportInsurancePlansUsingPatientLimited(x834,listPatients,doCreatePatient:isNew,doCreateEmployer:true,doDropExistingInsurance:isDropping);
				if(isNew) {
					trialContext.Say("Patients and employers made",returnData.createdPatsCount+", "+returnData.createdEmployerCount);
				}
				trialContext.Say("Plans made and changed",returnData.createdInsPlanCount+", "+returnData.updatedInsPlanCount);
				trialContext.Say("Subscriptions changed",returnData.updatedInsSubCount);
				trialContext.Say("Coverage made and dropped",returnData.createdPatPlanCount+", "+returnData.droppedPatPlanCount);
			}
			finally {
				Directory.Delete(folder,true);
			}
		}
		#endregion Rows

		#region What staff do
		private static void EditCarrier(TrialContext trialContext,long carrierNum,Action<Form> action) {
			using FormCarrierEdit formCarrierEdit=new FormCarrierEdit();
			formCarrierEdit.IsNew=carrierNum==0;
			formCarrierEdit.CarrierCur=carrierNum==0 ? new Carrier() : OpenPmsDentalBusiness.Crud.CarrierCrud.SelectOne(carrierNum);
			Show(trialContext,formCarrierEdit,action);
			if(formCarrierEdit.DialogResult==DialogResult.OK) {
				OpenPmsDental.InsuranceL.SetInvalid(InvalidType.Carriers);//as the list of carriers does after its window
			}
		}

		private static void TypeCarrier(Form form,string name) {
			Type(form,"textCarrierName",name);
			Type(form,"textPhone","(503)555-0150");
			Type(form,"textAddress","200 Second Street");
			Type(form,"textCity","Albany");
			Type(form,"textState","OR");
			Type(form,"textZip","97321");
			Type(form,"textElectID","EX900");
		}

		private static void CombineCarriers(TrialContext trialContext,string carrierInto) {
			string[] arrayCarrierNums=new[] { trialContext.Keys["carrier"].ToString(),trialContext.Keys["second_carrier"].ToString() };
			trialContext.Windows[nameof(FormCarrierCombine)]=form => {
				Get<GridOD>(form,"gridMain").SetSelected(Get<List<Carrier>>(form,"_listCarriers").FindIndex(x => x.CarrierNum==trialContext.Keys[carrierInto]),true);
				Press(form,"butOK_Click");
			};
			Show(trialContext,new FormCarriers(),form => {
				Type(form,"textCarrier",CARRIER);
				Press(form,"FillGrid");
				System.Data.DataTable table=Get<System.Data.DataTable>(form,"_table");
				GridOD gridOD=Get<GridOD>(form,"gridMain");
				gridOD.SetAll(false);
				for(int i=0;i<table.Rows.Count;i++) {
					if(arrayCarrierNums.Contains(table.Rows[i]["CarrierNum"].ToString())) {
						gridOD.SetSelected(i,true);
					}
				}
				Press(form,"butCombine_Click");
			});
		}

		private static void EditDiscountPlan(TrialContext trialContext,Action<Form> action) {
			Show(trialContext,new FormDiscountPlanEdit { DiscountPlanCur=DiscountPlans.GetPlan(trialContext.Keys["discountplan"]) },action);
		}

		private static void PickDiscountPlan(Form form,long discountPlanNum) {
			int row=Get<GridOD>(form,"gridMain").ListGridRows.ToList().FindIndex(x => ((DiscountPlan)x.Tag).DiscountPlanNum==discountPlanNum);
			Get<GridOD>(form,"gridMain").SetSelected(row,true);
			Press(form,"gridMain_CellDoubleClick",form,Click(0,row));
		}

		private static void JoinDiscountPlan(TrialContext trialContext) {
			trialContext.Windows[nameof(FormDiscountPlans)]=form => PickDiscountPlan(form,trialContext.Keys["discountplan"]);
			trialContext.Windows[nameof(FormDiscountPlanSubEdit)]=form => Press(form,"butSave_Click");
			InFamily(trialContext,x => Press(x,"ToolButDiscount_Click"));
		}

		///<summary>Insurance Verification List with the patient's row selected. tab: the tab it is done on.</summary>
		private static void InVerification(TrialContext trialContext,string tab,Action<Form> action) {
			Show(trialContext,new FormInsVerificationList(),form => {
				Get<OpenPmsDental.UI.TabControl>(form,"tabControl1").SelectedTab=Get<OpenPmsDental.UI.TabPage>(form,tab);
				Press(form,"FillControls");
				string[] arrayGrids=tab=="tabVerify" ? new[] { "gridMain","gridPastDue" } : new[] { "gridAssignStandard" };
				foreach(string grid in arrayGrids) {
					GridOD gridOD=Get<GridOD>(form,grid);
					int row=gridOD.ListGridRows.ToList().FindIndex(x => x.Tag is InsVerifyGridObject insVerifyGridObject && insVerifyGridObject.GetPatNum()==trialContext.Keys["patient"]);
					if(row==-1) {
						continue;
					}
					gridOD.SetSelected(row,true);
					if(tab=="tabVerify") {
						Set(form,"_insVerifyGridObjectRowSelected",gridOD.ListGridRows[row].Tag);
					}
					trialContext.Say("Selected in",grid);
					action(form);
					return;
				}
				trialContext.Say("Not in the list",string.Join(", ",arrayGrids.Select(x => x+" "+Get<GridOD>(form,x).ListGridRows.Count)));
			});
		}

		///<summary>Insurance Categories with a row of the kind selected: the number-th, from 0.</summary>
		private static void InCategories(TrialContext trialContext,Type type,int number,Action<Form,int> action) {
			Show(trialContext,new FormInsCatsSetup(),form => {
				GridOD gridOD=Get<GridOD>(form,"gridMain");
				int row=Enumerable.Range(0,gridOD.ListGridRows.Count).Where(x => gridOD.ListGridRows[x].Tag.GetType()==type).ElementAt(number);
				gridOD.SetSelected(row,true);
				action(form,row);
			});
		}

		private static void InFilingCodes(TrialContext trialContext,int row,Action<Form> action) {
			Show(trialContext,new FormInsFilingCodes(),form => {
				if(row>=0) {
					Get<GridOD>(form,"gridMain").SetSelected(row,true);
				}
				action(form);
			});
		}

		///<summary>row: -1 for a new one.</summary>
		private static void EditFilingCode(TrialContext trialContext,int row,Action<Form> action) {
			trialContext.Windows[nameof(FormInsFilingCodeEdit)]=action;
			InFilingCodes(trialContext,row,form => {
				if(row<0) {
					Press(form,"butAdd_Click");
					return;
				}
				Press(form,"gridMain_CellDoubleClick",form,Click(0,row));
			});
		}

		private static void AddPayer(TrialContext trialContext) {
			trialContext.Windows[nameof(FormElectIDEdit)]=form => {
				Type(form,"textPayerID","EX001");
				Type(form,"textCarrierName","Example Payer");
				Type(form,"textComments","For the example plans.");
				Press(form,"butSave_Click");
			};
			Show(trialContext,new FormElectIDs(),form => Press(form,"butAdd_Click"));
		}

		private static void EditPayer(TrialContext trialContext,Action<Form> action) {
			Show(trialContext,new FormElectIDEdit { ElectIDCur=OpenPmsDentalBusiness.Crud.ElectIDCrud.SelectOne(trialContext.Keys["electid"]) },action);
		}

		private static void AddItem(Form form) {
			Get<System.Windows.Forms.ListBox>(form,"listFieldName").SelectedIndex=3;
			Press(form,"butSave_Click");
		}

		private static void InClaimForms(TrialContext trialContext,Action<Form> action) {
			Show(trialContext,new FormClaimForms(),form => {
				SelectRows(form,"gridCustom",x => ((ClaimForm)x).ClaimFormNum==trialContext.Keys["claimform"]);
				action(form);
			});
		}

		///<summary>The program writes all fields of a form anew, so an action before this one may have replaced the old field on the direct side only: then the one that says the same.
		///The old rows of a table are numbered from ...01, and those of claimform come right before those of claimformitem.</summary>
		private static ClaimFormItem GetOldField(TrialContext trialContext) {
			ClaimFormItem? claimFormItem=OpenPmsDentalBusiness.Crud.ClaimFormItemCrud.SelectOne(trialContext.Keys["claimformitem"]);
			if(claimFormItem!=null) {
				return claimFormItem;
			}
			bool hasNoName=trialContext.Kind.EndsWith("-"+nameof(ClaimFormItem.FieldName),StringComparison.Ordinal);
			return OpenPmsDentalBusiness.Crud.ClaimFormItemCrud.SelectMany("SELECT * FROM claimformitem WHERE ClaimFormNum="+POut.Long(trialContext.Keys["claimformitem"]/100*100-99)+" "
				+"AND COALESCE(FormatString,'')='' ORDER BY ClaimFormItemNum").First(x => (x.FieldName=="")==hasNoName);
		}

		private static void EditClaimForm(TrialContext trialContext,Action<Form> action) {
			trialContext.Windows[nameof(FormClaimFormEdit)]=action;
			InClaimForms(trialContext,form => {
				int row=Get<GridOD>(form,"gridCustom").GetSelectedIndex();
				if(row==-1) {
					trialContext.Say("Not in the list","");
					return;
				}
				Press(form,"gridCustom_CellDoubleClick",form,Click(0,row));
			});
		}

		private static void EditClearinghouse(TrialContext trialContext,Action<Form> action) {
			trialContext.Windows[nameof(FormClearinghouseEdit)]=action;
			trialContext.Say("Opened",FormClearinghouses.ShowEditForHq(trialContext.Keys["clearinghouse"],0));
		}

		private static void SaveBlueBook(TrialContext trialContext,AllowedFeeSchedsAutomate? allowedFeeSchedsAutomate,Action<Form> action) {
			Show(trialContext,new FormInsBlueBookRules(),form => {
				if(allowedFeeSchedsAutomate!=null) {
					Get<OpenPmsDental.UI.ListBox>(form,"listBlueBookFeature").SetSelectedEnum(allowedFeeSchedsAutomate.Value);
				}
				action(form);
				Press(form,"ButSave_Click");
			});
		}

		private static void InPending(TrialContext trialContext,Action<Form> action) {
			trialContext.Windows["FrmInsPendingReview"]=action;
			new FrmInsPendingReview(trialContext.Keys["inspending"]).ShowDialog();
		}

		///<summary>Module Preferences, Family, Insurance: the box is clicked, and its question answered with Yes. The preference itself is saved with the window.</summary>
		private static void ClickPreference(string check,bool isChecked) {
			using UserControlFamilyInsurance userControlFamilyInsurance=new UserControlFamilyInsurance();
			userControlFamilyInsurance.FillFamilyInsurance();
			Get<OpenPmsDental.UI.CheckBox>(userControlFamilyInsurance,check).Checked=isChecked;
			Press(userControlFamilyInsurance,check+"_Click");
		}
		#endregion What staff do
	}
}
