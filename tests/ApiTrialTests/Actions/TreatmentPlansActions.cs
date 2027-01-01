// The treatment plans area (docs/specs/api-treatment-plans.md; port note MA-ROUTE-TP): the active, inactive and saved plans with their procedures, rows and priorities, the notes, two people on one
// plan, and the old rows. Signing is TreatmentPlansSigningActions, Database Maintenance TreatmentPlansMaintenanceActions.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using UnitTestsCore;
using static ApiTrialTests.WindowParts;

namespace ApiTrialTests.Actions {
	public static class TreatmentPlansActions {
		private const string FILLING="D2392";
		private const string CROWN="D2740";
		///<summary>What the module asks. An active or inactive plan asks nothing more.</summary>
		private const EnumPermType MODULE=EnumPermType.TPModule;
		private const EnumPermType EDIT=EnumPermType.TreatPlanEdit;
		///<summary>The date of an older saved plan, in days before today: longer ago than the front desk with its limit in days may change.</summary>
		private const int DAYS_OLD=30;

		public static readonly TrialAction[] Actions=new[] {
			#region The plans are put in step
			new TrialAction("A patient with planned procedures gets an active plan",ArrangeProcedures,Audit) { Permission=MODULE },
			new TrialAction("A procedure that is on no plan goes to Unassigned",x => {
				ArrangeActive(x);
				SetStatus(x,"second",ProcStat.TPi);
				DataCore.NonQ("DELETE FROM treatplanattach WHERE ProcNum="+POut.Long(x.Keys["second"]));
			},Audit) { Permission=MODULE },
			new TrialAction("An inactive planned procedure gets an appointment and goes to the active plan",x => {
				ArrangeInactive(x);
				Patient patient=Patients.GetPat(x.Keys["patient"]);
				x.Keys["appointment"]=AppointmentT.CreateAppointment(patient.PatNum,DateTime.Today.AddDays(8).AddHours(9),Rows.GetOperatory().OperatoryNum,patient.PriProv,clinicNum:Rows.CLINIC).AptNum;
				Procedures.UpdateAptNums(new List<long> { x.Keys["second"] },x.Keys["appointment"],false);
			},Audit) { Permission=MODULE },
			new TrialAction("The plan of a patient with a discount plan gets its discounts",x => {
				ArrangeDiscountPlan(x);
				DataCore.NonQ("UPDATE procedurelog SET DiscountPlanAmt=0 WHERE PatNum="+POut.Long(x.Keys["patient"]));
			},x => x.Say("Not in step",TreatPlans.AuditPlans(x.Keys["patient"],TreatPlanType.Discount))) { Permission=MODULE },
			new TrialAction("A patient gets a discount plan and the plans follow",ArrangeDiscountPlan,x => TreatPlans.UpdateTreatmentPlanType(Patients.GetPat(x.Keys["patient"]))) { Permission=MODULE },
			new TrialAction("A lab fee is on no plan, its procedure on an inactive one",x => {
				ArrangeInactive(x);
				Procedure procedureLab=ProcedureT.CreateProcedure(Patients.GetPat(x.Keys["patient"]),CROWN,ProcStat.TPi,"",90,procNumLab:x.Keys["second"]);
				x.Keys["lab"]=procedureLab.ProcNum;
			},Audit) { Permission=MODULE },
			#endregion The plans are put in step

			#region An active or inactive plan
			new TrialAction("A new inactive plan is made with one procedure",ArrangeActive,x => {
				InPlan(x,form => {
					Type(form,"textHeading","Only the filling");
					Type(form,"textNote","The crown can wait.\r\nAsk again in spring.");
					Move(form,"gridAll","butLeft_Click",x.Keys["second"]);
					Press(form,"butSave_Click");
				},MakeNewPlan(x));
			}) { Permission=MODULE },
			new TrialAction("A new plan is made and is the active one at once",ArrangeActive,x => {
				InPlan(x,form => {
					Move(form,"gridAll","butLeft_Click",x.Keys["second"]);
					Press(form,"butMakeActive_Click");
					Press(form,"butSave_Click");
				},MakeNewPlan(x));
			}) { Permission=MODULE },
			new TrialAction("A new plan is not saved",ArrangeActive,x => {
				InPlan(x,form => {
					Type(form,"textHeading","");
					Press(form,"butSave_Click");
				},MakeNewPlan(x));
			}) { Permission=MODULE,ChangesNothing="a plan without a heading is refused by the window" },
			new TrialAction("The heading, the note and the type of the active plan are changed",ArrangeActive,x => InPlan(x,form => {
				Type(form,"textHeading","Crown and filling");
				Type(form,"textNote","Good for 90 days.\r\n\"Ask\" about the shade & the colour.");
				Get<OpenPmsDental.UI.ComboBox>(form,"comboPlanType").SelectedIndex=(int)TreatPlanType.Discount;
				Press(form,"butSave_Click");
			})) { Permission=MODULE },
			new TrialAction("A procedure is taken off the active plan",ArrangeActive,x => {
				InPlan(x,form => {
					Move(form,"gridTP","butRight_Click",x.Keys["second"]);
					Press(form,"butSave_Click");
				});
			}) { Permission=MODULE },
			new TrialAction("A scheduled procedure cannot be taken off the active plan",x => {
				ArrangeActive(x);
				Patient patient=Patients.GetPat(x.Keys["patient"]);
				x.Keys["appointment"]=AppointmentT.CreateAppointment(patient.PatNum,DateTime.Today.AddDays(8).AddHours(9),Rows.GetOperatory().OperatoryNum,patient.PriProv,clinicNum:Rows.CLINIC).AptNum;
				Procedures.UpdateAptNums(new List<long> { x.Keys["second"] },x.Keys["appointment"],false);
			},x => InPlan(x,form => {
				Get<GridOD>(form,"gridTP").SetAll(true);
				Press(form,"butRight_Click");
				Press(form,"butSave_Click");
			})) { Permission=MODULE },
			new TrialAction("A procedure is put on an inactive plan beside the active one",ArrangeInactive,x => InPlan(x,form => {
				Move(form,"gridAll","butLeft_Click",x.Keys["procedurelog"]);
				Press(form,"butSave_Click");
			},GetPlan(x,"inactive"))) { Permission=MODULE },
			new TrialAction("An inactive plan is made the active one",ArrangeInactive,MakeActive) { Permission=MODULE },
			new TrialAction("The Unassigned procedures become the active plan",x => {
				ArrangeProcedures(x);
				SetStatus(x,"procedurelog",ProcStat.TPi);
				SetStatus(x,"second",ProcStat.TPi);
				TreatPlans.AuditPlans(x.Keys["patient"],TreatPlanType.Insurance);
				x.Keys["inactive"]=TreatPlans.GetUnassigned(x.Keys["patient"]).TreatPlanNum;
			},MakeActive) { Permission=MODULE },
			new TrialAction("An inactive plan is made the active one while a visit of its treatment is complete",x => {
				ArrangeInactive(x);
				Patient patient=Patients.GetPat(x.Keys["patient"]);
				Procedure procedureDone=ProcedureT.CreateProcedure(patient,CROWN,ProcStat.C,"3",300);
				x.Keys["done"]=procedureDone.ProcNum;
				ProcMultiVisits.CreateGroup(new List<Procedure> { Procedures.GetOneProc(x.Keys["procedurelog"],true),procedureDone });
				TreatPlanAttaches.Insert(new TreatPlanAttach { TreatPlanNum=x.Keys["treatplan"],ProcNum=procedureDone.ProcNum });//completed since the plans were last put in step
			},MakeActive) { Permission=MODULE },
			new TrialAction("An inactive plan is deleted",ArrangeInactive,x => {
				InPlan(x,form => Press(form,"butDelete_Click"),GetPlan(x,"inactive"));
			}) { Permission=MODULE },
			new TrialAction("The active plan cannot be deleted",ArrangeActive,x => InPlan(x,form => Press(form,"butDelete_Click"))) {
				Permission=MODULE,ChangesNothing="Delete is off for the active plan" },
			new TrialAction("The note of the active plan is written in the module",ArrangeActive,x => x.Say("Not written",TreatPlans.UpdateNote(x.Keys["treatplan"],"Starts in spring.\r\nCalls back."))) {
				Permission=MODULE },
			#endregion An active or inactive plan

			#region Priorities
			new TrialAction("The procedures of the active plan get a priority",ArrangeActive,x => SetPriority(x,"treatplan",GetPriority(1),"procedurelog","second")) { Permission=MODULE },
			new TrialAction("The priority of a procedure is taken away",x => {
				ArrangeActive(x);
				TreatPlans.SetPriorityForProcs(GetPlan(x),GetPriority(1),new List<long> { x.Keys["procedurelog"],x.Keys["second"] },1);
				TreatPlans.AuditPlans(x.Keys["patient"],TreatPlanType.Insurance);
			},x => SetPriority(x,"treatplan",0,"procedurelog")) { Permission=MODULE },
			new TrialAction("A procedure of an inactive plan gets a priority",ArrangeInactive,x => SetPriority(x,"inactive",GetPriority(1),"second")) { Permission=MODULE },
			new TrialAction("The rows of a saved plan get a priority",x => ArrangeSaved(x,0),x => SetPriority(x,"treatplan",GetPriority(0),"procedurelog","second")) {
				Permission=EDIT,ChangeBack=x => DataCore.NonQ("UPDATE proctp SET Priority=0 WHERE TreatPlanNum="+POut.Long(x.Keys["treatplan"])) },
			new TrialAction("The rows of an older saved plan get a priority",x => ArrangeSaved(x,DAYS_OLD),x => SetPriority(x,"treatplan",GetPriority(0),"procedurelog")) {
				Permission=EDIT,DaysAgo=DAYS_OLD,ChangeBack=x => DataCore.NonQ("UPDATE proctp SET Priority=0 WHERE TreatPlanNum="+POut.Long(x.Keys["treatplan"])) },
			new TrialAction("One procedure gets a priority on two plans in the Chart",x => {
				ArrangeInactive(x);
				TreatPlanAttaches.Insert(new TreatPlanAttach { TreatPlanNum=x.Keys["inactive"],ProcNum=x.Keys["procedurelog"] });
			},x => {
				List<TreatPlanAttach> listTreatPlanAttaches=TreatPlanAttaches.GetAllForPatNum(x.Keys["patient"]).FindAll(y => y.ProcNum==x.Keys["procedurelog"]);
				listTreatPlanAttaches.ForEach(y => y.Priority=GetPriority(1));
				TreatPlanAttaches.UpdatePriorities(listTreatPlanAttaches,x.Keys["patient"]);
				Audit(x);
			}) { Permission=EnumPermType.ChartModule },
			#endregion Priorities

			#region Save TP
			new TrialAction("The active plan is saved",ArrangeActive,x => InModule(x,"treatplan",controlTreat => Press(controlTreat,"ToolBarMainCreate_Click"))) { Permission=MODULE },
			new TrialAction("One procedure of the active plan is saved with its priority and discount",x => {
				ArrangeActive(x);
				TreatPlans.SetPriorityForProcs(GetPlan(x),GetPriority(1),new List<long> { x.Keys["second"] },1);
				DataCore.NonQ("UPDATE procedurelog SET Discount=61.725,ProcFee=1234.56 WHERE ProcNum="+POut.Long(x.Keys["second"]));//a half cent
				TreatPlans.AuditPlans(x.Keys["patient"],TreatPlanType.Insurance);
			},x => InModule(x,"treatplan",controlTreat => {
				SelectRows(controlTreat,x.Keys["second"]);
				Press(controlTreat,"ToolBarMainCreate_Click");
			})) { Permission=MODULE },
			new TrialAction("The plan of an insured patient is saved, with a responsible party",x => {
				ArrangeActive(x);
				Patient patient=Patients.GetPat(x.Keys["patient"]);
				InsuranceT.AddInsurance(patient,"Example Carrier");
				x.Keys["responsible"]=Rows.NewPatient(fName:"Jamie").PatNum;
				DataCore.NonQ("UPDATE patient SET ResponsParty="+POut.Long(x.Keys["responsible"])+" WHERE PatNum="+POut.Long(patient.PatNum));
			},x => InModule(x,"treatplan",controlTreat => Press(controlTreat,"ToolBarMainCreate_Click"))) { Permission=MODULE },
			new TrialAction("The plan of a patient with a discount plan is saved",x => {
				ArrangeDiscountPlan(x);
				TreatPlans.UpdateTreatmentPlanType(Patients.GetPat(x.Keys["patient"]));
				TreatPlans.AuditPlans(x.Keys["patient"],TreatPlanType.Discount);
			},x => InModule(x,"treatplan",controlTreat => Press(controlTreat,"ToolBarMainCreate_Click"))) { Permission=MODULE },
			new TrialAction("An inactive plan is saved under a name that is typed",x => {
				ArrangeInactive(x);
				PrefT.UpdateBool(PrefName.TreatPlanPromptSave,true);
			},x => {
				x.Windows[nameof(InputBox)]=form => {
					Get<List<System.Windows.Controls.UserControl>>(form,"ListControls").OfType<WpfControls.UI.TextBox>().Single().Text="The filling alone ";
					Press(form,"butOK_Click");
				};
				InModule(x,"inactive",controlTreat => Press(controlTreat,"ToolBarMainCreate_Click"));
			}) { Permission=MODULE },
			new TrialAction("The active plan is saved a second time and the name gets a number",x => {
				ArrangeActive(x);
				PrefT.UpdateBool(PrefName.TreatPlanPromptSave,true);
				TreatPlanT.CreateTreatPlan(x.Keys["patient"],GetPlan(x).Heading,GetProcedures(x),TreatPlanStatus.Saved);
			},x => {
				x.Windows[nameof(InputBox)]=form => Press(form,"butOK_Click");
				InModule(x,"treatplan",controlTreat => Press(controlTreat,"ToolBarMainCreate_Click"));
			}) { Permission=MODULE },
			new TrialAction("A saved plan cannot be saved again",x => ArrangeSaved(x,0),x => InModule(x,"treatplan",controlTreat => Press(controlTreat,"ToolBarMainCreate_Click"))) { Permission=MODULE },
			new TrialAction("The active plan is saved after its note and type were changed elsewhere",ArrangeActive,x => InModuleKept(x,controlTreat => Press(controlTreat,"ToolBarMainCreate_Click"))) {
				Permission=MODULE,Read=x => KeepModule(x,"treatplan"),
				Between=x => DataCore.NonQ("UPDATE treatplan SET Note='Changed at the other desk',TPType=1 WHERE TreatPlanNum="+POut.Long(x.Keys["treatplan"])) },
			#endregion Save TP

			#region A saved plan
			new TrialAction("The heading, the date and the note of a saved plan are changed",x => ArrangeSaved(x,DAYS_OLD),x => InSavedPlan(x,form => {
				Type(form,"textHeading","Option A");
				Type(form,"textDateTP",DateTime.Today.AddDays(-DAYS_OLD+1).ToShortDateString());
				Type(form,"textNote","Good for 90 days.\r\nThe lab's price may change.");
				Press(form,"butSave_Click");
			})) { Permission=EDIT,DaysAgo=DAYS_OLD,ChangeBack=x => DataCore.NonQ("UPDATE treatplan SET Heading='Saved plan',Note='',DateTP=CURDATE()-INTERVAL "+DAYS_OLD+" DAY WHERE TreatPlanNum="
				+POut.Long(x.Keys["treatplan"])) },
			new TrialAction("The note of a saved plan is written in the module",x => ArrangeSaved(x,DAYS_OLD),x => x.Say("Not written",TreatPlans.UpdateNote(x.Keys["treatplan"],"Written later."))) {
				Permission=EDIT,DaysAgo=DAYS_OLD,ChangeBack=x => DataCore.NonQ("UPDATE treatplan SET Note='' WHERE TreatPlanNum="+POut.Long(x.Keys["treatplan"])) },
			new TrialAction("Another user is made the presenter of a saved plan",x => ArrangeSaved(x,0),x => InSavedPlan(x,form => {
				PickPresenter(x,form,frm => {
					Get<WpfControls.UI.ListBox>(frm,"listUser").SelectedIndex=Get<List<Userod>>(frm,"ListUserodsFiltered").FindIndex(y => y.UserName==TrialUser.Administrator);
					Press(frm,"butOK_Click");
				});
				Press(form,"butSave_Click");
			})) { Permission=EnumPermType.TreatPlanPresenterEdit,ChangeBack=x => DataCore.NonQ("UPDATE treatplan SET UserNumPresenter="+POut.Long(x.Keys["presenter"])
				+" WHERE TreatPlanNum="+POut.Long(x.Keys["treatplan"])) },
			new TrialAction("A saved plan has no presenter any more",x => ArrangeSaved(x,0),x => InSavedPlan(x,form => {
				PickPresenter(x,form,frm => Press(frm,"butNone_Click"));
				Press(form,"butSave_Click");
			})) { Permission=EnumPermType.TreatPlanPresenterEdit,ChangeBack=x => DataCore.NonQ("UPDATE treatplan SET UserNumPresenter="+POut.Long(x.Keys["presenter"])
				+" WHERE TreatPlanNum="+POut.Long(x.Keys["treatplan"])) },
			new TrialAction("The responsible party and the document are taken off a saved plan",x => {
				ArrangeSaved(x,0);
				PrefT.UpdateBool(PrefName.EasyHidePublicHealth,false);
				x.Keys["responsible"]=Rows.NewPatient(fName:"Jamie").PatNum;
				DataCore.NonQ("UPDATE treatplan SET DocNum=6999999,ResponsParty="+POut.Long(x.Keys["responsible"])+" WHERE TreatPlanNum="+POut.Long(x.Keys["treatplan"]));//its document is gone
			},x => InSavedPlan(x,form => {
				Press(form,"butClearResponsParty_Click");
				Press(form,"butDocumentDetach_Click");
				Press(form,"butSave_Click");
			})) { Permission=EDIT,ChangeBack=x => DataCore.NonQ("UPDATE treatplan SET DocNum=6999999,ResponsParty="+POut.Long(x.Keys["responsible"])+" WHERE TreatPlanNum="+POut.Long(x.Keys["treatplan"])) },
			new TrialAction("Save is pressed on a saved plan and nothing was changed",x => ArrangeSaved(x,0),x => InSavedPlan(x,form => Press(form,"butSave_Click"))) { Permission=EDIT },
			new TrialAction("A saved plan is deleted",x => {
				ArrangeSaved(x,DAYS_OLD);
				x.Kept["treatplan"]=GetPlan(x);
				x.Kept["proctp"]=ProcTPs.RefreshForTP(x.Keys["treatplan"]);
			},x => InSavedPlan(x,form => Press(form,"butDelete_Click"))) { Permission=EDIT,DaysAgo=DAYS_OLD,ChangeBack=x => {
				OpenPmsDentalBusiness.Crud.TreatPlanCrud.Insert((TreatPlan)x.Kept["treatplan"],true);
				((List<ProcTP>)x.Kept["proctp"]).ForEach(y => OpenPmsDentalBusiness.Crud.ProcTPCrud.Insert(y,true));
			} },
			new TrialAction("A row of a saved plan is changed",x => ArrangeSaved(x,0),x => InRow(x,form => {
				Type(form,"textDescript","Crown, porcelain \"white\"");
				Type(form,"textPriInsAmt","600.5");
				Type(form,"textSecInsAmt","0");
				Type(form,"textDiscount","12.34");
				Type(form,"textPatAmt","587.16");
				Type(form,"textFeeAllowed","");
				Type(form,"textPrognosis","Good");
				Get<OpenPmsDental.UI.ComboBox>(form,"comboPriority").SetSelectedDefNum(GetPriority(1));
				Press(form,"butSave_Click");
			})) { Permission=EDIT,ChangeBack=ChangeBackRow },
			new TrialAction("The fee of a row of a saved plan is changed",x => ArrangeSaved(x,0),x => InRow(x,form => {
				Type(form,"textFeeAmt","1150.25");
				Press(form,"butSave_Click");
			})) { Permission=EnumPermType.ProcTPEditFee,ChangeBack=ChangeBackRow },
			new TrialAction("A row of an older saved plan is changed",x => ArrangeSaved(x,DAYS_OLD),x => InRow(x,form => {
				Type(form,"textDescript","Crown, zirconia");
				Press(form,"butSave_Click");
			})) { Permission=EDIT,DaysAgo=DAYS_OLD,ChangeBack=ChangeBackRow },
			new TrialAction("A row of a saved plan is deleted",x => {
				ArrangeSaved(x,DAYS_OLD);
				x.Kept["proctp"]=GetRow(x);
			},x => InRow(x,form => Press(form,"butDelete_Click"))) { Permission=EDIT,DaysAgo=DAYS_OLD,ChangeBack=x => OpenPmsDentalBusiness.Crud.ProcTPCrud.Insert((ProcTP)x.Kept["proctp"],true) },
			#endregion A saved plan

			#region Two people on one plan
			new TrialAction("The note of the active plan is changed at two desks",ArrangeActive,x => SaveKept(x,form => Type(form,"textNote","Written at this desk."))) {
				Permission=MODULE,Read=KeepPlan,
				Between=x => DataCore.NonQ("UPDATE treatplan SET Note='Written at the other desk' WHERE TreatPlanNum="+POut.Long(x.Keys["treatplan"])) },
			new TrialAction("The note of the active plan is changed at one desk and its heading at another",ArrangeActive,x => SaveKept(x,form => Type(form,"textNote","Written at this desk."))) {
				Permission=MODULE,Read=KeepPlan,
				Between=x => DataCore.NonQ("UPDATE treatplan SET Heading='Named at the other desk' WHERE TreatPlanNum="+POut.Long(x.Keys["treatplan"])) },
			new TrialAction("The heading of a saved plan is changed at two desks",x => ArrangeSaved(x,0),x => SaveKept(x,form => Type(form,"textHeading","Option A"))) {
				Permission=EDIT,Read=KeepPlan,Between=x => DataCore.NonQ("UPDATE treatplan SET Heading='Option B' WHERE TreatPlanNum="+POut.Long(x.Keys["treatplan"])) },
			new TrialAction("A saved plan is changed that was deleted at another desk",x => ArrangeSaved(x,0),x => SaveKept(x,form => Type(form,"textHeading","Option A"))) {
				Permission=EDIT,ChangesNothing="the plan is gone, which both say",Read=KeepPlan,Between=x => {
					DataCore.NonQ("DELETE FROM proctp WHERE TreatPlanNum="+POut.Long(x.Keys["treatplan"]));
					DataCore.NonQ("DELETE FROM treatplan WHERE TreatPlanNum="+POut.Long(x.Keys["treatplan"]));
				} },
			new TrialAction("The amount of a row is changed at two desks",x => ArrangeSaved(x,0),x => SaveKept(x,form => Type(form,"textPatAmt","500"))) {
				Permission=EDIT,Read=x => {
					ProcTP procTP=GetRow(x);
					Keep(x,new FormProcTPEdit(procTP,GetPlan(x).DateTP,false));
				},Between=x => DataCore.NonQ("UPDATE proctp SET PatAmt=450 WHERE ProcTPNum="+POut.Long(x.Keys["proctp"])) },
			new TrialAction("An inactive plan is deleted that was made active at another desk",ArrangeInactive,x => {
				using Form form=(Form)x.Kept["window"];
				Press(form,"butDelete_Click");
				x.Say("Closed with",form.DialogResult);
			}) { Permission=MODULE,Read=x => Keep(x,new FormTreatPlanCurEdit { TreatPlanCur=GetPlan(x,"inactive") }),Between=x => {
				DataCore.NonQ("UPDATE treatplan SET TPStatus=2 WHERE TreatPlanNum="+POut.Long(x.Keys["treatplan"]));
				DataCore.NonQ("UPDATE treatplan SET TPStatus=1 WHERE TreatPlanNum="+POut.Long(x.Keys["inactive"]));
			} },
			#endregion Two people on one plan

			#region The usual note
			new TrialAction("The usual note is changed, and on the plans that have it",ArrangeDefaultNote,x => ChangeDefaultNote(x,DialogResult.Yes)) { User=TrialUser.Administrator,Permission=EnumPermType.Setup },
			new TrialAction("The usual note is changed and the plans keep theirs",ArrangeDefaultNote,x => ChangeDefaultNote(x,DialogResult.No)) { User=TrialUser.Administrator,Permission=EnumPermType.Setup },
			#endregion The usual note

			#region Old rows
			new TrialAction("The heading of an old plan is changed",x => {
				x.Kept["treatplan"]=GetPlan(x);
				x.Keys["patient"]=GetPlan(x).PatNum;
			},x => {
				TreatPlan treatPlan=GetPlan(x);
				void ChangeHeading(Form form) {
					Type(form,"textHeading","Heading of "+x.Kind);
					Press(form,"butSave_Click");
				}
				if(treatPlan.TPStatus==TreatPlanStatus.Saved) {
					InSavedPlan(x,ChangeHeading);
				}
				else {
					InPlan(x,ChangeHeading);
				}
			}) { Permission=MODULE,KindsOf="treatplan",ChangeBack=x => TreatPlans.Update((TreatPlan)x.Kept["treatplan"],GetPlan(x)) },
			new TrialAction("The patient of an old link of a plan is opened with a new planned procedure",x => {
				ArrangeOldLink(x.Keys["treatplanattach"]);
				x.Keys["patient"]=PIn.Long(DataCore.GetScalar("SELECT COALESCE(NULLIF(procedurelog.PatNum,0),treatplan.PatNum) FROM treatplanattach "
					+"LEFT JOIN procedurelog ON procedurelog.ProcNum=treatplanattach.ProcNum LEFT JOIN treatplan ON treatplan.TreatPlanNum=treatplanattach.TreatPlanNum "
					+"WHERE treatplanattach.TreatPlanAttachNum="+POut.Long(x.Keys["treatplanattach"])));
				ProcedureT.CreateProcedure(Patients.GetPat(x.Keys["patient"]),CROWN,ProcStat.TP,"30",1200);
			},Audit) { Permission=MODULE,KindsOf="treatplanattach" },
			new TrialAction("The prognosis of an old row of a saved plan is changed",x => { },x => InRow(x,form => {
				Type(form,"textPrognosis","Good, "+x.Kind);
				Press(form,"butSave_Click");
			})) { KindsOf="proctp",RowsLeftOut={ { 7001801,"no plan shows a row whose plan is gone" },{ 7001802,"no plan shows a row of plan number 0" } } },
			new TrialAction("An old declined plan cannot be signed",x => {
				ArrangePreferences();
				x.Keys["treatplan"]=PIn.Long(DataCore.GetScalar("SELECT TreatPlanNum FROM treatplandecline WHERE TreatPlanDeclineNum="+POut.Long(x.Keys["treatplandecline"])));
				x.Keys["patient"]=GetPlan(x).PatNum;
			},x => InModule(x,"treatplan",controlTreat => Press(controlTreat,"ToolBarMainSign_Click"))) {
				Permission=MODULE,KindsOf="treatplandecline",RowsLeftOut={ { 7001801,"the declined plan is gone" } } },
			#endregion Old rows
		};

