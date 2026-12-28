// The setup lists area, part 4: the order of the lists that have one, links to definitions, conditions of required fields, printers, the reports of the menu, the program's
// settings, the rows the program adds by itself, HL7 definitions, Graphic Reports, and Spec Char of Database Maintenance.
// Not here, as the program calls it nowhere: replaceApptFieldDefs. Through the API each move of an appointment field is saved at once (reorderApptFieldDefs), and the order of the whole list is
// saved by the program only without the API.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using CodeBase;
using OpenDentalImaging;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.SetupLists;
using OpenPmsDentalBusiness.Api.Speech;
using OpenPmsDentalBusiness.Qbo;
using OpenPmsDentalBusiness.VendorDirect;
using OpenPmsDentalBusiness.VendorDirect.ProgramLinks;
using UnitTestsCore;
using static ApiTrialTests.Actions.InsuranceSetupRows;
using static ApiTrialTests.Actions.SetupListsActions;
using static ApiTrialTests.WindowParts;
using Crud=OpenPmsDentalBusiness.Crud;

namespace ApiTrialTests.Actions {
	public static class SetupListsMoreActions {
		///<summary>A place among the buttons of the signals that no button of the start has.</summary>
		private const int PLACE=36;//the duplicates of Database Maintenance are at 30

		private const string GROUP="Example Group";
		private const string TOKEN="example-token";

