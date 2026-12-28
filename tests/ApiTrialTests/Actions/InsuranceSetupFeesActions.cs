// The insurance setup and fees area: fees, the fee tools, fee schedules with their groups and notes, and the fee schedule and type of many plans at once.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.InsuranceSetup;
using UnitTestsCore;
using static ApiTrialTests.Actions.InsuranceSetupRows;
using static ApiTrialTests.WindowParts;

namespace ApiTrialTests.Actions {
	public static class InsuranceSetupFeesActions {
		private const string PORCELAIN="D2750";

		public static readonly TrialAction[] Actions=new[] {
			#region One fee
			MakeSetup("A fee is changed in Procedure Codes",EnumPermType.FeeSchedEdit,ArrangeSchedules,x => TypeFees(x,CROWN,"975")),
			MakeSetup("A fee is entered in Procedure Codes",EnumPermType.FeeSchedEdit,ArrangeSchedules,x => TypeFees(x,PORCELAIN,"850")),
			MakeSetup("A fee is emptied in Procedure Codes",EnumPermType.FeeSchedEdit,ArrangeSchedules,x => TypeFees(x,CROWN,"")),
			MakeSetup("A fee of zero is entered in Procedure Codes",EnumPermType.FeeSchedEdit,ArrangeSchedules,x => TypeFees(x,CROWN,"0")),
			MakeSetup("The fee of one clinic is entered",EnumPermType.FeeSchedEdit,ArrangeSchedules,
				x => TypeFees(x,CROWN,"990",form => Get<ComboBoxClinicPicker>(form,"comboClinic1").ClinicNumSelected=Rows.CLINIC)),
			MakeSetup("The fee of one provider is entered",EnumPermType.FeeSchedEdit,ArrangeSchedules,x => TypeFees(x,CROWN,"995",form =>
				Get<OpenPmsDental.UI.ComboBox>(form,"comboProvider1").SelectedIndex=1)),
			MakeSetup("The fees of a group of clinics are changed",EnumPermType.FeeSchedEdit,ArrangeGroup,x => TypeFees(x,CROWN,"940",form => {
				Get<OpenPmsDental.UI.CheckBox>(form,"checkGroups1").Checked=true;
				Press(form,"checkGroups1_CheckedChanged");
				Get<OpenPmsDental.UI.ComboBox>(form,"comboFeeSchedGroup1").SetSelectedKey<FeeSchedGroup>(x.Keys["feeschedgroup"],y => y.FeeSchedGroupNum);
			})),
			MakeSetup("A fee of the list of more fees is changed",EnumPermType.Setup,ArrangeSchedules,x => EditMoreFee(x,"925")),
			MakeSetup("A fee of the list of more fees is emptied",EnumPermType.Setup,ArrangeSchedules,x => EditMoreFee(x,"")),
			MakeSetup("A new fee is entered from the procedure code",EnumPermType.Setup,ArrangeSchedules,x => EditFeeOfCode(x,PORCELAIN,"880","butSave_Click")),
			MakeSetup("A new fee is left empty in the procedure code",EnumPermType.Setup,ArrangeSchedules,x => EditFeeOfCode(x,PORCELAIN,"","butSave_Click")),
			MakeSetup("A new fee is given up in the procedure code",EnumPermType.Setup,ArrangeSchedules,x => EditFeeOfCode(x,PORCELAIN,"880","")).Idle("the fee's window is closed with its X"),
			MakeSetup("An old fee is changed",EnumPermType.Setup,x => { },x => {
				Fee fee=Fees.GetOneByFeeNum(x.Keys["fee"]);
				if(fee==null) {
					x.Say("No fee","");
					return;
				}
				using FormFeeEdit formFeeEdit=new FormFeeEdit { FeeCur=fee };
				Show(x,formFeeEdit,form => {
					Type(form,"textFee","123.45");
					Press(form,"butSave_Click");
				});
			}).On("fee"),
			//From before the program kept the time: in Procedure Codes, whose fees are saved together with the time each was read with.
			MakeSetup("A fee without the time of its last change is changed",EnumPermType.FeeSchedEdit,ArrangeFeesWithoutTime,x => TypeFees(x,CROWN,"915.55")),
			MakeSetup("A fee without the time of its last change is taken away",EnumPermType.FeeSchedEdit,ArrangeFeesWithoutTime,x => TypeFees(x,CROWN,"")),
			MakeSetup("The allowed amount is entered from an estimate",EnumPermType.FeeSchedEdit,ArrangeAllowed,x => {
				x.Windows[nameof(FormFeeEdit)]=form => {
					Type(form,"textFee","780");
					Press(form,"butSave_Click");
				};
				ShowEstimate(x);
			}).Open("logFeeWindowOpened"),
			MakeSetup("A new allowed amount is given up from an estimate",EnumPermType.FeeSchedEdit,ArrangeAllowed,ShowEstimate).Idle("the fee's window is closed with its X").Open("logFeeWindowOpened"),
			#endregion One fee
			#region The fee tools
			MakeSetup("The fees of a schedule are cleared",EnumPermType.FeeSchedEdit,ArrangeSchedules,x => UseTools(x,form => Press(form,"butClear_Click"))),
			MakeSetup("The fees of a schedule are copied to another",EnumPermType.FeeSchedEdit,ArrangeSchedules,x => UseTools(x,form => CopyFees(x,form,new List<long> { 0 }))),
			MakeSetup("The fees of a schedule are copied for two clinics",EnumPermType.FeeSchedEdit,ArrangeSchedules,
				x => UseTools(x,form => CopyFees(x,form,new List<long> { Rows.CLINIC,Rows.CLINIC+1 }))),
			MakeSetup("The fees of a schedule are copied from next month on",EnumPermType.FeeSchedEdit,ArrangeSchedules,x => UseTools(x,form => {
				Type(form,"textDateEffectiveCopy",NextMonth().ToShortDateString());
				CopyFees(x,form,new List<long> { 0 });
			})),
			MakeSetup("The fees of a schedule are raised by five percent",EnumPermType.FeeSchedEdit,ArrangeSchedules,x => UseTools(x,form => RaiseFees(form,"5","radioDollar"))),
			MakeSetup("The fees of a schedule are lowered to the penny",EnumPermType.FeeSchedEdit,ArrangeSchedules,x => UseTools(x,form => RaiseFees(form,"-7","radioPenny"))),
			MakeSetup("The fees of a schedule are raised from next month on",EnumPermType.FeeSchedEdit,ArrangeSchedules,x => UseTools(x,form => {
				Type(form,"textDateEffectiveNew",NextMonth().ToShortDateString());
				RaiseFees(form,"5","radioDime");
			})),
			MakeSetup("The fees of a code are copied to another code",EnumPermType.FeeSchedEdit,ArrangeSchedules,x => UseTools(x,form => CopyCode(form,"radioCopyCodeAllScheds"))),
			MakeSetup("The fees of a code are copied in one schedule",EnumPermType.FeeSchedEdit,ArrangeSchedules,x => UseTools(x,form => CopyCode(form,"radioCopyCodeOneSched"))),
			MakeSetup("A fee schedule is imported",EnumPermType.FeeSchedEdit,ArrangeSchedules,x => {
				string path=Path.Combine(Path.GetTempPath(),"ApiTrialFees"+Guid.NewGuid().ToString("N")+".txt");
				File.WriteAllText(path,CROWN+"\t1010.50\r\n"+PORCELAIN+"\t905\r\nD9999X\t5\r\n"+CLEANING+"\t\r\n");
				try {
					FeeL.ImportFees(path,x.Keys["feesched"],0,0);
				}
				finally {
					File.Delete(path);
				}
			}),
			MakeSetup("The fees of all planned procedures are updated",EnumPermType.Setup,ArrangePlannedWithNewFee,x => UseTools(x,form => {
				Get<ComboBoxClinicPicker>(form,"comboGlobalUpdateClinics").ListClinicNumsSelected=new List<long> { Rows.CLINIC };
				Press(form,"butUpdateFees_Click");
				CloseProgress();
			})),
			MakeSetup("The write-offs of all planned procedures are updated",EnumPermType.Setup,ArrangePlannedWithNewFee,x => UseTools(x,form => {
				Get<ComboBoxClinicPicker>(form,"comboGlobalUpdateClinics").ListClinicNumsSelected=new List<long> { Rows.CLINIC };
				Press(form,"butUpdateWriteoffs_Click");
				CloseProgress();
			})),
			//Nothing is left to work out, so however far it came, the same is stored.
			MakeSetup("The update of the write-offs is stopped",EnumPermType.Setup,x => {
				ArrangePlannedWithNewFee(x);
				Estimate(x.Keys["patient"]);
				//In a clinic of their own: the clinic has planned procedures of others, whose estimates are not of today.
				x.Keys["clinic"]=ClinicT.CreateClinic("Example Clinic").ClinicNum;
				Clinics.RefreshCache();
				DataCore.NonQ("UPDATE procedurelog SET ClinicNum="+POut.Long(x.Keys["clinic"])+" WHERE PatNum="+POut.Long(x.Keys["patient"]));
				DataCore.NonQ("UPDATE claimproc SET ClinicNum="+POut.Long(x.Keys["clinic"])+" WHERE PatNum="+POut.Long(x.Keys["patient"]));
			},StopWriteoffs).Idle("the tool is stopped before its first patient"),
			#endregion The fee tools
			#region Schedules
			MakeSetup("A fee schedule is added",EnumPermType.Setup,ArrangeSchedules,x => EditSchedule(x,0,form => {
				Type(form,"textDescription","Example New Schedule");
				Press(form,"butSave_Click");
			})),
			MakeSetup("A fee schedule is renamed",EnumPermType.Setup,ArrangeSchedules,x => EditSchedule(x,x.Keys["feesched"],form => {
				Type(form,"textDescription","Example Renamed");
				Press(form,"butSave_Click");
			})),
			MakeSetup("A fee schedule is hidden",EnumPermType.Setup,ArrangeSchedules,x => EditSchedule(x,x.Keys["feesched"],form => {
				Get<WpfControls.UI.CheckBox>(form,"checkIsHidden").Checked=true;
				Press(form,"checkIsHidden_Click");
				Press(form,"butSave_Click");
			})),
			MakeSetup("A fee schedule in use by a plan is not hidden",EnumPermType.Setup,ArrangeAllowed,x => EditSchedule(x,x.Keys["feesched"],form => {
				Get<WpfControls.UI.CheckBox>(form,"checkIsHidden").Checked=true;
				Press(form,"checkIsHidden_Click");
				Press(form,"butSave_Click");
			})),
			MakeSetup("An old fee schedule is renamed",EnumPermType.Setup,x => { },x => EditSchedule(x,x.Keys["feesched"],form => {
				Type(form,"textDescription","Example Renamed");
				Press(form,"butSave_Click");
			})).On("feesched"),
			MakeSetup("A fee schedule is moved up",EnumPermType.Setup,ArrangeSchedules,x => InSchedules(x,x.Keys["other"],form => Press(form,"butUp_Click"))),
			MakeSetup("A fee schedule is moved down",EnumPermType.Setup,ArrangeSchedules,x => InSchedules(x,x.Keys["feesched"],form => Press(form,"butDown_Click"))),
			MakeSetup("The fee schedules are sorted",EnumPermType.Setup,ArrangeSchedules,x => InSchedules(x,0,form => {
				Get<OpenPmsDental.UI.ListBox>(form,"listType").SetAll(true);
				Press(form,"listType_SelectionChangeCommitted");
				Press(form,"butSort_Click");
			})),
			MakeSetup("Unused allowed fee schedules are cleaned up",EnumPermType.Setup,x => {
				ArrangeSchedules(x);
				x.Keys["unused"]=NewFeeSched(FeeScheduleType.OutNetwork,"Example Unused",500,50);
			},x => InSchedules(x,0,form => Press(form,"butCleanUp_Click"))),
			//Not the button of the window: it makes a backup of the whole database before this.
			MakeSetup("Unused fee schedules are hidden",EnumPermType.Setup,ArrangeSchedules,x => x.Say("Hidden",FeeScheds.HideUnusedScheds())),
			MakeSetup("A note of a fee schedule is added",EnumPermType.Setup,ArrangeSchedules,x => {
				x.Windows["FrmFeeSchedNoteEdit"]=form => SaveNote(form,"The new fees came by mail.");
				InNotes(x,form => Press(form,"butAdd_Click"));
			}),
			MakeSetup("A note of a fee schedule is changed",EnumPermType.Setup,ArrangeNote,x => {
				x.Windows["FrmFeeSchedNoteEdit"]=form => SaveNote(form,"The new fees came by e-mail.");
				InNotes(x,OpenNote);
			}),
			MakeSetup("A note of a fee schedule is deleted",EnumPermType.Setup,ArrangeNote,x => {
				x.Windows["FrmFeeSchedNoteEdit"]=form => Press(form,"butDelete_Click");
				InNotes(x,OpenNote);
			}),
			MakeSetup("An old note of a fee schedule is changed",EnumPermType.Setup,x => { },x => {
				x.Windows[nameof(FrmFeeSchedNoteEdit)]=form => {
					WpfControls.UI.TextVDate textVDate=Get<WpfControls.UI.TextVDate>(form,"textVDateEntry");
					if(textVDate.Text=="") {
						textVDate.Text=DateTime.Today.ToShortDateString();//the window asks for one
					}
					SaveNote(form,"The new fees came by e-mail.");
				};
				new FrmFeeSchedNoteEdit { FeeSchedNoteCur=OpenPmsDentalBusiness.Crud.FeeSchedNoteCrud.SelectOne(x.Keys["feeschednote"]) }.ShowDialog();
			}).On("feeschednote"),
			#endregion Schedules
			#region Groups
			MakeSetup("A group of clinics is added with the fees of one of them",EnumPermType.Setup,ArrangeSchedules,x => AddGroup(x,DialogResult.Yes)),
			MakeSetup("A group of clinics is added with the usual fees",EnumPermType.Setup,ArrangeSchedules,x => AddGroup(x,DialogResult.No)),
			MakeSetup("A clinic joins a group",EnumPermType.Setup,ArrangeGroup,x => EditGroup(x,form => {
				SelectRows(form,"gridAvailable",y => ((Clinic)y).ClinicNum==Rows.CLINIC+2);
				Press(form,"butRight_Click");
				Press(form,"butSave_Click");
			})),
			MakeSetup("A clinic leaves a group",EnumPermType.Setup,ArrangeGroup,x => EditGroup(x,form => {
				SelectRows(form,"gridGroup",y => ((Clinic)y).ClinicNum==Rows.CLINIC+1);
				Press(form,"butLeft_Click");
				Press(form,"butSave_Click");
			})),
			MakeSetup("A group of clinics is renamed",EnumPermType.Setup,ArrangeGroup,x => EditGroup(x,form => {
				Type(form,"textDescription","Example Group Renamed");
				Press(form,"butSave_Click");
			})),
			MakeSetup("A group of clinics is deleted",EnumPermType.Setup,ArrangeGroup,x => EditGroup(x,form => Press(form,"butDelete_Click"))),
			#endregion Groups
			#region Many plans at once
			Make("The fee schedule of the plans of a carrier is changed",EnumPermType.InsPlanEdit,ArrangePlansOfCarrier,x => ChangePlans(x,form => {
				SelectSchedule(form,"comboFeeSchedNew",x.Keys["feesched"]);
				Press(form,"butChangeFeeSchedule_Click");
			})),
			Make("The co-pay schedule of the plans of a carrier is changed",EnumPermType.InsPlanEdit,x => {
				ArrangePlansOfCarrier(x);
				x.Keys["copay"]=NewFeeSched(FeeScheduleType.CoPay,"Example Copay",100,10);
			},x => ChangePlans(x,form => {
				SelectSchedule(form,"comboFeeSchedNew",x.Keys["copay"]);
				Press(form,"butChangeFeeSchedule_Click");
			},FeeScheduleType.CoPay)),
			Make("The plans of a carrier become PPO plans",EnumPermType.InsPlanEdit,ArrangePlansOfCarrier,x => ChangePlans(x,form => ChangeTypes(form,"p"))),
			Make("The PPO plans of a carrier become percentage plans",EnumPermType.InsPlanEdit,x => {
				ArrangePlansOfCarrier(x);
				DataCore.NonQ("UPDATE insplan SET PlanType='p' WHERE PlanNum IN("+POut.Long(x.Keys["plan"])+","+POut.Long(x.Keys["second_plan"])+")");
			},x => ChangePlans(x,form => ChangeTypes(form,""))),
			#endregion Many plans at once
		};

