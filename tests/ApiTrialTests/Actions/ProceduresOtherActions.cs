// The procedures area (docs/specs/api-procedures.md; port note MA-ROUTE-PROC), beyond Edit Procedure and the Chart's menu (ProceduresActions): notes and group notes, several procedures at once,
// ortho cases, visits of one treatment, insurance history, and the procedure codes with their setup.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using UnitTestsCore;
using static ApiTrialTests.WindowParts;

namespace ApiTrialTests.Actions {
	public static class ProceduresOtherActions {
		private const string FILLING="D2392";
		private const string CROWN="D2740";
		private const EnumPermType SETUP=EnumPermType.Setup;

		public static readonly TrialAction[] Actions=new[] {
			#region Entered in the Chart
			new TrialAction("A crown is typed in the Chart for two teeth",ArrangePatient,x => EnterInChart(x,"radioEntryTP",CROWN,"3","14")),
			new TrialAction("A cleaning is typed in the Chart as complete",x => {
				ArrangePatient(x);
				RecallRule.ArrangeTrigger();
			},x => {
				EnterInChart(x,"radioEntryC","D1110");
				ServedBefore.ShowAccount(x.Keys["patient"]);
			}) { Permission=EnumPermType.ProcComplCreate },
			new TrialAction("What another office did is typed in the Chart",ArrangePatient,x => EnterInChart(x,"radioEntryEO",CROWN,"19")),
			new TrialAction("A crown is typed without a tooth and its window is cancelled",ArrangePatient,x => {
				x.Windows[nameof(FormProcEdit)]=form => form.DialogResult=DialogResult.Cancel;
				EnterInChart(x,"radioEntryTP",CROWN);
			}),
			new TrialAction("A crown is typed without a tooth and gets it in its window",ArrangePatient,EnterCrown),
			new TrialAction("A crown gets its tooth in its window, then the Treatment Plan module is opened",ArrangePatient,x => {
				EnterCrown(x);
				TreatPlans.AuditPlans(x.Keys["patient"],TreatPlanType.Insurance);//as TreatmentPlanModules.GetModuleData, and as the Chart with its box Treatment Plans checked
			}),
			new TrialAction("A new procedure gets an adjustment and is then cancelled",ArrangePatient,x => {
				x.Windows[nameof(FormAdjust)]=form => form.DialogResult=DialogResult.Cancel;
				x.Windows[nameof(FormProcEdit)]=form => {
					Type(form,"textTooth","30");
					Press(form,"butAddAdjust_Click");
					form.DialogResult=DialogResult.Cancel;
				};
				EnterInChart(x,"radioEntryC",CROWN);//only a completed one takes an adjustment
			}),
			new TrialAction("The fees of the treatment plan are updated",x => {
				ArrangeTwo(x,ProcStat.TP);
				TreatPlans.AuditPlans(x.Keys["patient"],TreatPlanType.Insurance);
			},x => {
				using ControlTreat controlTreat=new ControlTreat();
				controlTreat.InitializeOnStartup();
				controlTreat.ModuleSelected(x.Keys["patient"],hasDefaultDate:true);//as the main window: as of today, so that the estimates are stored
				WindowParts.WaitForReads();
				Get<GridOD>(controlTreat,"gridPlans").SetSelected(0,true);
				Press(controlTreat,"ToolBarMainUpdate_Click");
			}),
			#endregion Entered in the Chart

			#region Ortho Auto Claims
			new TrialAction("Ortho Auto Claims makes its monthly procedure",ArrangePatient,x => {
				MakeOrthoAuto(x);
			}) { Permission=EnumPermType.ClaimView },//asked by the menu, Tools > Ortho Auto Claims
			new TrialAction("Ortho Auto Claims takes its procedure back, whose claim was refused",ArrangePatient,x => {
				x.Say("Taken back",OrthoAutoClaims.Remove(MakeOrthoAuto(x)));
			}) { Permission=EnumPermType.ClaimView },
			#endregion Ortho Auto Claims

			#region Notes
			new TrialAction("A note is typed in the Progress Notes",x => ArrangeTwo(x,ProcStat.C),x => {
				ProcNoteSaveResult procNoteSaveResult=ProcNoteEditing.Save(x.Keys["procedurelog"],null,"Shade A2.\r\nSensitive to cold.",Security.CurUser.UserNum,false);
				x.Say("Saved",procNoteSaveResult.Status+" "+procNoteSaveResult.Reason);
			}) { Permission=EnumPermType.ProcCompleteNote },
			new TrialAction("A line is added to the note of a locked procedure",x => {
				ArrangeTwo(x,ProcStat.C);
				Lock(x,"procedurelog");
			},x => {
				x.Windows[nameof(FormProcNoteAppend)]=form => {
					Type(form,"textAppended","The patient called: no pain.");
					Press(form,"butSave_Click");
				};
				using FormProcNoteAppend formProcNoteAppend=new FormProcNoteAppend { ProcedureCur=Get(x,"procedurelog") };
				x.Say("Closed with",formProcNoteAppend.ShowDialog());
			}),
			new TrialAction("A locked procedure is invalidated",x => {
				ArrangeTwo(x,ProcStat.C);
				Lock(x,"procedurelog");
			},x => EditProcedure(x,form => Press(form,"butInvalidate_Click"))) { User=TrialUser.Administrator,Permission=EnumPermType.ProcCompleteStatusEdit },
			new TrialAction("The procedures of two months ago are locked",x => {
				ArrangeTwo(x,ProcStat.C);
				DataCore.NonQ("UPDATE procedurelog SET ProcDate=CURDATE()-INTERVAL 61 DAY WHERE ProcNum="+POut.Long(x.Keys["procedurelog"]));
			},x => {
				x.Windows[nameof(FormProcLockTool)]=form => {
					Type(form,"textDate1",DateTime.Today.AddDays(-62).ToShortDateString());
					Type(form,"textDate2",DateTime.Today.AddDays(-60).ToShortDateString());
					Press(form,"butOK_Click");
				};
				using FormProcLockTool formProcLockTool=new FormProcLockTool();
				x.Say("Closed with",formProcLockTool.ShowDialog());
			}) { User=TrialUser.Administrator,Permission=SETUP },
			new TrialAction("A group note is written for two procedures",x => ArrangeTwo(x,ProcStat.C),x => {
				List<Procedure> listProcedures=new List<Procedure> { Get(x,"procedurelog"),Get(x,"second") };
				Procedure procedureGroup=GroupNoteL.Insert(x.Keys["patient"],listProcedures,out List<ProcGroupItem> listProcGroupItems);
				x.Windows[nameof(FormProcGroup)]=form => {
					Type(form,"textNotes","Both went well.");
					Press(form,"butSave_Click");
				};
				using FormProcGroup formProcGroup=new FormProcGroup { ProcedureGroup=procedureGroup,ListProcGroupItems=listProcGroupItems,ListProcedures=listProcedures };
				x.Say("Closed with",formProcGroup.ShowDialog());
				if(formProcGroup.DialogResult==DialogResult.OK) {
					GroupNoteL.Kept(procedureGroup,listProcedures);
				}
			}) { Permission=EnumPermType.ProcComplCreate },
			new TrialAction("A group note is changed",ArrangeGroupNote,x => EditGroupNote(x,form => {
				Type(form,"textNotes","Both went well. Next visit in a week.");
				Press(form,"butSave_Click");
			})),
			new TrialAction("A group note is deleted",ArrangeGroupNote,x => EditGroupNote(x,form => Press(form,"butDelete_Click"))) { Permission=EnumPermType.ProcDelete },
			#endregion Notes

			#region Several at once
			new TrialAction("Two procedures get another date and provider",x => {
				ArrangeTwo(x,ProcStat.TP);
				x.Keys["provider"]=ProviderT.CreateProvider("TRPA");
			},x => {
				x.Windows[nameof(FormProcEditAll)]=form => {
					Type(form,"textDate",DateTime.Today.AddDays(-1).ToShortDateString());
					Get<OpenPmsDental.UI.ComboBox>(form,"comboProv").SetSelectedProvNum(x.Keys["provider"]);
					Press(form,"butSave_Click");
				};
				using FormProcEditAll formProcEditAll=new FormProcEditAll { ListProcedures=new List<Procedure> { Get(x,"procedurelog"),Get(x,"second") } };
				x.Say("Closed with",formProcEditAll.ShowDialog());
			}),
			new TrialAction("Two planned procedures get a discount",x => ArrangeTwo(x,ProcStat.TP),x => {
				x.Windows[nameof(FormTreatmentPlanDiscount)]=form => {
					Type(form,"textPercentage","15");
					Press(form,"butSave_Click");
				};
				using FormTreatmentPlanDiscount formTreatmentPlanDiscount=new FormTreatmentPlanDiscount(new List<Procedure> { Get(x,"procedurelog"),Get(x,"second") });
				x.Say("Closed with",formTreatmentPlanDiscount.ShowDialog());
			}) { Permission=EnumPermType.AdjustmentCreate },//what the module's button asks; TreatPlanDiscountEdit is only the type of its line in the Audit Trail
			new TrialAction("An appointment is set complete in the Chart",x => {
				ArrangeTwo(x,ProcStat.TP);
				Patient patient=Patients.GetPat(x.Keys["patient"]);
				x.Keys["appointment"]=AppointmentT.CreateAppointment(patient.PatNum,DateTime.Today.AddHours(9),Rows.GetOperatory().OperatoryNum,patient.PriProv,clinicNum:Rows.CLINIC).AptNum;
				Procedures.UpdateAptNums(new List<long> { x.Keys["procedurelog"],x.Keys["second"] },x.Keys["appointment"],false);
			},x => ChartHost.InChart(x.Keys["patient"],controlChart => {
				GridOld gridProg=Get<GridOld>(controlChart,"gridProg");
				gridProg.SetAll(false);
				gridProg.SetSelected(gridProg.ListGridRows.FindIndex(y => ((DataRow)y.Tag)["AptNum"].ToString()==x.Keys["appointment"].ToString() && ((DataRow)y.Tag)["ProcNum"].ToString()=="0"),true);
				Press(controlChart,"menuItemSetComplete_Click");
			})) { Permission=EnumPermType.ProcComplCreate },
			new TrialAction("Two procedures are deleted in the Treatment Plan module",x => ArrangeTwo(x,ProcStat.TP),x => {
				TpDeleteResult tpDeleteResult=TreatPlanProcDelete.Delete(x.Keys["patient"],new List<long> { x.Keys["procedurelog"],x.Keys["second"] });
				x.Say("Deleted",tpDeleteResult.ListProcNumsDeleted.Count);
				x.Say("Skipped",TreatPlanProcDelete.GetSkippedMessage(tpDeleteResult)+tpDeleteResult.Refusal);
			}) { Permission=EnumPermType.ProcDelete },
			new TrialAction("Two procedures are marked as entered in CPOE",x => {
				ArrangeTwo(x,ProcStat.TP);
				Provider provider=Providers.GetProv(ProviderT.CreateProvider("TRPE","Kim","Sample"));
				EhrProvKeys.Insert(new EhrProvKey { LName=provider.LName,FName=provider.FName,ProvKey="made-up",YearValue=DateTime.Today.Year%100 });
				DataCore.NonQ("UPDATE userod SET ProvNum="+POut.Long(provider.ProvNum)+" WHERE UserNum="+POut.Long(Security.CurUser.UserNum));
				Userods.RefreshCache();//he has this provider from now on, on both sides, also when a run does everything as him
				Security.CurUser.ProvNum=provider.ProvNum;
			},x => Procedures.UpdateCpoeForProcs(new List<long> { x.Keys["procedurelog"],x.Keys["second"] },true)) { User=TrialUser.OneClinic },
			new TrialAction("Two procedures are one treatment over several visits",x => ArrangeTwo(x,ProcStat.TP),
				x => ProcMultiVisits.CreateGroup(new List<Procedure> { Get(x,"procedurelog"),Get(x,"second") })),
			new TrialAction("Two procedures are no longer one treatment",x => {
				ArrangeTwo(x,ProcStat.TP);
				ProcMultiVisits.CreateGroup(new List<Procedure> { Get(x,"procedurelog"),Get(x,"second") });
			},x => {
				x.Windows[nameof(FormMultiVisitGroup)]=form => Press(form,"butUngroup_Click");
				System.Data.DataTable table=DataCore.GetTable("SELECT ProcNum FROM procedurelog WHERE ProcNum IN("+POut.Long(x.Keys["procedurelog"])+","+POut.Long(x.Keys["second"])+") ORDER BY ProcNum");
				using FormMultiVisitGroup formMultiVisitGroup=new FormMultiVisitGroup { GridTitle="Progress Notes",ListGridColumns=new List<GridColumn> { new GridColumn("Procedure",80) },
					ListDataRows=table.Select().ToList(),FuncBuildGridRow=y => new GridRow(y["ProcNum"].ToString()) { Tag=y } };
				formMultiVisitGroup.ShowDialog();
			}),
			new TrialAction("The dates of earlier treatment go into the insurance history",x => {
				ArrangeTwo(x,ProcStat.TP);
				InsuranceT.AddInsurance(Patients.GetPat(x.Keys["patient"]),"Example Carrier");
			},x => {
				Patient patient=Patients.GetPat(x.Keys["patient"]);
				InsSub insSub=InsSubs.GetOne(PatPlans.Refresh(patient.PatNum)[0].InsSubNum);
				InsHistCategory insHistCategory=InsHistCategories.GetAll().First();
				List<string> listMessages=InsHistDates.ApplyActions(patient,insSub,
					new List<InsHistAction> { new InsHistAction { InsHistCategory=insHistCategory,ActionType=InsHistActionType.Insert,DateNew=DateTime.Today.AddMonths(-7) } },new List<ClaimProc>());
				x.Say("Messages",string.Join("; ",listMessages));
			}),
			#endregion Several at once

			#region Ortho cases
			new TrialAction("An ortho case is added",ArrangeOrtho,x => {
				x.Windows[nameof(FormOrthoCase)]=form => {
					TypeOrthoCase(form);
					Press(form,"ButSave_Click");
				};
				using FormOrthoCase formOrthoCase=new FormOrthoCase(true,Patients.GetPat(x.Keys["patient"]));
				x.Say("Closed with",formOrthoCase.ShowDialog());
			}),
			new TrialAction("The fee of an ortho case is changed",ArrangeOrthoCase,x => EditOrthoCase(x,form => {
				TypeOrthoFees(form,"5500","4500");
				Press(form,"ButSave_Click");
			})),
			new TrialAction("An ortho case is closed",ArrangeOrthoCase,x => EditOrthoCase(x,form => Press(form,"ButCloseOrthoCase_Click"))),
			new TrialAction("An earlier ortho case is the active one again",x => {
				ArrangeOrthoCase(x);
				x.Keys["second"]=OrthoCaseT.CreateOrthoCase(x.Keys["patient"],4000,0,0,4000,DateTime.Today.AddDays(-5),false,DateTime.Today.AddMonths(12),0,800,200);
				DataCore.NonQ("UPDATE orthocase SET IsActive=0 WHERE OrthoCaseNum="+POut.Long(x.Keys["orthocase"]));
			},x => x.Say("Ortho cases",OrthoCases.Activate(OrthoCases.GetOne(x.Keys["orthocase"]),x.Keys["patient"]).Count)),
			new TrialAction("An ortho case is deleted",ArrangeOrthoCase,x => EditOrthoCase(x,form => Press(form,"ButDeleteOrthoCase_Click"))),
			#endregion Ortho cases

			#region Procedure codes
			new TrialAction("A procedure code is added",x => { },x => {
				x.Windows[nameof(FormProcCodeNew)]=form => {
					Type(form,"textNewCode","D9TR1");
					Type(form,"textDescription","Example treatment");
					Type(form,"textAbbreviation","Ex");
					Press(form,"butOK_Click");
				};
				using FormProcCodeNew formProcCodeNew=new FormProcCodeNew();
				x.Say("Closed with",formProcCodeNew.ShowDialog());
				DataValid.SetInvalid(InvalidType.ProcCodes);//the list of codes does, when it is closed
			}) { User=TrialUser.Administrator,Permission=EnumPermType.ProcCodeEdit },
			new TrialAction("A procedure code is changed",x => x.Keys["procedurecode"]=ProcedureCodes.GetCodeNum(CROWN),x => {
				x.Windows[nameof(FormProcCodeEdit)]=form => {
					Type(form,"textLaymanTerm","Crown");
					Set(form,"_stringBuilderTime",new System.Text.StringBuilder("//XXXX//"));
					Press(form,"butSave_Click");
				};
				using FormProcCodeEdit formProcCodeEdit=new FormProcCodeEdit(ProcedureCodes.GetProcCodeFromDb(x.Keys["procedurecode"]));
				x.Say("Closed with",formProcCodeEdit.ShowDialog());
			}) { User=TrialUser.Administrator,Permission=EnumPermType.ProcCodeEdit },
			new TrialAction("A procedure code gets a note of one provider",ArrangeCodeNote,x => EditCodeNote(x,MakeCodeNote(x),true,form => Press(form,"butSave_Click"))) {
				User=TrialUser.Administrator,Permission=EnumPermType.ProcCodeEdit },
			new TrialAction("The note of a procedure code is changed",ArrangeCodeNoteThere,x => EditCodeNote(x,GetCodeNote(x),false,form => {
				Type(form,"textNote","Shade [[Shade]], temporary crown placed.");
				Press(form,"butSave_Click");
			})) { User=TrialUser.Administrator,Permission=EnumPermType.ProcCodeEdit },
			new TrialAction("The note of a procedure code is deleted",ArrangeCodeNoteThere,x => EditCodeNote(x,GetCodeNote(x),false,form => Press(form,"butDelete_Click"))) {
				User=TrialUser.Administrator,Permission=EnumPermType.ProcCodeEdit },
			new TrialAction("A code group is added and another renamed",x => { },x => {
				x.Windows[nameof(FormCodeGroups)]=form => {
					List<CodeGroup> listCodeGroups=Get<List<CodeGroup>>(form,"_listCodeGroups");
					listCodeGroups[0].GroupName+=" (all)";
					listCodeGroups.Add(new CodeGroup { GroupName="Crowns of the trial",ProcCodes="D2740,D2750",ItemOrder=listCodeGroups.Max(y => y.ItemOrder)+1 });
					Press(form,"FillGrid");//as Add does: it puts the hidden ones last
					Press(form,"butSave_Click");
				};
				using FormCodeGroups formCodeGroups=new FormCodeGroups();
				x.Say("Closed with",formCodeGroups.ShowDialog());
			}) { User=TrialUser.Administrator,Permission=SETUP },
			new TrialAction("The code groups are set back to the usual ones",x => { },x => {
				x.Windows[nameof(InputBox)]=form => Press(form,"butOK_Click");
				RunCodeTool("checkCodeGroups",x);
			}) { User=TrialUser.Administrator,Permission=EnumPermType.SecurityAdmin },
			new TrialAction("The temporary codes are cleared",x => ProcedureCodes.Insert(new ProcedureCode { ProcCode="T1234",Descript="Temporary",AbbrDesc="T",ProcTime="/X/",
				ProcCat=Defs.GetDefsForCategory(DefCat.ProcCodeCats,true).First().DefNum }),x => RunCodeTool("checkTcodes",x)) {
				User=TrialUser.Administrator,Permission=EnumPermType.SecurityAdmin },
			new TrialAction("A provider's work goes to another provider",x => {
				x.Keys["provider"]=ProviderT.CreateProvider("TRPF");
				x.Keys["into"]=ProviderT.CreateProvider("TRPG");
				ArrangeTwo(x,ProcStat.C);
				DataCore.NonQ("UPDATE procedurelog SET ProvNum="+POut.Long(x.Keys["provider"])+" WHERE PatNum="+POut.Long(x.Keys["patient"]));
			},x => {
				x.Windows[nameof(FormProviderMerge)]=form => {
					foreach((string end,string key) in new[] { ("From","provider"),("Into","into") }) {
						Provider provider=Providers.GetProv(x.Keys[key]);
						Get<Control>(form,"textAbbr"+end).Text=provider.Abbr;
						Get<Control>(form,"textProvNum"+end).Text=provider.ProvNum.ToString();
						Get<Control>(form,"textNpi"+end).Text=provider.NationalProvID;
						Get<Control>(form,"textFullName"+end).Text=provider.FName+" "+provider.LName;
					}
					Press(form,"CheckUIState");
					Press(form,"butMerge_Click");
				};
				using FormProviderMerge formProviderMerge=new FormProviderMerge();
				formProviderMerge.ShowDialog();
			}) { User=TrialUser.Administrator,Permission=EnumPermType.ProviderMerge },
			#endregion Procedure codes
		};

