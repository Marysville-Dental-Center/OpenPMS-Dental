// The setup lists area, part 3: the merges, resets and imports, what is saved for a computer or a plan, and the checks of Database Maintenance that fix its tables.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Runtime.ExceptionServices;
using System.Windows.Forms;
using CodeBase;
using ImagingCapture.Settings;
using OpenDentalImaging;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using static ApiTrialTests.Actions.InsuranceSetupRows;
using static ApiTrialTests.Actions.SetupListsActions;
using static ApiTrialTests.WindowParts;
using Crud=OpenPmsDentalBusiness.Crud;

namespace ApiTrialTests.Actions {
	public static class SetupListsOtherActions {
		private const string COMPUTER="EXAMPLE-PC";
		///<summary>A key that no row has.</summary>
		private const string GONE="987654321";
		///<summary>A place among the buttons of the signals that no button of the start has.</summary>
		private const int PLACE_BUTTON=33;

		public static readonly TrialAction[] Actions=new[] {
			#region Merges, resets, imports
			MakeSetup("Two billing types are merged",EnumPermType.DefEdit,x => {
				ArrangeTwoDefinitions(x,DefCat.BillingTypes);
				Patient patient=Rows.NewPatient();
				Patient patientOld=patient.Copy();
				patient.BillingType=x.Keys["from"];
				Patients.Update(patient,patientOld);
			},x => Show(x,new FormBillingTypeMerge(),form => Merge(x,form))),
			MakeSetup("Two image categories are merged",EnumPermType.DefEdit,x => ArrangeTwoDefinitions(x,DefCat.ImageCats),x => Show(x,new FormImageCatMerge(),form => Merge(x,form))),
			MakeSetup("The auto codes are set to the default",EnumPermType.SecurityAdmin,x => { },x => RunTool(x,"checkAutocodes")),
			MakeSetup("The procedure buttons are set to the default",EnumPermType.SecurityAdmin,x => { },x => RunTool(x,"checkProcButtons")),
			MakeSetup("Auto notes are imported",EnumPermType.AutoNoteQuickNoteEdit,x => { },x => {
				(int countAutoNotes,int countAutoNoteControls)=AutoNotes.Import(new TransferableAutoNotes(
					new List<SerializableAutoNote> { new SerializableAutoNote { AutoNoteName="Example Note",MainText="Used [Prompt:\"Example Shade\"]." } },
					new List<SerializableAutoNoteControl> { new SerializableAutoNoteControl { Descript="Example Shade",ControlType="Text",ControlLabel="Which shade?",ControlOptions="" } }));
				x.Say("Imported",countAutoNotes+", "+countAutoNoteControls);
			}),
			#endregion Merges, resets, imports
			#region Auto notes, signals, scheduled processes
			MakeSetup("An auto note is added",EnumPermType.AutoNoteQuickNoteEdit,x => { },x => Show(x,new FormAutoNoteEdit { IsNew=true,AutoNoteCur=new AutoNote() },form => {
				Type(form,"textBoxAutoNoteName","Example Crown Note");
				Type(form,"textMain","Prepared for a crown.");
				Press(form,"butSave_Click");
			})),
			MakeSetup("An auto note is added with procedure codes",EnumPermType.AutoNoteQuickNoteEdit,x => { },x => Show(x,new FormAutoNoteEdit { IsNew=true,AutoNoteCur=new AutoNote() },form => {
				Type(form,"textBoxAutoNoteName","Example Filling Note");
				Type(form,"textMain","Placed a filling.");
				Type(form,"textProcCodes","d2330-D2394,D2950");
				Press(form,"butSave_Click");
			})),
			MakeSetup("An auto note is changed",EnumPermType.AutoNoteQuickNoteEdit,ArrangeAutoNote,x => EditAutoNote(x,form => {
				Type(form,"textMain","Prepared for a crown and took an impression.");
				Press(form,"butSave_Click");
			})),
			MakeSetup("An auto note gets other procedure codes",EnumPermType.AutoNoteQuickNoteEdit,ArrangeAutoNote,x => EditAutoNote(x,form => {
				Type(form,"textProcCodes","D2750");
				Press(form,"butSave_Click");
			})),
			MakeSetup("An auto note is deleted",EnumPermType.AutoNoteQuickNoteEdit,ArrangeAutoNote,x => EditAutoNote(x,form => Press(form,"butDelete_Click"))),
			MakeSetup("An auto note is moved to a category",EnumPermType.AutoNoteQuickNoteEdit,x => {
				ArrangeAutoNote(x);
				x.Keys["definition"]=NewDefinition(DefCat.AutoNoteCats,"Example Notes","");
			},x => {
				AutoNotes.UpdateCategory(x.Keys["autonote"],x.Keys["definition"]);//as the tree of Auto Notes does when a note is dropped on a category
				DataValid.SetInvalid(InvalidType.AutoNotes);
			}),
			MakeSetup("A prompt of the auto notes is added",EnumPermType.AutoNoteQuickNoteEdit,x => { },
				x => Show(x,new FormAutoNoteControlEdit { IsNew=true,AutoNoteControlCur=new AutoNoteControl() },form => {
				Type(form,"textBoxControlDescript","Example Shade");
				Type(form,"textBoxControlLabel","Which shade?");
				Get<dynamic>(form,"comboType").SelectedIndex=0;
				Press(form,"butSave_Click");
			})),
			MakeSetup("An old prompt of the auto notes is changed",EnumPermType.AutoNoteQuickNoteEdit,x => { },
				x => Show(x,new FormAutoNoteControlEdit { AutoNoteControlCur=Crud.AutoNoteControlCrud.SelectOne(x.Keys["autonotecontrol"]) },form => {
				Type(form,"textBoxControlLabel","Which shade is it?");
				Press(form,"butSave_Click");
			})).On("autonotecontrol"),
			MakeSetup("A prompt of the auto notes is deleted",EnumPermType.AutoNoteQuickNoteEdit,
				x => x.Keys["autonotecontrol"]=AutoNoteControls.Insert(new AutoNoteControl { Descript="Example Shade Two",ControlType="Text",ControlLabel="Which shade?",ControlOptions="" }),
				x => Show(x,new FormAutoNoteControlEdit { AutoNoteControlCur=Crud.AutoNoteControlCrud.SelectOne(x.Keys["autonotecontrol"]) },form => Press(form,"butDelete_Click"))),
			Setup("A button of the signals is added",x => { },x => Show(x,new FormSigButDefEdit(new SigButDef { ButtonIndex=PLACE_BUTTON,ComputerName="" }) { IsNew=true },form => {
				Type(form,"textButtonText","Example Button");
				Press(form,"butSave_Click");
			})),
			Setup("A button of the signals is deleted",x => x.Keys["sigbutdef"]=SigButDefs.Insert(new SigButDef { ButtonText="Example Button",ButtonIndex=PLACE_BUTTON,ComputerName="" }),
				x => Show(x,new FormSigButDefEdit(Crud.SigButDefCrud.SelectOne(x.Keys["sigbutdef"])),form => Press(form,"butDelete_Click"))),
			Setup("A scheduled process is added",x => { },x => Show(x,new FormScheduledProcessesEdit(new ScheduledProcess { IsNew=true }),form => {
				Get<dynamic>(form,"comboScheduledAction").SetSelectedEnum(ScheduledActionEnum.RecallSync);
				Get<dynamic>(form,"comboFrequency").SetSelectedEnum(FrequencyToRunEnum.Daily);
				Type(form,"textTimeToRun","5:10 AM");
				Press(form,"butSave_Click");
			})),
			Setup("A scheduled process is changed",ArrangeScheduledProcess,x => Show(x,new FormScheduledProcessesEdit(Crud.ScheduledProcessCrud.SelectOne(x.Keys["scheduledprocess"])),form => {
				Type(form,"textTimeToRun","6:20 AM");
				Press(form,"butSave_Click");
			})),
			Setup("A scheduled process is deleted",ArrangeScheduledProcess,
				x => Show(x,new FormScheduledProcessesEdit(Crud.ScheduledProcessCrud.SelectOne(x.Keys["scheduledprocess"])),form => Press(form,"butDeleteSchedProc_Click"))),
			#endregion Auto notes, signals, scheduled processes
			#region Computers, imaging devices, image presets
			Setup("The other computers are told to close",ArrangeComputer,x => Computers.ShutDownOthers(ODEnvironment.MachineName)),
			Make("The program tells that this computer has stopped",EnumPermType.None,x => {
				ArrangeComputer(x);
				DataCore.NonQ("UPDATE computer SET LastHeartBeat=NOW() WHERE ComputerNum="+POut.Long(x.Keys["computer"]));
			},x => Computers.ClearHeartBeat(COMPUTER)),
			Make("The settings of another computer are changed",EnumPermType.GraphicsEdit,ArrangeComputer,x => {
				ComputerPref computerPref=Crud.ComputerPrefCrud.SelectOne(x.Keys["computerpref"]);
				ComputerPref computerPrefOld=computerPref.Copy();
				computerPref.TaskKeepListHidden=true;
				computerPref.TaskDock=1;
				x.Say("Changed",ComputerPrefs.Update(computerPref,computerPrefOld));
			}).Idle("only computerpref changes, which is compared but not counted"),
			Setup("An imaging device is added",x => { },x => {
				x.Windows[nameof(FormImagingDeviceEdit)]=form => {
					Type(form,"textDescription","Example Sensor");
					Type(form,"textComputerName",COMPUTER);
					Press(form,"butSave_Click");
				};
				Show(x,new FormImagingDevices(),form => Press(form,"butAdd_Click"));
			}),
			Setup("An imaging device is changed",ArrangeImagingDevice,x => EditImagingDevice(x,form => {
				Type(form,"textDescription","Example Sensor Two");
				Press(form,"butSave_Click");
			})),
			Setup("An imaging device is deleted",ArrangeImagingDevice,x => EditImagingDevice(x,form => Press(form,"butDelete_Click"))),
			MakeSetup("A preset of the images is added",EnumPermType.ImageAdjustPresets,x => { },x => InPresets(x,controlImageEnhance => {
				NamePreset(x,"Example Preset");
				Set(controlImageEnhance,"_document",new Document());//the button is on while an image is shown
				Press(controlImageEnhance,"EnableControls");
				Press(controlImageEnhance,"butSavePreset_Click");
			})),
			MakeSetup("A preset of the images is renamed",EnumPermType.ImageAdjustPresets,ArrangePreset,x => InPresets(x,controlImageEnhance => {
				NamePreset(x,"Example Preset Two");
				Press(controlImageEnhance,"RenamePreset",ImageAdjustPresets.GetAll().First(y => y.ImageAdjustPresetNum==x.Keys["imageadjustpreset"]));
			})),
			MakeSetup("A preset of the images takes the settings of the window",EnumPermType.ImageAdjustPresets,ArrangePreset,x => InPresets(x,controlImageEnhance =>
				Press(controlImageEnhance,"UpdatePreset",ImageAdjustPresets.GetAll().First(y => y.ImageAdjustPresetNum==x.Keys["imageadjustpreset"])))),
			MakeSetup("A preset of the images is deleted",EnumPermType.ImageAdjustPresets,ArrangePreset,x => InPresets(x,controlImageEnhance =>
				Press(controlImageEnhance,"DeletePreset",ImageAdjustPresets.GetAll().First(y => y.ImageAdjustPresetNum==x.Keys["imageadjustpreset"])))),
			Setup("The capture settings of an imaging device are saved",ArrangeImagingDevice,x => ImagingDeviceSettings.Save(x.Keys["imagingdevice"],
				ImagingDeviceSettings.GetSignature(ImagingDeviceSettings.GetForDevice(x.Keys["imagingdevice"])),
				new List<ImagingDeviceSetting> { new ImagingDeviceSetting { SettingKey="Example",SettingValue="1" } },
				new DeviceSettingsLogEntry { ImagingDeviceNum=x.Keys["imagingdevice"],DeviceDescription="Example Sensor",ComputerName=COMPUTER,DateTimeSaved=DateTime.Today,
					ListChangedKeys=new List<string> { "Example" } }.ToLogText())),
			#endregion Computers, imaging devices, image presets
			#region Messages, languages, plans, program links
			Setup("A message of the HL7 interface gets a note",x => x.Keys["hl7msg"]=HL7Msgs.Insert(new HL7Msg { HL7Status=HL7MessageStatus.InFailed,MsgText="MSH|^~\\&|EXAMPLE",Note="",
				DateTStamp=DateTime.Today }),EditHL7Msg),
			Setup("An old message of the HL7 interface gets a note",x => { },EditHL7Msg).On("hl7msg"),
			Setup("A translation is taken away",x => {
				x.Keys["language"]=Lans.Insert(new Language { ClassType="FormExample",English="Example word to translate",EnglishComments="" });
				x.Keys["languageforeign"]=LanguageForeigns.Insert(new LanguageForeign { ClassType="FormExample",English="Example word to translate",Culture=CultureInfo.CurrentCulture.Name,
					Translation="Palabra de ejemplo",Comments="" });
			},x => Show(x,new FormTranslationEdit(Crud.LanguageCrud.SelectOne(x.Keys["language"]),Crud.LanguageForeignCrud.SelectOne(x.Keys["languageforeign"]),""),form => {
				Type(form,"textTranslation","");
				Press(form,"butSave_Click");//asks, and deletes it
			})),
			Setup("The words of a window are deleted from the translations",x => {
				Lans.Insert(new Language { ClassType="FormExampleGone",English="Example word",EnglishComments="" });
				Lans.RefreshCache();
			},x => {
				Show(x,new FormTranslation("FormExampleGone"),form => {
					Get<GridOD>(form,"gridLan").SetSelected(0,true);
					Press(form,"butDelete_Click");
				});
				x.Say("Words left",DataCore.GetScalar("SELECT COUNT(*) FROM language WHERE ClassType='FormExampleGone'"));
			}).Idle("the rows of words are a note of the trial, so the action says how many are left"),
			Setup("The recall message gets a translation",x => { },x => LanguagePats.UpsertPrefTranslation(PrefName.RecallEmailMessage,"spa","Mensaje de ejemplo para [NameF].")),
			Setup("A procedure is not billed to a plan",ArrangePlan,x => InOverrides(x,"ButDontBill_Click")),
			Setup("The exception of a plan is deleted",x => {
				ArrangePlan(x);
				InsPlanPreferences.UpsertMany(CodeNum("D2740"),InsPlanPrefFKeyType.ProcCodeNoBillIns,new List<long> { x.Keys["plan"] },POut.Enum<NoBillInsOverride>(NoBillInsOverride.DoNotUsuallyBillToIns));
			},x => InOverrides(x,"butDelete_Click")),
			Setup("The button of a program link is hidden for a clinic",ArrangeProgram,x => Show(x,new FormProgramLinkHideClinics(Crud.ProgramCrud.SelectOne(x.Keys["program"]),
				new List<ProgramProperty>(),Clinics.GetForUserod(Security.CurUser)),form => {
				Get<dynamic>(form,"listboxVisibleClinics").SetSelected(0,true);
				Press(form,"butLeft_Click");
				Press(form,"butSave_Click");
			})),
			Setup("A setting of a program link is changed",ArrangeProgram,x => {
				ProgramProperty programProperty=Crud.ProgramPropertyCrud.SelectOne(x.Keys["programproperty"]);
				programProperty.TagOD=programProperty.PropertyValue;//as the list of the program link fills it
				Show(x,new FormProgramProperty { ProgramPopertyCur=programProperty },form => {
					Type(form,"textValue","Example: value 2");
					Press(form,"butSave_Click");
				});
			}),
			MakeSetup("A provider may prescribe with NewCrop",EnumPermType.SecurityAdmin,x => {
				x.Keys["provider"]=UnitTestsCore.ProviderT.CreateProvider("ExNC");
				DataCore.NonQ("UPDATE provider SET NationalProvID='1234567893' WHERE ProvNum="+POut.Long(x.Keys["provider"]));
				Providers.RefreshCache();
			},x => Show(x,new FormErxSetup(),form => {
				GridOD gridOD=Get<GridOD>(form,"gridNewCropProviders");
				Press(form,"gridNewCropProviders_CellDoubleClick",form,new ODGridClickEventArgs(0,gridOD.ListGridRows.FindIndex(y => (string)y.Tag=="1234567893"),MouseButtons.Left));
				Press(form,"butSave_Click");
			})),
			#endregion Messages, languages, plans, program links
			#region Database Maintenance
			Fix(nameof(DatabaseMaintenances.DatesNoZeros),"INSERT INTO equipment (Description,SerialNumber,ModelYear,DatePurchased,DateSold,PurchaseCost,MarketValue,Location,DateEntry) "
				+"VALUES ('Example Light','','','2024-01-02','0000-00-00',0,0,'','2024-01-02')"),
			Fix(nameof(DatabaseMaintenances.AutoCodesDeleteWithNoItems),"INSERT INTO autocode (Description,IsHidden,LessIntrusive) VALUES ('Example Empty Code',0,0)"),
			Fix(nameof(DatabaseMaintenances.ComputerPrefDuplicates),"INSERT INTO computerpref (ComputerName) VALUES ('"+COMPUTER+"'),('"+COMPUTER+"')").Idle("only computerpref changes, which is compared but not counted"),
			Fix(nameof(DatabaseMaintenances.MessageButtonDuplicateButtonIndex),"INSERT INTO sigbutdef (ButtonText,ButtonIndex,SynchIcon,ComputerName) VALUES ('Example A',30,0,''),('Example B',30,0,'')"),
			Fix(nameof(DatabaseMaintenances.ProcButtonItemsDeleteWithInvalidAutoCode),"INSERT INTO procbuttonitem (ProcButtonNum,OldCode,AutoCodeNum,CodeNum,ItemOrder) VALUES (1,'',"+GONE+",0,9)"),
			Fix(nameof(DatabaseMaintenances.QuickPasteNoteWithInvalidCatNum),"INSERT INTO quickpastenote (QuickPasteCatNum,ItemOrder,Note,Abbreviation) VALUES (0,0,'Example note without a list','')"),
			#endregion Database Maintenance
		};