		public static readonly TrialRace[] Races=new[] {
			new TrialRace("Two computers open a patient who has no active plan",ArrangeProcedures,Audit,Audit,x => {
				List<TreatPlan> listTreatPlans=TreatPlans.GetAllForPat(x.Keys["patient"]);
				x.Say("Active plans",listTreatPlans.Count(y => y.TPStatus==TreatPlanStatus.Active));
				x.Say("Plans",listTreatPlans.Count);
				x.Say("Procedures on plans",TreatPlanAttaches.GetAllForTPs(listTreatPlans.Select(y => y.TreatPlanNum).ToList()).Count);
			}) { Permission=MODULE },
			new TrialRace("Two write one saved plan, the heading and a row",x => ArrangeSaved(x,0),x => InSavedPlan(x,form => {
				Type(form,"textHeading","Option A");
				Press(form,"butSave_Click");
			}),x => InRow(x,form => {
				Type(form,"textPrognosis","Fair");
				Press(form,"butSave_Click");
			}),x => {
				x.Say("Heading",GetPlan(x).Heading);
				x.Say("Prognosis",GetRow(x).Prognosis);
			}),
			new TrialRace("One saves the active plan while another gives it priorities",ArrangeActive,x => InModule(x,"treatplan",controlTreat => Press(controlTreat,"ToolBarMainCreate_Click")),
				x => SetPriority(x,"treatplan",GetPriority(0),"procedurelog","second"),x => {
					x.Say("Priorities",string.Join(",",TreatPlanAttaches.GetAllForTreatPlan(x.Keys["treatplan"]).Select(y => y.Priority).OrderBy(y => y)));
					x.Say("Saved plans",TreatPlans.Refresh(x.Keys["patient"]).Count(y => y.TPStatus==TreatPlanStatus.Saved));
				}) { Permission=MODULE },
		};