		public static readonly TrialRace[] Races=new[] {
			new TrialRace("Two change one fee",x => ArrangeInRace(x,ArrangeSchedules),x => TypeFees(x,CROWN,"951"),x => TypeFees(x,CROWN,"952"),SayFees) { User=TrialUser.Administrator,Permission=EnumPermType.FeeSchedEdit },
			new TrialRace("Two enter the same new fee",x => ArrangeInRace(x,ArrangeSchedules),x => TypeFees(x,PORCELAIN,"851"),x => TypeFees(x,PORCELAIN,"851"),SayFees) { User=TrialUser.Administrator,Permission=EnumPermType.FeeSchedEdit },
			new TrialRace("Two fee tools run on one schedule",x => ArrangeInRace(x,ArrangeSchedules),x => UseTools(x,form => RaiseFees(form,"10","radioPenny")),
				x => UseTools(x,form => CopyCode(form,"radioCopyCodeOneSched")),SayFees) { User=TrialUser.Administrator,Permission=EnumPermType.FeeSchedEdit },
			new TrialRace("A schedule is copied while a fee of it is changed",x => ArrangeInRace(x,ArrangeSchedules),x => UseTools(x,form => CopyFees(x,form,new List<long> { 0 })),x => TypeFees(x,CROWN,"953"),SayFees)
				{ User=TrialUser.Administrator,Permission=EnumPermType.FeeSchedEdit },
		};

