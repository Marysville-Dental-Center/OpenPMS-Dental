// The setup lists area, part 2: what is saved with its parts in one request: auto codes, automation, chart views, letter merges, mounts, patient fields, procedure buttons,
// prescription templates, required fields, quick paste notes, program links, computers, printers, translations and signals.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using static ApiTrialTests.Actions.InsuranceSetupRows;
using static ApiTrialTests.Actions.SetupListsActions;
using static ApiTrialTests.WindowParts;
using Crud=OpenPmsDentalBusiness.Crud;

namespace ApiTrialTests.Actions {
	public static class SetupListsWholeActions {
		private const string COMPUTER="EXAMPLE-PC";

		public static readonly TrialAction[] Actions=new[] {
			#region Auto codes, procedure buttons
			Setup("An auto code is added",x => FreeCodes(),x => {
				x.Windows[nameof(FormAutoCodeEdit)]=form => {
					Type(form,"textDescript","Example Auto Code");
					AddItem(x,form,"D0140",AutoCondition.Maxillary);
					AddItem(x,form,"D0150",AutoCondition.Mandibular);
					Press(form,"butSave_Click");
				};
				Show(x,new FormAutoCode(),form => Press(form,"butAdd_Click"));
			}),
			Setup("An auto code gets another code",ArrangeAutoCode,x => EditAutoCode(x,form => {
				AddItem(x,form,"D0150");
				Press(form,"butSave_Click");
			})),
			Setup("The change of an auto code is cancelled",ArrangeAutoCode,x => EditAutoCode(x,form => {
				Type(form,"textDescript","Example Auto Code Two");
				form.DialogResult=DialogResult.Cancel;
			})).Idle("the window is cancelled"),
			Setup("An auto code is deleted",ArrangeAutoCode,x => Show(x,new FormAutoCode(),form => {
				Get<dynamic>(form,"listAutoCodes").SelectedIndex=Get<List<AutoCode>>(form,"_listAutoCodes").FindIndex(y => y.AutoCodeNum==x.Keys["autocode"]);
				Press(form,"butDelete_Click");
			})),
			Setup("An old auto code is changed",x => { },x => EditAutoCode(x,form => {
				Type(form,"textDescript","Example Auto Code Two");
				Press(form,"butSave_Click");
			})).On("autocode"),
			Setup("A procedure button is added",x => { },x => {
				x.Windows[nameof(FormProcButtonEdit)]=form => {
					Type(form,"textDescript","Example Button");
					AddCode(form,"D2740");
					Press(form,"butSave_Click");
				};
				InButtons(x,form => Press(form,"butAdd_Click"));
			}),
			Setup("A procedure button is changed",ArrangeProcButton,x => EditProcButton(x,form => {
				Type(form,"textDescript","Example Button Two");
				AddCode(form,"D2750");
				Press(form,"butSave_Click");
			})),
			Setup("A procedure button is moved up",ArrangeProcButton,x => InButtons(x,form => {
				SelectButton(x,form);
				Press(form,"butUp_Click");
			})),
			Setup("A procedure button is deleted",ArrangeProcButton,x => InButtons(x,form => {
				SelectButton(x,form);
				Press(form,"butDelete_Click");
			})),
			Setup("An old procedure button is changed",x => { },x => EditProcButton(x,form => {
				Type(form,"textDescript","Example Button Two");
				Press(form,"butSave_Click");
			})).On("procbutton"),
			#endregion Auto codes, procedure buttons
			#region Automation, chart views, letter merges
			Setup("An automation is added",x => { },x => {
				x.Windows[nameof(FormAutomationEdit)]=form => {
					Type(form,"textDescription","Example Automation");
					Get<dynamic>(form,"comboTrigger").SelectedIndex=(int)EnumAutomationTrigger.PatientOpen;
					PickAction(form,AutomationAction.PopUp);
					Type(form,"textMessage","Ask for the new address.");
					AddCondition(x,form,"40");
					Press(form,"butSave_Click");
				};
				Show(x,new FormAutomation(),form => Press(form,"butAdd_Click"));
			}),
			Setup("An automation gets another condition",ArrangeAutomation,x => EditAutomation(x,form => {
				AddCondition(x,form,"65");
				Press(form,"butSave_Click");
			})),
			Setup("An automation is deleted",ArrangeAutomation,x => EditAutomation(x,form => Press(form,"butDelete_Click"))),
			Setup("An old automation is changed",x => { },x => EditAutomation(x,form => {
				Type(form,"textDescription","Example Automation Two");
				Press(form,"butSave_Click");
			})).On("automation"),
			MakeSetup("A chart view is added",EnumPermType.ChartViewsEdit,x => { },x => EditChartView(x,
				new ChartView { IsNew=true,ItemOrder=ListOrder.GetNext(ChartViews.GetDeepCopy().ConvertAll(y => y.ItemOrder)) },form => {
				Type(form,"textBoxViewDesc","Example View");
				Press(form,"butShowAll_Click");
				Press(form,"butSave_Click");
			})),
			MakeSetup("A chart view is changed",EnumPermType.ChartViewsEdit,ArrangeChartView,x => EditChartView(x,GetChartView(x),form => {
				Type(form,"textBoxViewDesc","Example View Two");
				Press(form,"butSave_Click");
			},SayColumns)),
			MakeSetup("A column of a chart view is taken away",EnumPermType.ChartViewsEdit,ArrangeChartView,x => EditChartView(x,GetChartView(x),form => {
				Get<GridOD>(form,"gridMain").SetSelected(0,true);
				Press(form,"butRight_Click");
				Press(form,"butSave_Click");
			},SayColumns)),
			MakeSetup("A chart view is deleted",EnumPermType.ChartViewsEdit,ArrangeChartView,x => EditChartView(x,GetChartView(x),form => Press(form,"butDelete_Click"))),
			Make("A letter merge is added",EnumPermType.None,x => x.Keys["category"]=NewDefinition(DefCat.LetterMergeCats,"Example Merges",""),
				x => ShowLetterMerge(x,new LetterMerge { Category=x.Keys["category"] },isNew:true,form => {
				Type(form,"textDescription","Example Merge");
				Type(form,"textTemplateName","example.doc");
				Type(form,"textDataFileName","example.txt");
				Get<dynamic>(form,"listPatSelect").SetSelected(1,true);
				Get<dynamic>(form,"listPatSelect").SetSelected(2,true);
				Press(form,"butSave_Click");
			})),
			Make("A letter merge is changed",EnumPermType.None,ArrangeLetterMerge,x => ShowLetterMerge(x,GetLetterMerge(x),isNew:false,form => {
				Type(form,"textDescription","Example Merge Two");
				Get<dynamic>(form,"listPatSelect").SetSelected(2,true);
				Press(form,"butSave_Click");
			})),
			Make("A letter merge is deleted",EnumPermType.None,ArrangeLetterMerge,x => ShowLetterMerge(x,GetLetterMerge(x),isNew:false,form => Press(form,"butDelete_Click"))),
			#endregion Automation, chart views, letter merges
			#region Mounts, patient fields, prescription templates
			Setup("A mount is added",x => { },x => {
				x.Windows[nameof(FormMountDefGenerate)]=form => Press(form,"butOK_Click");//asked at once for a new one
				x.Windows[nameof(FormMountDefEdit)]=form => {
					Type(form,"textDescription","Example Mount");
					Press(form,"butSave_Click");
				};
				Show(x,new FormMountDefs(),form => Press(form,"butAdd_Click"));
			}),
			Setup("A mount gets another slot",ArrangeMount,x => EditMount(x,form => {
				Press(form,"butAdd_Click");//above the mount, to be dragged into it
				List<MountItemDef> listMountItemDefs=Get<List<MountItemDef>>(form,"_listMountItemDefs");
				listMountItemDefs[listMountItemDefs.Count-1].Ypos=0;
				Set(form,"_selectedIndex",listMountItemDefs.Count-1);
				Set(form,"_isMouseDown",true);
				Press(form,"controlDrawing_MouseUp",form,new MouseEventArgs(MouseButtons.Left,1,0,0,0));
				Press(form,"butSave_Click");
			})),
			Setup("A mount is moved up",ArrangeMount,x => InMounts(x,form => Press(form,"butUp_Click"))),
			Setup("A mount is deleted",ArrangeMount,x => EditMount(x,form => Press(form,"butDelete_Click"))),
			Setup("An old mount is changed",x => { },x => EditMount(x,form => {
				Type(form,"textDescription","Example Mount Two");
				Press(form,"butSave_Click");
			})).On("mountdef"),
			Setup("A patient field with a pick list is added",x => { },x => {
				x.Windows[nameof(FormPatFieldDefEdit)]=form => {
					Type(form,"textName","Example Patient Field");
					Get<dynamic>(form,"comboFieldType").SetSelectedEnum(PatFieldType.PickList);
					AddPickItem(x,form,"Yellow");
					Press(form,"butSave_Click");
				};
				Show(x,new FormPatFieldDefs(),form => Press(form,"butAdd_Click"));
			}),
			Setup("A patient field that is in use is renamed",x => {
				ArrangePatField(x);
				PatFields.Insert(new PatField { PatNum=Rows.NewPatient().PatNum,FieldName="Example Patient Field",FieldValue="Red" });
			},x => EditPatField(x,form => {
				Type(form,"textName","Example Patient Field Two");
				Press(form,"butSave_Click");
			})),
			Setup("Two items of a patient field are merged",x => {
				ArrangePatField(x);
				PatFields.Insert(new PatField { PatNum=Rows.NewPatient().PatNum,FieldName="Example Patient Field",FieldValue="Red" });
			},x => EditPatField(x,form => {
				Get<GridOD>(form,"gridPickListItems").SetAll(true);
				Press(form,"butMerge_Click");
				Press(form,"butSave_Click");
			})),
			Setup("A patient field is moved up",ArrangePatField,x => InPatFields(x,form => Press(form,"butUp_Click"))),
			Setup("A patient field is deleted",x => {
				ArrangePatField(x);
				DataCore.NonQ("DELETE FROM patfield WHERE FieldName='Example Patient Field'");
			},x => EditPatField(x,form => Press(form,"buttonDelete_Click"))),
			Setup("A patient field with a value is not deleted",x => {
				ArrangePatField(x);
				DataCore.NonQ("INSERT INTO patfield (PatNum,FieldName,FieldValue) VALUES ("+POut.Long(Rows.NewPatient().PatNum)+",'Example Patient Field','Red')");
			},x => EditPatField(x,form => Press(form,"buttonDelete_Click"))).Idle("the window refuses a field in use"),
			Setup("An old patient field is changed",x => { },x => EditPatField(x,form => {
				Type(form,"textName","Example Patient Field Two");
				Press(form,"butSave_Click");
			})).On("patfielddef"),
			Setup("A prescription template is added",x => { },x => {
				x.Windows[nameof(FormRxDefEdit)]=form => {
					Type(form,"textDrug","Examplicillin 500mg");
					Type(form,"textSig","1 tab three times a day");
					Type(form,"textDisp","21");
					Type(form,"textRefills","0");
					Press(form,"butSave_Click");
				};
				Show(x,new FormRxSetup(),form => Press(form,"butAdd_Click"));
			}),
			Setup("A prescription template is changed",ArrangeRxDefs,x => EditRxDef(x,form => {
				Type(form,"textDisp","30");
				Press(form,"butSave_Click");
			})),
			new TrialAction("A prescription template is deleted",x => {
				ArrangeRxDefs(x);
				x.Kept["rxdef"]=OpenPmsDentalBusiness.Crud.RxDefCrud.SelectOne(x.Keys["rxdef"]);
			},x => EditRxDef(x,form => Press(form,"butDelete_Click"))) { User=TrialUser.Administrator,Permission=EnumPermType.Setup,
				ChangeBack=x => OpenPmsDentalBusiness.Crud.RxDefCrud.Insert((RxDef)x.Kept["rxdef"],true) },//which right is enough depends on the template, so the service looks for it first
			MakeSetup("Two prescription templates are combined",EnumPermType.RxMerge,ArrangeRxDefs,x => {
				x.Windows[nameof(FormRxCombine)]=form => {
					SelectRows(form,"gridMain",y => ((RxDef)y).RxDefNum==x.Keys["rxdef"]);
					Press(form,"butOK_Click");
				};
				Show(x,new FormRxSetup(),form => {
					SelectRows(form,"gridMain",y => ((RxDef)y).RxDefNum==x.Keys["rxdef"] || ((RxDef)y).RxDefNum==x.Keys["other_rxdef"]);
					Press(form,"butCombine_Click");
				});
			}),
			Setup("An old prescription template is changed",x => { },x => EditRxDef(x,form => {
				Type(form,"textDisp","30");
				Press(form,"butSave_Click");
			})).On("rxdef"),
			#endregion Mounts, patient fields, prescription templates
			#region Required fields, field links, display fields, quick paste
			Setup("Two fields become required",x => { },x => Show(x,new FormRequiredFields(),form => {
				Get<dynamic>(form,"listAvailableFields").SetSelected(0,true);
				Get<dynamic>(form,"listAvailableFields").SetSelected(1,true);
				Press(form,"butRight_Click");
			})),
			Setup("A field is no longer required",ArrangeRequiredField,x => Show(x,new FormRequiredFields(),form => {
				Get<GridOD>(form,"gridMain").SetSelected(0,true);
				Press(form,"butLeft_Click");
			})),
			Setup("A patient field is hidden in the Chart",ArrangePatField,x => Show(x,new FormFieldDefLink(FieldLocations.Chart),form => {
				SelectRows(form,"gridDisplayed",y => y is PatFieldDef patFieldDef && patFieldDef.PatFieldDefNum==x.Keys["patfielddef"]);
				Press(form,"butRight_Click");
				Press(form,"butSave_Click");
			})),
			Setup("The columns of Select Patient are changed",x => { },x => Show(x,new FormDisplayFields { DisplayFieldCategoryCur=DisplayFieldCategory.PatientSelect },form => {
				Get<GridOD>(form,"gridMain").SetSelected(1,true);
				Press(form,"butRight_Click");
				Press(form,"butSave_Click");
			})),
			Setup("The columns of Select Patient are set to the default",x => { },x => Show(x,new FormDisplayFields { DisplayFieldCategoryCur=DisplayFieldCategory.PatientSelect },form => {
				Press(form,"butDefault_Click");
				Press(form,"butSave_Click");
			})),
			MakeSetup("A quick paste note is added",EnumPermType.AutoNoteQuickNoteEdit,ArrangeQuickPaste,x => InQuickPaste(x,form => {
				x.Windows[nameof(FrmQuickPasteNoteEdit)]=y => {
					Type(y,"textAbbreviation","exn");
					Type(y,"textNote","Example note.");
					Press(y,"butSave_Click");
				};
				Press(form,"butAddNote_Click");
				Press(form,"butSave_Click");
			},SayNotes)),
			MakeSetup("A category of quick paste notes is deleted",EnumPermType.AutoNoteQuickNoteEdit,ArrangeQuickPaste,x => InQuickPaste(x,form => {
				Press(form,"butDeleteCat_Click");
				Press(form,"butSave_Click");
			},SayNotes)),
			#endregion Required fields, field links, display fields, quick paste
			#region Program links, HL7, computers, printers, translations, signals
			Setup("A program link is added",x => { },x => {
				x.Windows[nameof(FormProgramLinkEdit)]=form => {
					Type(form,"textProgDesc","Example Viewer");
					Type(form,"textPath","C:\\Example\\viewer.exe");
					Type(form,"textCommandLine","[PatNum]");
					Type(form,"textButtonText","Viewer");
					Get<dynamic>(form,"listToolBars").SetSelected(0,true);
					Press(form,"butSave_Click");
				};
				Show(x,new FormProgramLinks(),form => Press(form,"butAdd_Click"));
			}),
			Setup("A program link is changed",ArrangeProgram,x => EditProgram(x,form => {
				Type(form,"textNote","For the example: \"quotes\" and \\.");
				Press(form,"butSave_Click");
			})),
			Setup("A program link gets a path for this computer",ArrangeProgram,x => EditProgram(x,form => {
				Type(form,"textOverride","D:\\Example\\viewer.exe");
				Press(form,"butSave_Click");
			})),
			Setup("A program link is deleted",ArrangeProgram,x => EditProgram(x,form => Press(form,"butDelete_Click"))),
			Setup("An internal HL7 definition is copied",x => { },x => Show(x,new FormHL7Defs(),form => {
				Get<GridOD>(form,"grid1").SetSelected(0,true);
				Press(form,"butCopy_Click");
			})),
			Setup("A computer is deleted",ArrangeComputer,x => InComputers(x,form => Press(form,"butDelete_Click"))),
			Setup("The zoom of a computer is reset",ArrangeComputer,x => InComputers(x,form => Press(form,"butResetZoom_Click"))),
			MakeSetup("A computer gets simple graphics",EnumPermType.GraphicsEdit,ArrangeComputer,x => InComputers(x,form => Press(form,"butSetSimpleGraphics_Click"))),
			Make("The program tells that this computer runs",EnumPermType.None,ArrangeComputer,x => {
				Computers.UpdateHeartBeat(COMPUTER,isStartup:true);
				bool IsRunning() => Crud.ComputerCrud.SelectOne(x.Keys["computer"]).LastHeartBeat.Year>1;
				SpinWait.SpinUntil(IsRunning,TimeSpan.FromSeconds(5));//starting does not wait for the OpenPMS API
				x.Say("Running",IsRunning());
			}),
			Setup("A word gets a translation",ArrangeWordToTranslate,x => Show(x,new FormTranslationEdit(Crud.LanguageCrud.SelectOne(x.Keys["language"]),null,""),SaveTranslation)),
			Setup("An old translation is changed",x => { },x => {
				LanguageForeign languageForeign=Crud.LanguageForeignCrud.SelectOne(x.Keys["languageforeign"]);
				Show(x,new FormTranslationEdit(new Language { ClassType=languageForeign.ClassType,English=languageForeign.English },languageForeign,""),SaveTranslation);
			}).On("languageforeign"),
			Setup("A message of the signals is added",x => { },x => {
				x.Windows[nameof(FormSigElementDefEdit)]=form => {
					Type(form,"textSigText","Example Message");
					Type(form,"textLightRow","3");
					Press(form,"butSave_Click");
				};
				Show(x,new FormMessagingSetup(),form => {
					Get<dynamic>(form,"listMessages").SelectedIndex=0;
					Press(form,"butAdd_Click");
				});
			}),
			Setup("An element of the signals is changed",ArrangeSigElement,x => EditSigElement(x,form => {
				Type(form,"textSigText","Example Message Two");
				Press(form,"butSave_Click");
			})),
			Setup("An element of the signals is deleted",ArrangeSigElement,x => EditSigElement(x,form => Press(form,"butDelete_Click"))),
			Setup("An old button of the signals is changed",x => { },x => Show(x,new FormSigButDefEdit(Crud.SigButDefCrud.SelectOne(x.Keys["sigbutdef"])),form => {
				Type(form,"textButtonText","Example");
				Press(form,"butSave_Click");
			})).On("sigbutdef"),
			#endregion Program links, HL7, computers, printers, translations, signals
		};