		#region Rows
		private static void ArrangeTwoDefinitions(TrialContext trialContext,DefCat defCat) {
			trialContext.Keys["from"]=NewDefinition(defCat,"Example From","");
			trialContext.Keys["into"]=NewDefinition(defCat,"Example Into","");
		}

		private static void ArrangeComputer(TrialContext trialContext) {
			DataCore.NonQ("DELETE FROM computer WHERE CompName='"+COMPUTER+"'");
			DataCore.NonQ("DELETE FROM computerpref WHERE ComputerName='"+COMPUTER+"'");
			trialContext.Keys["computer"]=Computers.Insert(new Computer { CompName=COMPUTER });
			trialContext.Keys["computerpref"]=ComputerPrefs.Insert(new ComputerPref { ComputerName=COMPUTER });
			Computers.RefreshCache();
		}

		private static void ArrangeImagingDevice(TrialContext trialContext) {
			trialContext.Keys["imagingdevice"]=ImagingDevices.Insert(new ImagingDevice { Description="Example Sensor",ComputerName=COMPUTER,DeviceType=EnumImgDeviceType.TwainRadiograph,TwainName="",
				ItemOrder=900 });
			ImagingDevices.RefreshCache();
		}

		private static void ArrangeScheduledProcess(TrialContext trialContext) {
			trialContext.Keys["scheduledprocess"]=ScheduledProcesses.Insert(new ScheduledProcess { ScheduledAction=ScheduledActionEnum.RecallSync,FrequencyToRun=FrequencyToRunEnum.Daily,
				TimeToRun=DateTime.Today.AddHours(5) });
		}