		#region Rows
		///<summary>Two schedules that clinics and providers can have fees of their own in; the other has a fee that a copy takes away.</summary>
		private static void ArrangeSchedules(TrialContext trialContext) {
			ShowGroups(false);//an earlier action's
			trialContext.Keys["feesched"]=NewFeeSched(FeeScheduleType.Normal,"Example Schedule",900.55,70.05,isGlobal:false);
			trialContext.Keys["other"]=NewFeeSched(FeeScheduleType.Normal,"Example Other Schedule",850,65,isGlobal:false);
			FeeT.CreateFee(trialContext.Keys["other"],CodeNum(FILLING),200);
			FeeT.CreateFee(trialContext.Keys["feesched"],CodeNum(CROWN),930,Rows.CLINIC);
		}

		private static void ArrangeGroup(TrialContext trialContext) {
			ArrangeSchedules(trialContext);
			FeeSchedGroup feeSchedGroup=new FeeSchedGroup { Description="Example Group",FeeSchedNum=trialContext.Keys["feesched"],ListClinicNumsAll=new List<long> { Rows.CLINIC,Rows.CLINIC+1 } };
			FeeSchedGroups.Insert(feeSchedGroup);
			trialContext.Keys["feeschedgroup"]=feeSchedGroup.FeeSchedGroupNum;
			FeeT.CreateFee(trialContext.Keys["feesched"],CodeNum(CROWN),930,Rows.CLINIC+1);
			ShowGroups(true);
		}