		#region Rows
		///<summary>What the actions of this area go by, as a new practice has it: an action before may have changed one.</summary>
		internal static void ArrangePreferences() {
			PrefT.UpdateBool(PrefName.TreatPlanPromptSave,false);
			PrefT.UpdateBool(PrefName.TreatPlanSaveSignedToPdf,false);
			PrefT.UpdateLong(PrefName.SheetsDefaultTreatmentPlan,0);//the built-in sheet
		}

		///<summary>A crown and a filling, planned and on no plan yet.</summary>
		private static void ArrangeProcedures(TrialContext trialContext) {
			ArrangePreferences();
			Patient patient=Rows.NewPatient();
			trialContext.Keys["patient"]=patient.PatNum;
			trialContext.Keys["procedurelog"]=ProcedureT.CreateProcedure(patient,CROWN,ProcStat.TP,"3",1200,clinicNum:Rows.CLINIC).ProcNum;
			trialContext.Keys["second"]=ProcedureT.CreateProcedure(patient,FILLING,ProcStat.TP,"14",200,surf:"MO",clinicNum:Rows.CLINIC).ProcNum;
		}

		///<summary>The links of tools/ApiTrial/old-rows.sql. The first plan that is put right in a run takes the wrong ones of every patient with it, so each is there again for its own turn.</summary>
		private static void ArrangeOldLink(long treatPlanAttachNum) {
			string values=treatPlanAttachNum switch {
				7000401 => "7000401,7000401",
				7001201 => "7001201,7001201",
				7001202 => "7001201,7001201",
				7001803 => "7001801,7001803",
				7001804 => "7001801,7999999",
				7001805 => "7999999,7001801",
				_ => throw new InvalidOperationException("An old link that this action does not know: "+treatPlanAttachNum),
			};
			DataCore.NonQ("INSERT IGNORE INTO treatplanattach (TreatPlanAttachNum,TreatPlanNum,ProcNum,Priority) VALUES ("+POut.Long(treatPlanAttachNum)+","+values+",0)");
		}