		public static readonly TrialRace[] Races=new[] {
			new TrialRace("Two add a code to one auto code",ArrangeAutoCode,x => EditAutoCode(x,form => {
				AddItem(x,form,"D0150");
				Press(form,"butSave_Click");
			}),x => EditAutoCode(x,form => {
				AddItem(x,form,"D0160");
				Press(form,"butSave_Click");
			}),x => x.Say("Codes",string.Join(", ",Crud.AutoCodeItemCrud.SelectMany("SELECT * FROM autocodeitem WHERE AutoCodeNum="+POut.Long(x.Keys["autocode"]))
				.Select(y => ProcedureCodes.GetProcCode(y.CodeNum).ProcCode).Order()))) { User=TrialUser.Administrator,Permission=EnumPermType.Setup },
		};

		#region Rows
		///<summary>The exams' codes are in no auto code: the window that picks a code refuses one that another auto code has.</summary>
		private static void FreeCodes() {
			DataCore.NonQ("DELETE FROM autocodeitem WHERE CodeNum IN("+string.Join(",",new[] { "D0140","D0150","D0160" }.Select(x => POut.Long(CodeNum(x))))+")");
			RefreshAutoCodes();
		}

		private static void ArrangeAutoCode(TrialContext trialContext) {
			FreeCodes();
			trialContext.Keys["autocode"]=AutoCodes.Insert(new AutoCode { Description="Example Auto Code" });
			AutoCodeItems.Insert(new AutoCodeItem { AutoCodeNum=trialContext.Keys["autocode"],CodeNum=CodeNum("D0140"),OldCode="" });
			RefreshAutoCodes();
		}