		///<summary>The setting of the Enterprise preferences, saved as their window saves it: the signal tells whoever keeps the preferences.</summary>
		private static void ShowGroups(bool isOn) {
			if(Prefs.UpdateBool(PrefName.ShowFeeSchedGroups,isOn)) {
				Signalods.SetInvalid(InvalidType.Prefs);
			}
			Prefs.RefreshCache();
		}

		private static void ArrangeNote(TrialContext trialContext) {
			ArrangeSchedules(trialContext);
			trialContext.Keys["feeschednote"]=FeeSchedNotes.Insert(new FeeSchedNote { FeeSchedNum=trialContext.Keys["feesched"],Note="An older note.",DateEntry=DateTime.Today,ClinicNums="" });
		}

		///<summary>A PPO plan with a schedule of its own and one of allowed amounts, in which the crown has no fee.</summary>
		private static void ArrangeAllowed(TrialContext trialContext) {
			ArrangePatient(trialContext);
			trialContext.Keys["feesched"]=NewFeeSched(FeeScheduleType.Normal,"Example PPO",900,70);
			trialContext.Keys["allowed"]=NewFeeSched(FeeScheduleType.OutNetwork,"Example Allowed",800,60);
			Fees.Delete(Fees.GetFee(CodeNum(CROWN),trialContext.Keys["allowed"],0,0));
			Cover(trialContext,trialContext.Keys["patient"],CARRIER,"",planType:"p",feeSchedNum:trialContext.Keys["feesched"]);
			InsPlan insPlan=InsPlans.GetPlan(trialContext.Keys["plan"],null);
			InsPlan insPlanOld=insPlan.Copy();
			insPlan.AllowedFeeSched=trialContext.Keys["allowed"];
			InsPlans.Update(insPlan,insPlanOld);
			Estimate(trialContext.Keys["patient"]);
		}