		///<summary>Both on the active plan.</summary>
		internal static void ArrangeActive(TrialContext trialContext) {
			ArrangeProcedures(trialContext);
			TreatPlans.AuditPlans(trialContext.Keys["patient"],TreatPlanType.Insurance);
			trialContext.Keys["treatplan"]=TreatPlans.GetActiveForPat(trialContext.Keys["patient"]).TreatPlanNum;
		}

		///<summary>The crown on the active plan, the filling on an inactive one.</summary>
		internal static void ArrangeInactive(TrialContext trialContext) {
			ArrangeActive(trialContext);
			SetStatus(trialContext,"second",ProcStat.TPi);
			DataCore.NonQ("DELETE FROM treatplanattach WHERE ProcNum="+POut.Long(trialContext.Keys["second"]));
			trialContext.Keys["inactive"]=TreatPlanT.CreateTreatPlan(trialContext.Keys["patient"],TreatPlans.GetHeading(TreatPlans.HEADING_INACTIVE),
				new List<Procedure> { Procedures.GetOneProc(trialContext.Keys["second"],false) },TreatPlanStatus.Inactive).TreatPlanNum;
		}

		///<summary>A plan saved some days ago, with two rows; presented by who is signed in.</summary>
		internal static void ArrangeSaved(TrialContext trialContext,int daysAgo) {
			ArrangeActive(trialContext);
			TreatPlan treatPlan=TreatPlanT.CreateTreatPlan(trialContext.Keys["patient"],"Saved plan",GetProcedures(trialContext),TreatPlanStatus.Saved,note:"");
			TreatPlan treatPlanOld=treatPlan.Copy();
			treatPlan.DateTP=DateTime.Today.AddDays(-daysAgo);
			treatPlan.UserNumPresenter=Security.CurUser.UserNum;
			TreatPlans.Update(treatPlan,treatPlanOld);
			trialContext.Keys["treatplan"]=treatPlan.TreatPlanNum;
			trialContext.Keys["presenter"]=treatPlan.UserNumPresenter;
			trialContext.Keys["proctp"]=ProcTPs.RefreshForTP(treatPlan.TreatPlanNum)[0].ProcTPNum;
		}