		private static void ArrangePreset(TrialContext trialContext) {
			trialContext.Keys["imageadjustpreset"]=ImageAdjustPresets.Insert(new ImageAdjustPreset { Description="Example Preset",ItemOrder=900,WindowingMin=10,WindowingMax=240,Gamma=1 });
		}

		private static void ArrangeProgram(TrialContext trialContext) {
			trialContext.Keys["program"]=Programs.Insert(new OpenPmsDentalBusiness.Program { ProgName="",ProgDesc="Example Viewer",Path="C:\\Example\\viewer.exe",CommandLine="",Note="",PluginDllName="",
				ButtonImage="",FileTemplate="",FilePath="",CustErr="" });
			trialContext.Keys["programproperty"]=ProgramProperties.Insert(new ProgramProperty { ProgramNum=trialContext.Keys["program"],PropertyDesc="Example setting",PropertyValue="Example value",
				ComputerName="" });
			Programs.RefreshCache();
			ProgramProperties.RefreshCache();
		}
		#endregion Rows

		#region What staff do
		///<summary>Both windows keep what was picked under the same names.</summary>
		private static void Merge(TrialContext trialContext,Form form) {
			Set(form,"_defNumFrom",trialContext.Keys["from"]);
			Set(form,"_defNumInto",trialContext.Keys["into"]);
			Get<Control>(form,"butMerge").Enabled=true;//on once both are picked
			Press(form,"butMerge_Click");
		}