		///<summary>An insured patient with planned work, whose provider's usual fee has gone up since.</summary>
		private static void ArrangePlannedWithNewFee(TrialContext trialContext) {
			ArrangeSchedules(trialContext);
			ArrangePatient(trialContext);
			Cover(trialContext,trialContext.Keys["patient"],CARRIER,"",planType:"p",feeSchedNum:trialContext.Keys["feesched"]);
			//The plan pays less than when the estimates were made.
			DataCore.NonQ("UPDATE fee SET Amount=800 WHERE FeeSched="+POut.Long(trialContext.Keys["feesched"])+" AND CodeNum="+POut.Long(CodeNum(CROWN)));
			long feeSchedNum=Providers.GetProv(Patients.GetPat(trialContext.Keys["patient"]).PriProv).FeeSched;
			Fee fee=Fees.GetFee(CodeNum(CROWN),feeSchedNum,0,0);
			if(fee==null) {
				FeeT.CreateFee(feeSchedNum,CodeNum(CROWN),1300);
				return;
			}
			Fee feeOld=fee.Copy();
			fee.Amount=1300;
			Fees.Update(fee,feeOld);
		}

		private static void ArrangePlansOfCarrier(TrialContext trialContext) {
			ArrangeTwoPlans(trialContext);
			trialContext.Keys["feesched"]=NewFeeSched(FeeScheduleType.Normal,"Example PPO",900,70);
		}