		public static readonly TrialAction[] Actions=new[] {
			#region The order of a list
			Setup("An imaging device is moved up",ArrangeTwoImagingDevices,x => Show(x,new FormImagingDevices(),form => {
				GridOD gridMain=Get<GridOD>(form,"gridMain");
				gridMain.SetSelected(gridMain.ListGridRows.Count-1,true);
				Press(form,"butUp_Click");
			})),
			Setup("A message of the signals is moved up",ArrangeTwoSigElements,x => Show(x,new FormMessagingSetup(),form => {
				dynamic listMessages=Get<dynamic>(form,"listMessages");
				listMessages.SelectedIndex=listMessages.Items.Count-1;
				Press(form,"butUp_Click");
			})),
			Setup("A button of the signals is moved up",x => {
				x.Keys["sigbutdef"]=SigButDefs.Insert(new SigButDef { ButtonText="Example Button",ButtonIndex=PLACE,SynchIcon=0,ComputerName="" });
				Computers.RefreshCache();//adds this computer when it is new, as the start of the program does
				SigButDefs.RefreshCache();
			},x => Show(x,new FormMessagingButSetup(),form => {
				Get<dynamic>(form,"listButtons").SelectedIndex=PLACE;
				Press(form,"butUp_Click");//saved as the window closes
			})),
			MakeSetup("A chart view is moved up",EnumPermType.ChartViewsEdit,x => {
				ChartViews.Insert(new ChartView { Description="Example View One",ItemOrder=900 });
				ChartViews.Insert(new ChartView { Description="Example View Two",ItemOrder=901 });
				ChartViews.RefreshCache();
			},x => {
				List<ChartView> listChartViews=ChartViews.GetDeepCopy();//the grid of the Chart
				ChartViews.Move(listChartViews,listChartViews.Count-1,listChartViews.Count-2);
				x.Say("Order",string.Join(", ",listChartViews.Select(y => y.Description)));
			}),
			#endregion The order of a list
			#region Links to definitions, required fields, reports
			Setup("A recall type is kept to two blockouts",ArrangeRecallLinks,x => SetRecallLinks(x,"one","two")),
			Setup("A recall type is kept to another blockout",x => {
				ArrangeRecallLinks(x);
				SetRecallLinks(x,"one");
			},x => SetRecallLinks(x,"two")),
			Setup("A required field gets a condition",ArrangeRequiredField,x => EditCondition(x,RequiredFieldName.Birthdate,isNew:true,form => {
				Get<dynamic>(form,"listConditionType").SelectedIndex=Get<List<RequiredFieldName>>(form,"_listRequiredFieldNames").IndexOf(RequiredFieldName.Birthdate);
				Type(form,"textConditionValue1","18");
				Get<dynamic>(form,"comboOperator1").SelectedIndex=0;
				Press(form,"butSave_Click");
			})),
			Setup("The condition of a required field is changed",ArrangeCondition,x => EditCondition(x,RequiredFieldName.Birthdate,isNew:false,form => {
				Type(form,"textConditionValue1","21");
				Press(form,"butSave_Click");
			})),
			Setup("The condition of a required field is deleted",ArrangeCondition,x => EditCondition(x,RequiredFieldName.Birthdate,isNew:false,form => Press(form,"butDelete_Click"))),
			Setup("A report is hidden from the menu",x => { },x => Show(x,new FormReportSetup(0,false),form => {
				OpenPmsDental.User_Controls.UserControlReportSetup userControlReportSetup=Get<OpenPmsDental.User_Controls.UserControlReportSetup>(form,"userControlReportSetup");
				DisplayReport displayReport=userControlReportSetup.ListDisplayReportAll.Where(y => !y.IsHidden).OrderBy(y => y.DisplayReportNum).First();
				displayReport.IsHidden=true;//what the box of the control does
				Press(form,"butSave_Click");
			})),
			#endregion Links to definitions, required fields, reports
			#region Printers
			MakeSetup("A printer is chosen for the claims",EnumPermType.PrinterSetup,ArrangeThisComputer,x => Show(x,new FormPrinterEdit(new Printer { PrintSit=PrintSituation.Claim }),form => {
				Get<dynamic>(form,"checkPrompt").Checked=true;
				Get<dynamic>(form,"checkVirtualPrinter").Checked=true;
				Type(form,"textFileExtension",".pdf");
				Press(form,"butSave_Click");
			})),
			MakeSetup("The printers are set simply",EnumPermType.PrinterSetup,x => {
				ArrangeThisComputer(x);
				Prefs.UpdateBool(PrefName.EasyHidePrinters,false);
				Prefs.RefreshCache();
			},x => {
				x.Answers["force all computers"]=DialogResult.Yes;
				SetPrintersSimply(x,true);
			}),
			MakeSetup("The printers are no longer set simply",EnumPermType.PrinterSetup,x => {
				ArrangeThisComputer(x);
				Prefs.UpdateBool(PrefName.EasyHidePrinters,true);
				Prefs.RefreshCache();
			},x => SetPrintersSimply(x,false)),
			#endregion Printers
			#region Settings of the program
			MakeSetup("How often the program looks for a new version is changed",EnumPermType.SecurityAdmin,x => { },x => Show(x,new FormUpdateSetup(),form => {
				Type(form,"textUpdateCheckMinutes","45");
				Press(form,"butSave_Click");
			})),
			Make("A user holds the key to dictate",EnumPermType.None,x => { },x => DictationComputerSettings.SetIsHoldToTalk(Security.CurUser.UserNum,true)),
			Make("A user no longer holds the key to dictate",EnumPermType.None,x => ForkSettings.UpdateValueIfUnchanged(
				DictationComputerSettings.GetKeyHoldToTalk(TrialUserNum()),null,"1"),x => DictationComputerSettings.SetIsHoldToTalk(Security.CurUser.UserNum,false)),
			#endregion Settings of the program
			#region Rows the program adds by itself
			Make("A program link the program knows is added again",EnumPermType.None,x => DeleteLink(ProgramName.CleverOne),x => x.Say("Added",CleverOneProgram.EnsureProgram())),
			Setup("A new clinic gets the settings of the card programs",x => {
				x.Keys["clinic"]=ClinicT.CreateClinic("Example Clinic").ClinicNum;
				DataCore.NonQ("DELETE FROM programproperty WHERE ClinicNum="+POut.Long(x.Keys["clinic"]));
				ProgramProperties.RefreshCache();
			},x => {
				foreach(ProgramName programName in new[] { ProgramName.PayConnect,ProgramName.Xcharge }) {//as Clinics does when it closes
					long programNum=Programs.GetProgramNum(programName);
					ProgramProperties.InsertForClinic(programNum,
						new List<long> { x.Keys["clinic"] }.Where(y => ProgramProperties.GetListForProgramAndClinic(programNum,y).Count==0).ToList());
				}
			}),
			Make("Words are shown for the first time",EnumPermType.None,x => { },x => {
				CultureInfo cultureInfo=CultureInfo.CurrentCulture;
				CultureInfo.CurrentCulture=CultureInfo.GetCultureInfo("en-GB");//words are kept only where the program may be translated
				try {
					Lans.g("FormExample","A first example phrase");
					Lans.g("FormExample","A second example phrase");
				}
				finally {
					CultureInfo.CurrentCulture=cultureInfo;
				}
				((PhraseQueue)typeof(Lans).GetField("_phraseQueue",BindingFlags.NonPublic | BindingFlags.Static)!.GetValue(null)!).Send();//else half a minute later
				x.Say("Words kept",DataCore.GetScalar("SELECT GROUP_CONCAT(English ORDER BY English SEPARATOR ' | ') FROM language WHERE ClassType='FormExample'"));
			}).Idle("the rows of words are a note of the trial, so the action says which are kept"),
			//Saved as it was, the prescription itself is not sent, and only the link that is missing is added. A changed one brings the link with it.
			MakeSetup("A prescription is saved again and its pharmacy gets the clinic",EnumPermType.RxEdit,x => {
				x.Keys["pharmacy"]=Pharmacies.Insert(new Pharmacy { StoreName="Example Pharmacy",Phone="(503)555-0121",Fax="",Address="",Address2="",City="",State="",Zip="",Note="",PharmID="" });
				Pharmacies.RefreshCache();
				Patient patient=Rows.NewPatient();
				x.Keys["patient"]=patient.PatNum;
				x.Keys["rxpat"]=RxPats.Insert(new RxPat { PatNum=patient.PatNum,ProvNum=patient.PriProv,ClinicNum=Rows.CLINIC,PharmacyNum=x.Keys["pharmacy"],RxDate=DateTime.Today,Drug="Example Drug 10mg",
					Sig="One a day",Disp="10",Refills="0",Notes="",DosageCode="",PatientInstruction="" });
			},x => Show(x,new FormRxEdit(Patients.GetPat(x.Keys["patient"]),RxPats.GetRx(x.Keys["rxpat"])),form => Press(form,"butSave_Click"))).Open("createPharmClinic"),
			//Made-up tokens: no message of the trial names them.
			Make("QuickBooks Online's token is renewed",EnumPermType.None,ArrangeToken,x => {
				QboProgramPropertyStore qboProgramPropertyStore=new QboProgramPropertyStore(x.Keys["program"]);
				x.Say("Replaced",qboProgramPropertyStore.TryReplace(TOKEN,TOKEN+"-2"));//as QboTokenManager does with the answer of the vendor
				qboProgramPropertyStore.WriteRefreshTokenExpiresUtc(DateTime.SpecifyKind(DateTime.Today.AddDays(100),DateTimeKind.Utc));
				x.Say("Reads as the new one",qboProgramPropertyStore.ReadCurrent()==TOKEN+"-2");
			}).Open("rotateProgramLinkSecret"),
			Make("QuickBooks Online's token was renewed by another computer",EnumPermType.None,ArrangeToken,
				x => x.Say("Replaced",new QboProgramPropertyStore(x.Keys["program"]).TryReplace(TOKEN+"-before",TOKEN+"-2"))).Open("rotateProgramLinkSecret")
				.Idle("the token stored is another one, so it stays"),
			#endregion Rows the program adds by itself
			#region Graphic reports
			MakeSetup("A group of the graphic reports is saved for the first time",EnumPermType.GraphicalReportSetup,x => { },x => SaveGroup(NewTab("Example Tab",0,DashboardCellType.ProductionGraph))),
			MakeSetup("A group of the graphic reports is changed",EnumPermType.GraphicalReportSetup,x => SaveGroup(NewTab("Example Tab",0,DashboardCellType.ProductionGraph),
				NewTab("Example Tab Two",1,DashboardCellType.IncomeGraph)),
				x => SaveGroup(NewTab("Example Tab Three",0,DashboardCellType.ProductionGraph,DashboardCellType.NewPatientsGraph))),
			#endregion Graphic reports
			#region HL7 definitions
			Setup("An HL7 definition is changed",ArrangeHL7Def,x => EditHL7Def(x,form => {
				Type(form,"textNote","Example note.");//the rest can be changed only while the definition is on
				Press(form,"butSave_Click");
			})),
			Setup("An HL7 definition is deleted",ArrangeHL7Def,x => {
				x.Answers["Delete entire HL7Def?"]=DialogResult.OK;
				EditHL7Def(x,form => Press(form,"butDelete_Click"));
			}),
			#endregion HL7 definitions
			//Last: it goes over the notes of the whole practice.
			MakeSetup("Spec Char takes a character out of a definition",EnumPermType.SecurityAdmin,x => {
				x.Keys["definition"]=NewDefinition(DefCat.SupplyCats,"Example Supplies","");
				DataCore.NonQ("UPDATE definition SET ItemName=CONCAT('Example',CHAR(0),' Supplies') WHERE DefNum="+POut.Long(x.Keys["definition"]));
				Defs.RefreshCache();
			},x => {
				Show(x,new FormDatabaseMaintenance(),form => Press(form,"SpecCharFix"));
				x.Say("Name",Crud.DefCrud.SelectOne(x.Keys["definition"]).ItemName);
			}),
		};