		private static void RefreshAutoCodes() {
			AutoCodes.RefreshCache();
			AutoCodeItems.RefreshCache();
			AutoCodeConds.RefreshCache();
		}

		///<summary>Two of the first category.</summary>
		private static void ArrangeProcButton(TrialContext trialContext) {
			long category=Defs.GetDefsForCategory(DefCat.ProcButtonCats,true)[0].DefNum;
			foreach(string name in new[] { "Example Button Before","Example Button" }) {
				trialContext.Keys["procbutton"]=ProcButtons.Insert(new ProcButton { Description=name,Category=category,ItemOrder=(name=="Example Button" ? 901 : 900),ButtonImage="" });
				ProcButtonItems.Insert(new ProcButtonItem { ProcButtonNum=trialContext.Keys["procbutton"],CodeNum=CodeNum("D2740"),OldCode="",ItemOrder=1 });
			}
			ProcButtons.RefreshCache();
			ProcButtonItems.RefreshCache();
		}

		private static void ArrangeAutomation(TrialContext trialContext) {
			trialContext.Keys["automation"]=Automations.Insert(new Automation { Description="Example Automation",Autotrigger=EnumAutomationTrigger.PatientOpen,AutoAction=AutomationAction.PopUp,
				MessageContent="Ask for the new address.",ProcCodes="" });
			AutomationConditions.Insert(new AutomationCondition { AutomationNum=trialContext.Keys["automation"],CompareField=AutoCondField.Age,Comparison=AutoCondComparison.GreaterThan,CompareString="40" });
			Automations.RefreshCache();
			AutomationConditions.RefreshCache();
		}