		///<summary>The patient has the discount plan since today; the plans are still of insurance.</summary>
		private static void ArrangeDiscountPlan(TrialContext trialContext) {
			ArrangeActive(trialContext);
			long feeSchedNum=FeeSchedT.CreateFeeSched(FeeScheduleType.Normal,"Discount plan of the trial",isGlobal:true);
			FeeT.CreateFee(feeSchedNum,ProcedureCodes.GetCodeNum(CROWN),900);
			FeeT.CreateFee(feeSchedNum,ProcedureCodes.GetCodeNum(FILLING),150.5);
			long discountPlanNum=DiscountPlanT.CreateDiscountPlan("Example discount plan",feeSchedNum:feeSchedNum,annualMax:320).DiscountPlanNum;//less than both together
			DiscountPlanSubT.CreateDiscountPlanSub(trialContext.Keys["patient"],discountPlanNum,DateTime.Today.AddYears(-1),DateTime.Today.AddYears(1));
		}

		private static void ArrangeDefaultNote(TrialContext trialContext) {
			PrefT.UpdateString(PrefName.TreatmentPlanNote,"The usual note of the trial.\r\nGood for 90 days.");
			ArrangeInactive(trialContext);
			DataCore.NonQ("UPDATE treatplan SET Note='A note of its own' WHERE TreatPlanNum="+POut.Long(trialContext.Keys["inactive"]));
		}