		#region Rows
		private static void ArrangeTwoImagingDevices(TrialContext trialContext) {
			ImagingDevices.Insert(new ImagingDevice { Description="Example Sensor One",ComputerName="",DeviceType=EnumImgDeviceType.TwainRadiograph,TwainName="",ItemOrder=900 });
			ImagingDevices.Insert(new ImagingDevice { Description="Example Sensor Two",ComputerName="",DeviceType=EnumImgDeviceType.TwainRadiograph,TwainName="",ItemOrder=901 });
			ImagingDevices.RefreshCache();
		}

		private static void ArrangeTwoSigElements(TrialContext trialContext) {
			SigElementDefs.Insert(new SigElementDef { SigText="Example Message One",SigElementType=SignalElementType.Message,ItemOrder=900,Sound="",LightColor=System.Drawing.Color.White });
			SigElementDefs.Insert(new SigElementDef { SigText="Example Message Two",SigElementType=SignalElementType.Message,ItemOrder=901,Sound="",LightColor=System.Drawing.Color.White });
			SigElementDefs.RefreshCache();
		}

		private static void ArrangeRecallLinks(TrialContext trialContext) {
			trialContext.Keys["one"]=NewDefinition(DefCat.BlockoutTypes,"Example Blockout One","");
			trialContext.Keys["two"]=NewDefinition(DefCat.BlockoutTypes,"Example Blockout Two","");
			trialContext.Keys["recalltype"]=RecallTypes.GetDeepCopy().OrderBy(x => x.RecallTypeNum).First().RecallTypeNum;
		}