		private static void ArrangeChartView(TrialContext trialContext) {
			trialContext.Keys["chartview"]=ChartViews.Insert(new ChartView { Description="Example View",ItemOrder=900,ObjectTypes=ChartViewObjs.Appointments,ProcStatuses=ChartViewProcStat.C });
			DisplayFields.SaveListForChartView(DisplayFields.GetDefaultList(DisplayFieldCategory.None).Take(3).ToList(),trialContext.Keys["chartview"]);
			ChartViews.RefreshCache();
			DisplayFields.RefreshCache();
		}

		private static void ArrangeLetterMerge(TrialContext trialContext) {
			trialContext.Keys["category"]=NewDefinition(DefCat.LetterMergeCats,"Example Merges","");
			trialContext.Keys["lettermerge"]=LetterMerges.Insert(new LetterMerge { Description="Example Merge",TemplateName="example.doc",DataFileName="example.txt",Category=trialContext.Keys["category"] });
			LetterMergeFields.Insert(new LetterMergeField { LetterMergeNum=trialContext.Keys["lettermerge"],FieldName="LName" });
			LetterMergeFields.RefreshCache();
			LetterMerges.RefreshCache();
		}

		private static void ArrangeMount(TrialContext trialContext) {
			foreach(string name in new[] { "Example Mount Before","Example Mount" }) {
				trialContext.Keys["mountdef"]=MountDefs.Insert(new MountDef { Description=name,ItemOrder=(name=="Example Mount" ? 901 : 900),Width=600,Height=400,ScaleValue="" });
				MountItemDefs.Insert(new MountItemDef { MountDefNum=trialContext.Keys["mountdef"],Width=200,Height=200,ItemOrder=1,ToothNumbers="",TextShowing="" });
			}
			MountDefs.RefreshCache();
		}