		private static void SetStatus(TrialContext trialContext,string key,ProcStat procStat) {
			DataCore.NonQ("UPDATE procedurelog SET ProcStatus="+POut.Int((int)procStat)+" WHERE ProcNum="+POut.Long(trialContext.Keys[key]));
		}

		private static void ChangeBackRow(TrialContext trialContext) {
			DataCore.NonQ("UPDATE proctp SET Descript='Crown',FeeAmt=1200,PriInsAmt=80,SecInsAmt=20,Discount=0,PatAmt=15.75,FeeAllowed=80,Prognosis='Prognosis Text',Priority=0 WHERE ProcTPNum="
				+POut.Long(trialContext.Keys["proctp"]));
		}

		internal static TreatPlan GetPlan(TrialContext trialContext,string key="treatplan") {
			return TreatPlans.GetOne(trialContext.Keys[key]);
		}

		private static ProcTP GetRow(TrialContext trialContext) {
			return OpenPmsDentalBusiness.Crud.ProcTPCrud.SelectOne(trialContext.Keys["proctp"]);
		}

		private static List<Procedure> GetProcedures(TrialContext trialContext) {
			return new List<Procedure> { Procedures.GetOneProc(trialContext.Keys["procedurelog"],false),Procedures.GetOneProc(trialContext.Keys["second"],false) };
		}