		private static void ArrangeFeesWithoutTime(TrialContext trialContext) {
			ArrangeSchedules(trialContext);
			DataCore.NonQ("SET STATEMENT sql_mode='' FOR UPDATE fee SET SecDateTEdit='0000-00-00 00:00:00' WHERE FeeSched="+POut.Long(trialContext.Keys["feesched"]));
		}

		private static DateTime NextMonth() {
			return new DateTime(DateTime.Today.Year,DateTime.Today.Month,1).AddMonths(1);
		}
		#endregion Rows

		#region What staff do
		private static void SelectSchedule(Form form,string combo,long feeSchedNum) {
			OpenPmsDental.UI.ComboBox comboBox=Get<OpenPmsDental.UI.ComboBox>(form,combo);
			string description=FeeScheds.GetDescription(feeSchedNum);
			for(int i=0;i<comboBox.Items.Count;i++) {
				//By number where the list has the schedules themselves: each run of a race has one of this name.
				if(comboBox.Items.GetObjectAt(i) is FeeSched feeSched ? feeSched.FeeSchedNum==feeSchedNum : comboBox.Items.GetTextShowingAt(i)==description) {
					comboBox.SelectedIndex=i;
					return;
				}
			}
			throw new ApplicationException("No schedule "+description+" in "+combo);
		}

		///<summary>Types a fee in the first fee column of Procedure Codes and closes the window, which saves it.</summary>
		private static void TypeFees(TrialContext trialContext,string procCode,string fee,Action<Form>? actionFilter=null) {
			Show(trialContext,new FormProcCodes(),form => {
				SelectSchedule(form,"comboFeeSched1",trialContext.Keys["feesched"]);
				actionFilter?.Invoke(form);
				Press(form,"SynchAndFillListFees",false);
				Press(form,"FillGrid");
				GridOD gridOD=Get<GridOD>(form,"gridMain");
				int row=gridOD.ListGridRows.ToList().FindIndex(x => x.Tag is ProcedureCode procedureCode && procedureCode.ProcCode==procCode);
				trialContext.Say("Fee before",gridOD.ListGridRows[row].Cells[4].Text);
				gridOD.ListGridRows[row].Cells[4].Text=fee;
				Press(form,"gridMain_CellLeave",form,Click(4,row));
				trialContext.Say("Fee after",gridOD.ListGridRows[row].Cells[4].Text);
			});
		}

		private static void EditMoreFee(TrialContext trialContext,string fee) {
			trialContext.Windows[nameof(FormFeeEdit)]=form => {
				Type(form,"textFee",fee);
				Press(form,"butSave_Click");
			};
			Show(trialContext,new FormProcCodeEditMore(ProcedureCodes.GetProcCode(CodeNum(CROWN))),form => {
				int row=Get<GridOD>(form,"gridMain").ListGridRows.ToList().FindIndex(x => x.Tag is Fee y && y.FeeSched==trialContext.Keys["feesched"] && y.ClinicNum==Rows.CLINIC);
				Press(form,"gridMain_CellDoubleClick",form,Click(0,row));
			});
		}

		///<summary>Edit Procedure Code: the fee of one schedule. close: "" to close the fee's window with its X.</summary>
		private static void EditFeeOfCode(TrialContext trialContext,string procCode,string fee,string close) {
			trialContext.Windows[nameof(FormFeeEdit)]=form => {
				Type(form,"textFee",fee);
				if(close!="") {
					Press(form,close);
				}
			};
			Show(trialContext,new FormProcCodeEdit(ProcedureCodes.GetProcCode(CodeNum(procCode))),form => {
				int row=Get<List<FeeSched>>(form,"_listFeeScheds").FindIndex(x => x.FeeSchedNum==trialContext.Keys["feesched"]);
				Press(form,"gridFees_CellDoubleClick",form,Click(0,row));
			});
		}

		private static void ShowEstimate(TrialContext trialContext) {
			Procedure procedure=Procedures.GetOneProc(trialContext.Keys["procedure"],true);
			InsuranceInfo insuranceInfo=GetInsurance(procedure.PatNum);
			ClaimProc claimProc=insuranceInfo.ListAllClaimProcs.First(x => x.ProcNum==procedure.ProcNum);
			List<ClaimProcHist> listClaimProcHistsLoop=new List<ClaimProcHist>();
			Show(trialContext,new FormClaimProc(claimProc,procedure,Patients.GetFamily(procedure.PatNum),insuranceInfo.Pat,insuranceInfo.ListInsPlans,new List<ClaimProcHist>(),
				ref listClaimProcHistsLoop,insuranceInfo.ListPatPlans,false,insuranceInfo.ListInsSubs),form => Press(form,"butUpdateAllowed_Click"));
		}