		private static void ArrangePatField(TrialContext trialContext) {
			PatFieldDefs.Insert(new PatFieldDef { FieldName="Example Patient Field Before",FieldType=PatFieldType.Text,PickList="",ItemOrder=900 });
			trialContext.Keys["patfielddef"]=PatFieldDefs.Insert(new PatFieldDef { FieldName="Example Patient Field",FieldType=PatFieldType.PickList,PickList="",ItemOrder=901 });
			PatFieldPickItems.Insert(new PatFieldPickItem { PatFieldDefNum=trialContext.Keys["patfielddef"],Name="Red",Abbreviation="",ItemOrder=0 });
			PatFieldPickItems.Insert(new PatFieldPickItem { PatFieldDefNum=trialContext.Keys["patfielddef"],Name="Blue",Abbreviation="",ItemOrder=1 });
			PatFieldDefs.RefreshCache();
			PatFieldPickItems.RefreshCache();
		}

		private static void ArrangeRxDefs(TrialContext trialContext) {
			trialContext.Keys["other_rxdef"]=NewRxDef("20");
			trialContext.Keys["rxdef"]=NewRxDef("21");
		}

		private static long NewRxDef(string disp) {
			return RxDefs.Insert(new RxDef { Drug="Examplicillin 500mg",Sig="1 tab three times a day",Disp=disp,Refills="0",Notes="",PatientInstruction="" });
		}