		///<summary>One of the priorities of the practice, by its place in their list.</summary>
		private static long GetPriority(int index) {
			return Defs.GetDefsForCategory(DefCat.TxPriorities,true)[index].DefNum;
		}

		///<summary>As New TP of the module.</summary>
		private static TreatPlan MakeNewPlan(TrialContext trialContext) {
			return new TreatPlan { Heading=TreatPlans.GetHeading(TreatPlans.HEADING_INACTIVE),Note=PrefC.GetString(PrefName.TreatmentPlanNote),PatNum=trialContext.Keys["patient"],
				TPStatus=TreatPlanStatus.Inactive,TPType=TreatPlanType.Insurance };
		}
		#endregion Rows

		///<summary>For an action that asks more than its module: the module puts the plans in step whenever it reads them, for whoever may open it.</summary>
		public static TrialAction WithModule(TrialAction trialAction) {
			if(trialAction.Permission!=MODULE && trialAction.Permission!=EnumPermType.ChartModule) {
				trialAction.OpenToAnybody=trialAction.OpenToAnybody.Append("synchronizeTreatPlans").ToArray();
			}
			return trialAction;
		}

		#region Clicks
		///<summary>As TreatmentPlanModules.GetModuleData, and as the Chart with its box Treatment Plans checked.</summary>
		private static void Audit(TrialContext trialContext) {
			trialContext.Say("Not in step",TreatPlans.AuditPlans(trialContext.Keys["patient"],TreatPlanType.Insurance));
		}

		///<summary>Edit Treatment Plan of an active or inactive plan; without one it is the plan of the key "treatplan". Then the module reads the plans again, which puts them in step.</summary>
		private static void InPlan(TrialContext trialContext,Action<Form> action,TreatPlan? treatPlan=null) {
			trialContext.Windows[nameof(FormTreatPlanCurEdit)]=action;
			using FormTreatPlanCurEdit formTreatPlanCurEdit=new FormTreatPlanCurEdit { TreatPlanCur=treatPlan??GetPlan(trialContext) };
			trialContext.Say("Closed with",formTreatPlanCurEdit.ShowDialog());
			Audit(trialContext);
		}

		private static void MakeActive(TrialContext trialContext) {
			InPlan(trialContext,form => {
				Press(form,"butMakeActive_Click");
				Press(form,"butSave_Click");
			},GetPlan(trialContext,"inactive"));
		}

		///<summary>Selects a procedure in one of the window's two lists and presses the arrow.</summary>
		private static void Move(Form form,string grid,string arrow,long procNum) {
			GridOD gridOD=Get<GridOD>(form,grid);
			gridOD.SetAll(false);
			gridOD.SetSelected(gridOD.ListGridRows.FindIndex(x => ((Procedure)x.Tag).ProcNum==procNum),true);
			Press(form,arrow);
		}