		///<summary>Fee Tools, as Procedure Codes opens it.</summary>
		private static void UseTools(TrialContext trialContext,Action<Form> action) {
			Show(trialContext,new FormFeeSchedTools(trialContext.Keys["feesched"],FeeScheds.GetDeepCopy(true),Providers.GetDeepCopy(true),Clinics.GetForUserod(Security.CurUser)),form => {
				SelectTool(form,"comboFeeSched",trialContext.Keys["feesched"]);
				action(form);
			});
		}

		///<summary>Close in the tool's progress window, which stays open when the tool is done. It has a thread of its own.</summary>
		private static void CloseProgress() {
			foreach(FormProgressExtended formProgressExtended in Application.OpenForms.OfType<FormProgressExtended>().ToList()) {
				formProgressExtended.BeginInvoke(new Action(() => Get<System.Windows.Forms.Button>(formProgressExtended,"butCancel").PerformClick()));
			}
		}

		///<summary>The Close button of the tool's progress while it runs. Through the API the run is started and then cancelled, which is what the button leads to; the direct
		///tool is stopped before its first patient.</summary>
		private static void StopWriteoffs(TrialContext trialContext) {
			if(InsuranceCalls.IsRouted()) {
				FeeTools.UpdateWriteoffsOfClinic(trialContext.Keys["clinic"],percent => { },() => true);
			}
			else {
				//Without its window, which the constructor opens.
				ODProgressExtended progressExtended=(ODProgressExtended)RuntimeHelpers.GetUninitializedObject(typeof(ODProgressExtended));
				typeof(ODProgressExtended).GetProperty(nameof(ODProgressExtended.IsCanceled))!.SetValue(progressExtended,true);
				FeeScheds.GlobalUpdateWriteoffs(new List<long> { trialContext.Keys["clinic"] },progressExtended);
			}
			trialContext.Say("The tool","stopped");
		}

		private static void SelectTool(Form form,string combo,long feeSchedNum) {
			Get<OpenPmsDental.UI.ComboBox>(form,combo).SelectedIndex=Get<List<FeeSched>>(form,"_listFeeScheds").FindIndex(x => x.FeeSchedNum==feeSchedNum);
			Press(form,"comboFeeCombos_SelectionChangeCommitted");
		}

		private static void CopyFees(TrialContext trialContext,Form form,List<long> listClinicNums) {
			SelectTool(form,"comboFeeSchedTo",trialContext.Keys["other"]);
			Get<ComboBoxClinicPicker>(form,"comboClinicTo").ListClinicNumsSelected=listClinicNums;
			Press(form,"butCopy_Click");
		}

		private static void RaiseFees(Form form,string percent,string radio) {
			Type(form,"textPercent",percent);
			Get<RadioButton>(form,radio).Checked=true;
			Press(form,"butIncrease_Click");
		}

		private static void CopyCode(Form form,string radio) {
			Type(form,"textCodeFrom",CROWN);
			Type(form,"textCodeTo",PORCELAIN);
			Get<RadioButton>(form,radio).Checked=true;
			Press(form,"butCopyCode_Click");
		}

		///<summary>Fee Schedules, with one of them selected; 0 for none.</summary>
		private static void InSchedules(TrialContext trialContext,long feeSchedNum,Action<Form> action) {
			Show(trialContext,new FormFeeScheds(false),form => {
				if(feeSchedNum!=0 && FeeScheds.GetIsHidden(feeSchedNum)) {
					Get<OpenPmsDental.UI.CheckBox>(form,"checkBoxShowHidden").Checked=true;
					Press(form,"checkBoxShowHidden_Click");
				}
				SelectRows(form,"gridMain",x => x is FeeSched feeSched && feeSched.FeeSchedNum==feeSchedNum);
				action(form);
			});
		}

		///<summary>Edit Fee Schedule from the list. feeSchedNum: 0 for a new one.</summary>
		private static void EditSchedule(TrialContext trialContext,long feeSchedNum,Action<Form> action) {
			trialContext.Windows["FrmFeeSchedEdit"]=action;
			InSchedules(trialContext,feeSchedNum,form => {
				if(feeSchedNum==0) {
					Press(form,"butAdd_Click");
					return;
				}
				GridOD gridOD=Get<GridOD>(form,"gridMain");
				if(gridOD.GetSelectedIndex()==-1) {
					trialContext.Say("Not in the list","");
					return;
				}
				Press(form,"gridMain_CellDoubleClick",form,Click(0,gridOD.GetSelectedIndex()));
			});
		}