		private static void ArrangeRequiredField(TrialContext trialContext) {
			trialContext.Keys["requiredfield"]=RequiredFields.Insert(new RequiredField { FieldType=RequiredFieldType.PatientInfo,FieldName=RequiredFieldName.Address });
			RequiredFields.RefreshCache();
		}

		private static void ArrangeQuickPaste(TrialContext trialContext) {
			trialContext.Keys["quickpastecat"]=QuickPasteCats.Insert(new QuickPasteCat { Description="Example Notes",ItemOrder=900,DefaultForTypes="" });
			QuickPasteNotes.Insert(new QuickPasteNote { QuickPasteCatNum=trialContext.Keys["quickpastecat"],Note="A first example.",Abbreviation="exf",ItemOrder=0 });
			QuickPasteCats.RefreshCache();
			QuickPasteNotes.RefreshCache();
		}

		private static void ArrangeProgram(TrialContext trialContext) {
			trialContext.Keys["program"]=Programs.Insert(new OpenPmsDentalBusiness.Program { ProgName="",ProgDesc="Example Viewer",Path="C:\\Example\\viewer.exe",CommandLine="",Note="",PluginDllName="",
				ButtonImage="",FileTemplate="",FilePath="",CustErr="" });
			ToolButItems.Insert(new ToolButItem { ProgramNum=trialContext.Keys["program"],ToolBar=EnumToolBar.ChartModule,ButtonText="Viewer" });
			Programs.RefreshCache();
			ToolButItems.RefreshCache();
		}

		///<summary>One computer of the name: its settings and its zoom are found by it.</summary>
		private static void ArrangeComputer(TrialContext trialContext) {
			DataCore.NonQ("DELETE FROM computer WHERE CompName='"+COMPUTER+"'");
			DataCore.NonQ("DELETE FROM computerpref WHERE ComputerName='"+COMPUTER+"'");
			trialContext.Keys["computer"]=Computers.Insert(new Computer { CompName=COMPUTER });
			trialContext.Keys["computerpref"]=ComputerPrefs.Insert(new ComputerPref { ComputerName=COMPUTER,Zoom=25,GraphicsSimple=DrawingMode.DirectX });
			Computers.RefreshCache();
		}