		///<summary>Edit Treatment Plan of a saved plan.</summary>
		internal static void InSavedPlan(TrialContext trialContext,Action<Form> action) {
			trialContext.Windows[nameof(FormTreatPlanEdit)]=action;
			using FormTreatPlanEdit formTreatPlanEdit=new FormTreatPlanEdit(GetPlan(trialContext));
			trialContext.Say("Closed with",formTreatPlanEdit.ShowDialog());
		}

		///<summary>The window of one row of a saved plan.</summary>
		internal static void InRow(TrialContext trialContext,Action<Form> action) {
			trialContext.Windows[nameof(FormProcTPEdit)]=action;
			ProcTP procTP=GetRow(trialContext);
			TreatPlan treatPlan=TreatPlans.GetOne(procTP.TreatPlanNum);
			using FormProcTPEdit formProcTPEdit=new FormProcTPEdit(procTP,treatPlan.DateTP,TreatPlanSigning.IsSigned(treatPlan));
			trialContext.Say("Closed with",formProcTPEdit.ShowDialog());
		}

		private static void PickPresenter(TrialContext trialContext,Form form,Action<Form> action) {
			trialContext.Windows[nameof(FrmUserPick)]=action;
			Press(form,"butPickPresenter_Click");
		}

		///<summary>A click in the module's list of priorities, which reads the plans again.</summary>
		private static void SetPriority(TrialContext trialContext,string key,long priority,params string[] arrayKeysProcedures) {
			TreatPlans.SetPriorityForProcs(GetPlan(trialContext,key),priority,arrayKeysProcedures.Select(x => trialContext.Keys[x]).ToList(),1);
			Audit(trialContext);
		}

		private static void ChangeDefaultNote(TrialContext trialContext,DialogResult answer) {
			trialContext.Answers["Unsaved treatment plans found with default notes"]=answer;
			trialContext.Windows[nameof(FormPreferences)]=form => {
				Type(Get<object>(form,"userControlTreatPlanGeneral"),"textTreatNote","The new usual note.\r\nGood for 60 days.");
				Press(form,"butSave_Click");
			};
			using FormPreferences formPreferences=new FormPreferences();
			trialContext.Say("Closed with",formPreferences.ShowDialog());
		}
		#endregion Clicks

		#region The module
		///<summary>The Treatment Plan module with the patient, and the plan of the key selected.</summary>
		internal static void InModule(TrialContext trialContext,string key,Action<ControlTreat> action) {
			KeepModule(trialContext,key);
			InModuleKept(trialContext,action);
		}

		private static void KeepModule(TrialContext trialContext,string key) {
			ControlTreat controlTreat=new ControlTreat();
			trialContext.Kept["module"]=controlTreat;
			controlTreat.InitializeOnStartup();
			controlTreat.InitializeLocalData();//the toolbar and the priorities
			controlTreat.ModuleSelected(trialContext.Keys["patient"],hasDefaultDate:true);//as the main window: as of today, so that the estimates are stored
			WindowParts.WaitForReads(() => Get<List<TreatPlan>?>(controlTreat,"_listTreatPlans")!=null);
			int index=Get<List<TreatPlan>>(controlTreat,"_listTreatPlans").FindIndex(x => x.TreatPlanNum==trialContext.Keys[key]);
			Get<GridOD>(controlTreat,"gridPlans").SetAll(false);
			Get<GridOD>(controlTreat,"gridPlans").SetSelected(index,true);
			Press(controlTreat,"gridPlans_CellClick",controlTreat,new ODGridClickEventArgs(0,index,MouseButtons.Left));
		}

		private static void InModuleKept(TrialContext trialContext,Action<ControlTreat> action) {
			using ControlTreat controlTreat=(ControlTreat)trialContext.Kept["module"];
			action(controlTreat);
			trialContext.Say("Plans in the list",Get<GridOD>(controlTreat,"gridPlans").ListGridRows.Count);
		}

		private static void SelectRows(ControlTreat controlTreat,params long[] arrayProcNums) {
			GridOD gridMain=Get<GridOD>(controlTreat,"gridMain");
			gridMain.SetAll(false);
			for(int i=0;i<gridMain.ListGridRows.Count;i++) {
				gridMain.SetSelected(i,gridMain.ListGridRows[i].Tag is ProcTP procTP && arrayProcNums.Contains(procTP.ProcNumOrig));
			}
		}
		#endregion The module

		#region A window that stays open
		///<summary>The window of the plan as it reads it now. It is not shown: what somebody else changes meanwhile comes between its reading and its Save.</summary>
		private static void KeepPlan(TrialContext trialContext) {
			TreatPlan treatPlan=GetPlan(trialContext);
			if(treatPlan.TPStatus==TreatPlanStatus.Saved) {
				Keep(trialContext,new FormTreatPlanEdit(treatPlan));
			}
			else {
				Keep(trialContext,new FormTreatPlanCurEdit { TreatPlanCur=treatPlan });
			}
		}

		internal static void Keep(TrialContext trialContext,Form form) {
			_=form.Handle;//its controls need one
			Press(form,form.GetType().Name+"_Load");
			trialContext.Kept["window"]=form;
		}

		private static void SaveKept(TrialContext trialContext,Action<Form> action) {
			using Form form=(Form)trialContext.Kept["window"];
			action(form);
			Press(form,"butSave_Click");
			trialContext.Say("Closed with",form.DialogResult);
		}
		#endregion A window that stays open
	}
}