		#region Rows
		private static Procedure Get(TrialContext trialContext,string key) {
			return Procedures.GetOneProc(trialContext.Keys[key],true);
		}

		private static void ArrangePatient(TrialContext trialContext) {
			PrefT.UpdateBool(PrefName.AllowSettingProcsComplete,true);
			trialContext.Keys["patient"]=Rows.NewPatient().PatNum;
		}

		///<summary>As FormOrthoAutoClaims.butGenerateClaims_Click before the claim is made; the claim itself is the claims' (ClaimsOutsideRouted).</summary>
		private static Procedure MakeOrthoAuto(TrialContext trialContext) {
			Patient patient=Patients.GetPat(trialContext.Keys["patient"]);
			return Procedures.CreateOrthoAutoProcsForPat(patient.PatNum,ProcedureCodes.GetCodeNum("D8670"),patient.PriProv,patient.ClinicNum,DateTime.Today);
		}

		private static void ArrangeTwo(TrialContext trialContext,ProcStat procStat) {
			Patient patient=Rows.NewPatient();
			trialContext.Keys["patient"]=patient.PatNum;
			trialContext.Keys["procedurelog"]=ProcedureT.CreateProcedure(patient,CROWN,procStat,"3",1200).ProcNum;
			trialContext.Keys["second"]=ProcedureT.CreateProcedure(patient,FILLING,procStat,"14",200).ProcNum;
		}