		private static void ArrangeRequiredField(TrialContext trialContext) {
			trialContext.Keys["requiredfield"]=RequiredFields.Insert(new RequiredField { FieldType=RequiredFieldType.PatientInfo,FieldName=RequiredFieldName.Address });
			RequiredFields.RefreshCache();
		}

		private static void ArrangeCondition(TrialContext trialContext) {
			ArrangeRequiredField(trialContext);
			RequiredFieldConditions.Insert(new RequiredFieldCondition { RequiredFieldNum=trialContext.Keys["requiredfield"],ConditionType=RequiredFieldName.Birthdate,
				Operator=ConditionOperator.GreaterThan,ConditionValue="18",ConditionRelationship=LogicalOperator.None });
			RequiredFieldConditions.RefreshCache();
		}

		///<summary>The program adds the row of the computer it runs on when it starts.</summary>
		private static void ArrangeThisComputer(TrialContext trialContext) {
			if(Computers.GetDeepCopy().All(x => !string.Equals(x.CompName,ODEnvironment.MachineName,StringComparison.OrdinalIgnoreCase))) {
				Computers.Insert(new Computer { CompName=ODEnvironment.MachineName });
				Computers.RefreshCache();
			}
		}

		private static void DeleteLink(ProgramName programName) {
			string where=" WHERE ProgramNum IN (SELECT ProgramNum FROM program WHERE ProgName='"+POut.String(programName.ToString())+"')";
			DataCore.NonQ("DELETE FROM toolbutitem"+where);
			DataCore.NonQ("DELETE FROM programproperty"+where);
			DataCore.NonQ("DELETE FROM program WHERE ProgName='"+POut.String(programName.ToString())+"'");
			Programs.RefreshCache();
			ProgramProperties.RefreshCache();
			ToolButItems.RefreshCache();
		}