		private static void ArrangeWordToTranslate(TrialContext trialContext) {
			trialContext.Keys["language"]=Lans.Insert(new Language { ClassType="FormExample",English="Example word",EnglishComments="" });
			Lans.RefreshCache();
		}

		private static void ArrangeSigElement(TrialContext trialContext) {
			trialContext.Keys["sigelementdef"]=SigElementDefs.Insert(new SigElementDef { SigText="Example Message",SigElementType=SignalElementType.Message,ItemOrder=900,Sound="",
				LightColor=System.Drawing.Color.White });
			SigElementDefs.RefreshCache();
		}
		#endregion Rows

		#region What staff do
		private static void AddItem(TrialContext trialContext,Form form,string procCode,AutoCondition? autoCondition=null) {
			trialContext.Windows[nameof(FormAutoItemEdit)]=x => {
				Get<Control>(x,"textADA").Text=procCode;//filled by the list of procedure codes: read only
				if(autoCondition!=null) {
					Get<dynamic>(x,"listConditions").SetSelected((int)autoCondition,true);
				}
				Press(x,"butSave_Click");
			};
			Press(form,"butAdd_Click");
		}

		private static void EditAutoCode(TrialContext trialContext,Action<Form> action) {
			Show(trialContext,new FormAutoCodeEdit { AutoCodeCur=Crud.AutoCodeCrud.SelectOne(trialContext.Keys["autocode"]) },action);
		}

		///<summary>What picking a code in the list of procedure codes leaves in the window.</summary>
		private static void AddCode(Form form,string procCode) {
			List<ProcButtonCodeVisit> listProcButtonCodeVisits=Get<List<ProcButtonCodeVisit>>(form,"_listCodeVisits");
			listProcButtonCodeVisits.Add(new ProcButtonCodeVisit { CodeNum=CodeNum(procCode) });
			Press(form,"FillGridCodes",new int[] { listProcButtonCodeVisits.Count-1 });
		}

		private static void EditProcButton(TrialContext trialContext,Action<Form> action) {
			Show(trialContext,new FormProcButtonEdit(Crud.ProcButtonCrud.SelectOne(trialContext.Keys["procbutton"])),action);
		}

		private static void InButtons(TrialContext trialContext,Action<Form> action) {
			Show(trialContext,new FormProcButtons(),form => {
				Get<dynamic>(form,"listCategories").SelectedIndex=1;//the first is that of the quick buttons
				Press(form,"listCategories_Click");
				action(form);
			});
		}

		private static void SelectButton(TrialContext trialContext,Form form) {
			Get<ListView>(form,"listViewButtons").SelectedIndices.Add(Array.FindIndex(Get<ProcButton[]>(form,"_procButtonArray"),x => x.ProcButtonNum==trialContext.Keys["procbutton"]));
		}

		private static void PickAction(Form form,AutomationAction automationAction) {
			Get<dynamic>(form,"comboAction").SelectedIndex=Get<List<AutomationAction>>(form,"_listAutomationActions").IndexOf(automationAction);
		}

		private static void AddCondition(TrialContext trialContext,Form form,string age) {
			trialContext.Windows[nameof(FormAutomationConditionEdit)]=x => {
				dynamic listCompareField=Get<dynamic>(x,"listCompareField");
				for(int i=0;i<listCompareField.Items.Count;i++) {
					if((string)listCompareField.Items.GetTextShowingAt(i)==nameof(AutoCondField.Age)) {
						listCompareField.SelectedIndex=i;
					}
				}
				Get<dynamic>(x,"listComparison").SelectedIndex=(int)AutoCondComparison.GreaterThan;
				Type(x,"textCompareString",age);
				Press(x,"butSave_Click");
			};
			Press(form,"butAdd_Click");
		}

		private static void EditAutomation(TrialContext trialContext,Action<Form> action) {
			Show(trialContext,new FormAutomationEdit(Crud.AutomationCrud.SelectOne(trialContext.Keys["automation"])),action);
		}

		private static ChartView GetChartView(TrialContext trialContext) {
			return Crud.ChartViewCrud.SelectOne(trialContext.Keys["chartview"]);
		}

		private static void EditChartView(TrialContext trialContext,ChartView chartView,Action<Form> action,Action<TrialContext>? actionSay=null) {
			Show(trialContext,new FormChartView { ChartViewCur=chartView },action);
			actionSay?.Invoke(trialContext);
		}

		private static LetterMerge GetLetterMerge(TrialContext trialContext) {
			return Crud.LetterMergeCrud.SelectOne(trialContext.Keys["lettermerge"]);
		}