		private static void Lock(TrialContext trialContext,string key) {
			DataCore.NonQ("UPDATE procedurelog SET IsLocked=1 WHERE ProcNum="+POut.Long(trialContext.Keys[key]));
		}

		private static void ArrangeGroupNote(TrialContext trialContext) {
			ArrangeTwo(trialContext,ProcStat.C);
			trialContext.Keys["group"]=GroupNoteL.Insert(trialContext.Keys["patient"],new List<Procedure> { Get(trialContext,"procedurelog"),Get(trialContext,"second") },out _).ProcNum;
		}

		private static void ArrangeOrtho(TrialContext trialContext) {
			PrefT.UpdateBool(PrefName.OrthoCaseInfoInOrthoChart,true);
			trialContext.Keys["patient"]=Rows.NewPatient().PatNum;
		}

		private static void ArrangeOrthoCase(TrialContext trialContext) {
			ArrangeOrtho(trialContext);
			trialContext.Keys["orthocase"]=OrthoCaseT.CreateOrthoCase(trialContext.Keys["patient"],5000,0,0,5000,DateTime.Today.AddDays(-10),true,DateTime.Today.AddMonths(18),0,1000,200);
		}

		private static void ArrangeCodeNote(TrialContext trialContext) {
			trialContext.Keys["procedurecode"]=ProcedureCodes.GetCodeNum(CROWN);
			trialContext.Keys["provider"]=PrefC.GetLong(PrefName.PracticeDefaultProv);
		}