		private static void ArrangeHL7Def(TrialContext trialContext) {
			HL7Def hL7Def=HL7Defs.GetDeepInternalList().First(x => x.InternalType==HL7InternalType.HL7v2_6).Clone();
			hL7Def.IsInternal=false;
			hL7Def.IsEnabled=false;
			hL7Def.Description="Example HL7";
			trialContext.Keys["hl7def"]=HL7Defs.InsertDeep(hL7Def);
			HL7Defs.RefreshCache();
		}

		///<summary>The program's row of QuickBooks Online with a made-up token.</summary>
		private static void ArrangeToken(TrialContext trialContext) {
			long programNum=Programs.GetProgramNum(ProgramName.QuickBooksOnline);
			trialContext.Keys["program"]=programNum;
			if(!VendorCredentials.WriteSecret(programNum,QboSettings.PropRefreshToken,0,TOKEN)) {
				throw new InvalidOperationException("The made-up token was not stored.");
			}
			VendorCredentials.WriteSetting(programNum,QboSettings.PropRefreshTokenExpires,0,"");
			ProgramProperties.RefreshCache();
		}

		private static DashboardLayout NewTab(string name,int order,params DashboardCellType[] arrayCellTypes) {
			return new DashboardLayout { DashboardTabName=name,DashboardTabOrder=order,DashboardRows=1,DashboardColumns=arrayCellTypes.Length,DashboardGroupName=GROUP,
				Cells=arrayCellTypes.Select((x,i) => new DashboardCell { CellRow=0,CellColumn=i,CellType=x,CellSettings="{}",LastQueryTime=DateTime.Today,LastQueryData="",RefreshRateSeconds=0 }).ToList() };
		}

		private static long TrialUserNum() {
			return Userods.GetUserByName(TrialUser.Usual,false).UserNum;
		}
		#endregion Rows

		#region What staff do
		///<summary>What Save of a recall type's window does with its blockouts; the type itself is another area's.</summary>
		private static void SetRecallLinks(TrialContext trialContext,params string[] arrayDefinitions) {
			DefLinks.SetLinks(DefLinkType.RecallType,trialContext.Keys["recalltype"],arrayDefinitions.Select(x => trialContext.Keys[x]).ToList(),
				DefLinks.GetListByFKey(trialContext.Keys["recalltype"],DefLinkType.RecallType));
		}

		private static void EditCondition(TrialContext trialContext,RequiredFieldName requiredFieldName,bool isNew,Action<Form> action) {
			RequiredField requiredField=RequiredFields.GetDeepCopy().First(x => x.RequiredFieldNum==trialContext.Keys["requiredfield"]);
			FormReqFieldCondEdit formReqFieldCondEdit=new FormReqFieldCondEdit { IsNew=isNew,RequiredField_=requiredField };
			if(!isNew) {
				formReqFieldCondEdit.RequiredFieldName_=requiredFieldName;
				formReqFieldCondEdit.ListRequiredFieldConditions=requiredField.ListRequiredFieldConditions.FindAll(x => x.ConditionType==requiredFieldName);
			}
			Show(trialContext,formReqFieldCondEdit,action);
		}

		///<summary>What Save Changes of Graphic Reports does: the group as the window read it is replaced by its tabs.</summary>
		private static void SaveGroup(params DashboardLayout[] arrayTabs) {
			DashboardLayouts.SetDashboardLayout(arrayTabs.ToList(),GROUP,DashboardLayouts.GetDashboardLayout(GROUP));
		}

		private static void SetPrintersSimply(TrialContext trialContext,bool isSimple) {
			Show(trialContext,new FormPrinterSetup(),form => {
				Get<dynamic>(form,"checkSimple").Checked=isSimple;
				Press(form,"checkSimple_Click");
				Press(form,"butSave_Click");
			});
		}

		private static void EditHL7Def(TrialContext trialContext,Action<Form> action) {
			trialContext.Windows[nameof(FormHL7DefEdit)]=action;
			Show(trialContext,new FormHL7Defs(),form => Press(form,"grid2_CellDoubleClick",form,
				Click(0,Get<List<HL7Def>>(form,"_listHL7DefsCustom").FindIndex(x => x.HL7DefNum==trialContext.Keys["hl7def"]))));
		}
		#endregion What staff do
	}
}