		private static void InNotes(TrialContext trialContext,Action<Form> action) {
			trialContext.Windows["FrmFeeSchedNotes"]=action;
			EditSchedule(trialContext,trialContext.Keys["feesched"],form => Press(form,"butNotes_Click"));
		}

		private static void OpenNote(Form form) {
			WpfControls.UI.Grid grid=Get<WpfControls.UI.Grid>(form,"gridMain");
			grid.SetSelected(0,true);
			Press(form,"gridMain_CellDoubleClick",form,new WpfControls.UI.GridClickEventArgs(0,0,System.Windows.Input.MouseButton.Left));
		}

		private static void SaveNote(Form form,string note) {
			Type(form,"textNote",note);
			Press(form,"butSave_Click");
		}

		private static void AddGroup(TrialContext trialContext,DialogResult answerClinic) {
			trialContext.Answers["set the initial group fees"]=answerClinic;
			trialContext.Windows[nameof(FormGridSelection)]=form => {
				SelectRows(form,"gridMain",x => ((Clinic)x).ClinicNum==Rows.CLINIC);
				Press(form,"butOK_Click");
			};
			trialContext.Windows[nameof(FormFeeSchedGroupEdit)]=form => {
				Type(form,"textDescription","Example Group");
				Get<OpenPmsDental.UI.ComboBox>(form,"comboFeeSched").SetSelectedKey<FeeSched>(trialContext.Keys["feesched"],x => x.FeeSchedNum);
				Press(form,"comboFeeSched_SelectedIndexChanged");
				SelectRows(form,"gridAvailable",x => ((Clinic)x).ClinicNum==Rows.CLINIC || ((Clinic)x).ClinicNum==Rows.CLINIC+1);
				Press(form,"butRight_Click");
				Press(form,"butSave_Click");
			};
			Show(trialContext,new FormFeeSchedGroups(),form => Press(form,"butAdd_Click"));
		}

		private static void EditGroup(TrialContext trialContext,Action<Form> action) {
			trialContext.Windows[nameof(FormFeeSchedGroupEdit)]=action;
			Show(trialContext,new FormFeeSchedGroups(),form => {
				int row=Get<GridOD>(form,"gridGroups").ListGridRows.ToList().FindIndex(x => ((FeeSchedGroup)x.Tag).FeeSchedGroupNum==trialContext.Keys["feeschedgroup"]);
				Press(form,"gridGroups_CellDoubleClick",form,Click(0,row));
			});
		}

		///<summary>Check Insurance Plan Fees with the example carrier's plans in its list, all selected.</summary>
		private static void ChangePlans(TrialContext trialContext,Action<Form> action,FeeScheduleType feeScheduleType=FeeScheduleType.Normal) {
			Show(trialContext,new FormFeesForIns(),form => {
				Get<OpenPmsDental.UI.ListBox>(form,"listType").SelectedIndex=(int)feeScheduleType;
				Press(form,"ResetSelections");
				Type(form,"textCarrier",CARRIER);
				Press(form,"FillGrid");
				SelectRows(form,"gridMain",x => Get<long>(x,"PlanNum")==trialContext.Keys["plan"] || Get<long>(x,"PlanNum")==trialContext.Keys["second_plan"]);
				action(form);
			});
		}

		private static void ChangeTypes(Form form,string planType) {
			OpenPmsDental.UI.ComboBox comboInsPlanType=Get<OpenPmsDental.UI.ComboBox>(form,"comboInsPlanType");
			for(int i=1;i<comboInsPlanType.Items.Count;i++) {
				if((string)comboInsPlanType.Items.GetObjectAt(i)==planType) {
					comboInsPlanType.SelectedIndex=i;
				}
			}
			Press(form,"butChangeInsPlanType_Click");
		}
		#endregion What staff do

		private static void SayFees(TrialContext trialContext) {
			foreach(string schedule in new[] { "feesched","other" }) {
				List<string> listFees=OpenPmsDentalBusiness.Crud.FeeCrud.SelectMany("SELECT * FROM fee WHERE FeeSched="+POut.Long(trialContext.Keys[schedule]))
					.Select(x => ProcedureCodes.GetStringProcCode(x.CodeNum)+" clinic "+x.ClinicNum+" provider "+x.ProvNum+" "+x.Amount.ToString("F2")).OrderBy(x => x,StringComparer.Ordinal).ToList();
				trialContext.Say("Fees of "+schedule,string.Join("; ",listFees));
			}
		}
	}
}