		private static void ArrangeCodeNoteThere(TrialContext trialContext) {
			ArrangeCodeNote(trialContext);
			trialContext.Keys["proccodenote"]=ProcCodeNotes.Insert(MakeCodeNote(trialContext));
		}

		private static ProcCodeNote GetCodeNote(TrialContext trialContext) {
			return ProcCodeNotes.GetList(trialContext.Keys["procedurecode"]).Single(x => x.ProcCodeNoteNum==trialContext.Keys["proccodenote"]);
		}

		private static ProcCodeNote MakeCodeNote(TrialContext trialContext) {
			return new ProcCodeNote { CodeNum=trialContext.Keys["procedurecode"],ProvNum=trialContext.Keys["provider"],Note="Shade [[Shade]].",ProcTime="//XX//",ProcStatus=ProcStat.C };
		}
		#endregion Rows

		#region Clicks
		private static void EditCodeNote(TrialContext trialContext,ProcCodeNote procCodeNote,bool isNew,Action<Form> action) {
			trialContext.Windows[nameof(FormProcCodeNoteEdit)]=action;
			using FormProcCodeNoteEdit formProcCodeNoteEdit=new FormProcCodeNoteEdit(false) { ProcCodeNoteCur=procCodeNote,IsNew=isNew };
			trialContext.Say("Closed with",formProcCodeNoteEdit.ShowDialog());
		}