		private static void RunTool(TrialContext trialContext,string check) {
			trialContext.Answers["Continue?"]=DialogResult.Yes;
			Show(trialContext,new FormProcTools(),form => {
				foreach(string name in new[] { "checkTcodes","checkNcodes","checkCodeImport","checkCodeGroups","checkAutocodes","checkProcButtons","checkApptProcsQuickAdd" }) {
					Get<dynamic>(form,name).Checked=(name==check);
				}
				Press(form,"butRun_Click");
			});
		}

		private static void EditHL7Msg(TrialContext trialContext) {
			Show(trialContext,new FormHL7MsgEdit { HL7MsgCur=Crud.HL7MsgCrud.SelectOne(trialContext.Keys["hl7msg"]) },form => {
				Type(form,"textNote","Looked at, nothing to do.");
				Press(form,"butSave_Click");
			});
		}

		private static void InOverrides(TrialContext trialContext,string button) {
			Show(trialContext,new FormInsPlansOverrides(CodeNum("D2740")),form => {
				Type(form,"textPlanNum",trialContext.Keys["plan"].ToString());
				Press(form,"FillGrid",true);
				Get<GridOD>(form,"gridMain").SetAll(true);
				Press(form,button);
			});
		}

		private static void EditImagingDevice(TrialContext trialContext,Action<Form> action) {
			Show(trialContext,new FormImagingDeviceEdit { ImagingDeviceCur=Crud.ImagingDeviceCrud.SelectOne(trialContext.Keys["imagingdevice"]) },action);
		}