		private static void ShowLetterMerge(TrialContext trialContext,LetterMerge letterMerge,bool isNew,Action<Form> action) {
			Show(trialContext,new FormLetterMergeEdit(letterMerge) { IsNew=isNew },action);
		}

		private static void InMounts(TrialContext trialContext,Action<Form> action) {
			Show(trialContext,new FormMountDefs(),form => {
				Get<dynamic>(form,"listBoxMain").SelectedIndex=Get<List<MountDef>>(form,"_listMountDefs").FindIndex(x => x.MountDefNum==trialContext.Keys["mountdef"]);
				action(form);
			});
		}

		private static void EditMount(TrialContext trialContext,Action<Form> action) {
			trialContext.Windows[nameof(FormMountDefEdit)]=action;
			InMounts(trialContext,form => Press(form,"listMain_DoubleClick"));
		}

		private static void AddPickItem(TrialContext trialContext,Form form,string name) {
			trialContext.Windows[nameof(FrmPatFieldPickItem)]=x => {
				Type(x,"textName",name);
				Press(x,"butSave_Click");
			};
			Press(form,"butAdd_Click");
		}

		private static void InPatFields(TrialContext trialContext,Action<Form> action) {
			Show(trialContext,new FormPatFieldDefs(),form => {
				SelectRows(form,"gridMain",x => ((PatFieldDef)x).PatFieldDefNum==trialContext.Keys["patfielddef"]);
				action(form);
			});
		}

		private static void EditPatField(TrialContext trialContext,Action<Form> action) {
			trialContext.Windows[nameof(FormPatFieldDefEdit)]=action;
			InPatFields(trialContext,form => Press(form,"gridMain_CellDoubleClick",form,Click(0,Get<GridOD>(form,"gridMain").GetSelectedIndex())));
		}

		private static void EditRxDef(TrialContext trialContext,Action<Form> action) {
			Show(trialContext,new FormRxDefEdit(Crud.RxDefCrud.SelectOne(trialContext.Keys["rxdef"])),action);
		}

		///<summary>The notes in the order that staff see: their places are other numbers through the API.</summary>
		private static void SayNotes(TrialContext trialContext) {
			trialContext.Say("Notes",string.Join(" ",Crud.QuickPasteNoteCrud.SelectMany("SELECT quickpastenote.* FROM quickpastenote LEFT JOIN quickpastecat USING(QuickPasteCatNum) "
				+"ORDER BY quickpastecat.ItemOrder,quickpastecat.Description,quickpastenote.ItemOrder").Select(x => x.Abbreviation+"/"+x.Note)));
		}

		///<summary>The columns in the order that staff see: their rows are others through the API.</summary>
		private static void SayColumns(TrialContext trialContext) {
			trialContext.Say("Columns",string.Join(" ",Crud.DisplayFieldCrud.SelectMany("SELECT * FROM displayfield WHERE ChartViewNum="+POut.Long(trialContext.Keys["chartview"])
				+" ORDER BY ItemOrder").Select(x => x.InternalName+"/"+x.Description+"/"+x.ColumnWidth)));
		}

		private static void InQuickPaste(TrialContext trialContext,Action<Form> action,Action<TrialContext> actionSay) {
			InWpf(trialContext,new FrmQuickPaste(),form => {
				Get<WpfControls.UI.ListBox>(form,"listCat").SelectedIndex=
					Get<List<QuickPasteCat>>(form,"_listQuickPasteCats").FindIndex(x => x.QuickPasteCatNum==trialContext.Keys["quickpastecat"]);
				Press(form,"FillMain");
				action(form);
			});
			actionSay(trialContext);
		}

		private static void EditProgram(TrialContext trialContext,Action<Form> action) {
			Show(trialContext,new FormProgramLinkEdit { ProgramCur=Crud.ProgramCrud.SelectOne(trialContext.Keys["program"]) },action);
		}

		private static void InComputers(TrialContext trialContext,Action<Form> action) {
			Show(trialContext,new FormComputers(),form => {
				dynamic listComputer=Get<dynamic>(form,"listComputer");
				for(int i=0;i<listComputer.Items.Count;i++) {
					if(((Computer)listComputer.Items.GetObjectAt(i)).CompName==COMPUTER) {
						listComputer.SelectedIndex=i;
					}
				}
				action(form);
			});
		}

		private static void SaveTranslation(Form form) {
			Type(form,"textTranslation","Palabra de ejemplo");
			Press(form,"butSave_Click");
		}

		private static void EditSigElement(TrialContext trialContext,Action<Form> action) {
			Show(trialContext,new FormSigElementDefEdit { SigElementDefCur=Crud.SigElementDefCrud.SelectOne(trialContext.Keys["sigelementdef"]) },action);
		}
		#endregion What staff do
	}
}