		///<summary>One tool of Procedure Code Tools.</summary>
		private static void RunCodeTool(string checkBox,TrialContext trialContext) {
			trialContext.Windows[nameof(FormProcTools)]=form => {
				Press(form,"butUncheck_Click");
				Get<OpenPmsDental.UI.CheckBox>(form,checkBox).Checked=true;
				Press(form,"butRun_Click");
			};
			using FormProcTools formProcTools=new FormProcTools();
			trialContext.Say("Closed with",formProcTools.ShowDialog());
		}

		///<summary>The status is chosen, the teeth are clicked and the code is typed.</summary>
		///<summary>Saved, and the patient's first procedure, so it sets the date of the first visit.</summary>
		private static void EnterCrown(TrialContext trialContext) {
			trialContext.Windows[nameof(FormProcEdit)]=form => {
				Type(form,"textTooth","30");
				Press(form,"butSave_Click");
			};
			trialContext.Say("First visit before",Patients.GetPat(trialContext.Keys["patient"]).DateFirstVisit.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture));
			EnterInChart(trialContext,"radioEntryTP",CROWN);
			trialContext.Say("First visit after",Patients.GetPat(trialContext.Keys["patient"]).DateFirstVisit.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture));
		}

		private static void EnterInChart(TrialContext trialContext,string radioStatus,string procCode,params string[] arrayTeeth) {
			ChartHost.InChart(trialContext.Keys["patient"],controlChart => {
				Get<RadioButton>(controlChart,radioStatus).Checked=true;
				object toothChartRelay=Get<object>(controlChart,"_toothChartRelay");
				foreach(string tooth in arrayTeeth) {
					toothChartRelay.GetType().GetMethod("SetSelected",new[] { typeof(string),typeof(bool) })!.Invoke(toothChartRelay,new object[] { tooth,true });
				}
				Get<Control>(controlChart,"textProcCode").Text=procCode;
				Press(controlChart,"butOK_Click");
			});
		}

		private static void EditProcedure(TrialContext trialContext,Action<Form> action) {
			trialContext.Windows[nameof(FormProcEdit)]=action;
			long patNum=trialContext.Keys["patient"];
			using FormProcEdit formProcEdit=new FormProcEdit(Get(trialContext,"procedurelog"),Patients.GetPat(patNum),Patients.GetFamily(patNum));
			trialContext.Say("Closed with",formProcEdit.ShowDialog());
		}

		private static void EditGroupNote(TrialContext trialContext,Action<Form> action) {
			trialContext.Windows[nameof(FormProcGroup)]=action;
			using FormProcGroup formProcGroup=new FormProcGroup { ProcedureGroup=Get(trialContext,"group"),ListProcGroupItems=ProcGroupItems.GetForGroup(trialContext.Keys["group"]),
				ListProcedures=new List<Procedure> { Get(trialContext,"procedurelog"),Get(trialContext,"second") } };
			trialContext.Say("Closed with",formProcGroup.ShowDialog());
		}

		private static void EditOrthoCase(TrialContext trialContext,Action<Form> action) {
			trialContext.Windows[nameof(FormOrthoCase)]=action;
			using FormOrthoCase formOrthoCase=new FormOrthoCase(false,Patients.GetPat(trialContext.Keys["patient"]),OrthoCases.GetOne(trialContext.Keys["orthocase"]));
			trialContext.Say("Closed with",formOrthoCase.ShowDialog());
		}

		private static void TypeOrthoCase(Form form) {
			Get<OpenPmsDental.UI.CheckBox>(form,"checkIsTransfer").Checked=true;
			Type(form,"textBandingDate",DateTime.Today.AddDays(-10).ToShortDateString());
			Type(form,"textExpectedDebondDate",DateTime.Today.AddMonths(18).ToShortDateString());
			TypeOrthoFees(form,"5000","4000");
		}

		///<summary>Another total empties the amounts below it, so all of them are typed.</summary>
		private static void TypeOrthoFees(Form form,string total,string visits) {
			foreach((string control,string amount) in new[] { ("textTotalFee",total),("textPatientFee",total),("textDebondAmount","1000"),("textAllVisitsAmount",visits),("textVisitAmount","200") }) {
				Type(form,control,amount);
				Press(form,"T"+control.Substring(1)+"_Leave");
			}
		}
		#endregion Clicks
	}
}