		///<summary>The presets of the Enhance window, without an image.</summary>
		private static void ArrangeAutoNote(TrialContext trialContext) {
			trialContext.Keys["autonote"]=AutoNotes.Insert(new AutoNote { AutoNoteName="Example Crown Note",MainText="Prepared for a crown." });
			AutoNoteProcCodes.Save(trialContext.Keys["autonote"],"D2740");
			AutoNotes.RefreshCache();
		}

		private static void EditAutoNote(TrialContext trialContext,Action<Form> action) {
			trialContext.Answers["Delete this autonote?"]=DialogResult.OK;
			Show(trialContext,new FormAutoNoteEdit { AutoNoteCur=Crud.AutoNoteCrud.SelectOne(trialContext.Keys["autonote"]) },action);
		}

		private static void InPresets(TrialContext trialContext,Action<ControlImageEnhance> action) {
			using ControlImageEnhance controlImageEnhance=new ControlImageEnhance();
			action(controlImageEnhance);
			trialContext.Say("Presets",string.Join(", ",ImageAdjustPresets.GetAll().Select(x => x.Description).Order()));
		}

		private static void NamePreset(TrialContext trialContext,string name) {
			trialContext.Windows[nameof(InputBox)]=form => {
				Get<List<System.Windows.Controls.UserControl>>(form,"ListControls").OfType<WpfControls.UI.TextBox>().First().Text=name;
				Press(form,"butOK_Click");
			};
		}

		private static TrialAction Fix(string check,string command) {
			return Setup("Database Maintenance fixes "+check,x => {
				DataCore.NonQ("SET SESSION sql_mode=''");
				DataCore.NonQ(command);
			},x => {
				MethodInfo methodInfo=typeof(DatabaseMaintenances).GetMethod(check)!;
				try {
					x.Say("The window's text",methodInfo.Invoke(null,methodInfo.GetParameters().Length==2 ? new object[] { true,DbmMode.Fix } : new object[] { true,DbmMode.Fix,0L }));
					DatabaseMaintenances.UpdateDateLastRun(check);//as the window does
				}
				catch(TargetInvocationException ex) when(ex.InnerException!=null) {
					ExceptionDispatchInfo.Capture(ex.InnerException).Throw();
				}
			});
		}
		#endregion What staff do
	}
}
