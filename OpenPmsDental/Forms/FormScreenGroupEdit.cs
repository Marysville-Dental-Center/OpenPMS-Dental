using System;
using System.Drawing;
using System.Collections;
using System.Collections.Generic;
using System.ComponentModel;
using System.Windows.Forms;
using System.Linq;
using CodeBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.ImagesArea;
using OpenPmsDental.UI;

namespace OpenPmsDental{
	/// <summary>
	/// Summary description for FormBasicTemplate.
	/// </summary>
	public partial class FormScreenGroupEdit:FormODBase {
		private readonly TextLimits _textLimits=new TextLimits();//TEXT-LENGTHS
		private ScreenGroup _screenGroup;
		///<summary>The group as the window showed it when it opened: only what differs from it is saved.</summary>
		private ScreenGroup _screenGroupOld;
		private List<OpenPmsDentalBusiness.Screen> _listScreens;
		private List<ScreenPat> _listScreenPats;
		///<summary>By PatNum, of the patients expected at the screening.</summary>
		private Dictionary<long,string> _dictPatientNames=new Dictionary<long,string>();
		///<summary>Stale deep copy of _listScreenPats to use with sync.</summary>
		private List<ScreenPat> _listScreenPatsOld;
		private List<Provider> _listProviders;
		private List<SheetDef> _listSheetDefsScreening;

		///<summary></summary>
		public FormScreenGroupEdit(ScreenGroup screenGroup) {
			//
			// Required for Windows Form Designer support
			//
			InitializeComponent();
			InitializeLayoutManager();
			_textLimits.Set<ScreenGroup>(textDescription,nameof(ScreenGroup.Description));
			_textLimits.Set<ScreenGroup>(textProvName,nameof(ScreenGroup.ProvName));
			gridScreenPats.ContextMenuStrip=patContextMenu;
			gridScreenPats.DoAddGridItemsToContextMenuStrip=true;
			Lan.F(this);
			_screenGroup=screenGroup;
		}

		private void FormScreenGroup_Load(object sender, System.EventArgs e) {
			FillWindow();
			if(_listScreenPats==null) {
				return;//a new group that could not be added
			}
			//A new group is a copy of the last one: it gets what the window shows, also where the window can't show what was copied.
			_screenGroupOld=_screenGroup.IsNew ? _screenGroup.Copy() : GetFromWindow();
		}

		private void FillWindow() {
			if(_screenGroup.IsNew && !SetupListsL.TrySave(() => ScreenGroups.Insert(_screenGroup))) {
				_screenGroup.IsNew=false;//there is nothing to delete as the window closes
				DialogResult=DialogResult.Cancel;
				Close();
				return;
			}
			ScreenGroupWindowData screenGroupWindowData=null;
			if(!SetupListsL.TrySave(() => screenGroupWindowData=ScreenGroups.GetForWindow(_screenGroup.ScreenGroupNum))) {
				_listScreenPats=null;
				DialogResult=DialogResult.Cancel;
				Close();
				return;
			}
			if(screenGroupWindowData.Group!=null && !_screenGroup.IsNew) {
				_screenGroup=screenGroupWindowData.Group;
			}
			_listScreenPats=screenGroupWindowData.ListScreenPats;
			_listScreenPatsOld=_listScreenPats.Select(x => x.Clone()).ToList();
			ShowScreens(screenGroupWindowData);
			FillScreenPats();
			textScreenDate.Text=_screenGroup.SGDate.ToShortDateString();
			textDescription.Text=_screenGroup.Description;
			textProvName.Text=_screenGroup.ProvName;//has to be filled before provnum
			_listProviders=Providers.GetWhere(x => !x.IsHidden || x.ProvNum==_screenGroup.ProvNum);//the group keeps a provider who was hidden since
			for(int i=0;i<_listProviders.Count;i++) {
				comboProv.Items.Add(_listProviders[i].GetAbbr());
				if(_screenGroup.ProvNum==_listProviders[i].ProvNum) {
					comboProv.SelectedIndex=i;
				}
			}
			List<string> listStringCountyNames=Counties.GetListNames();
			comboCounty.Items.AddList(listStringCountyNames);
			if(_screenGroup.County==null) {
				_screenGroup.County="";//prevents the next line from crashing
			}
			for(int i=0;i<comboCounty.Items.Count;i++) {
				string countyName=comboCounty.Items.GetObjectAt(i).ToString();
				if(countyName==_screenGroup.County) {
					comboCounty.SelectedIndex=i;
					break;
				}
			}
			List<string> listGradeSchoolNames=Sites.GetDeepCopy().Select(x => x.Description).ToList();
			comboGradeSchool.Items.AddList(listGradeSchoolNames);
			if(_screenGroup.GradeSchool==null) {
				_screenGroup.GradeSchool="";//prevents the next line from crashing
			}
			for(int i=0;i<comboGradeSchool.Items.Count;i++) {
				string gradeSchoolName=comboGradeSchool.Items.GetObjectAt(i).ToString();
				if(gradeSchoolName==_screenGroup.GradeSchool) {
					comboGradeSchool.SelectedIndex=i;
					break;
				}
			}
			if(comboGradeSchool.SelectedIndex<0 && _screenGroup.GradeSchool!="") {//if GradeSchool is not in list, just display the GradeSchool upon load
				comboGradeSchool.SetSelectedKey<long>(-1,x=>x,x=>_screenGroup.GradeSchool);
			}
			//comboGradeSchool.SelectedIndex=comboGradeSchool.Items.IndexOf(_screenGroup.GradeSchool);//"" etc OK
			comboPlaceService.Items.AddList(Enum.GetNames(typeof(PlaceOfService)));
			comboPlaceService.SelectedIndex=(int)_screenGroup.PlaceService;
			_listSheetDefsScreening=SheetDefs.GetCustomForType(SheetTypeEnum.Screening);
			if(PrefC.GetBool(PrefName.ScreeningsUseSheets)) {
				comboSheetDefs.Items.Add(Lan.g(this,"Default"));
				for(int i=0;i<_listSheetDefsScreening.Count();i++) {
					comboSheetDefs.Items.Add(_listSheetDefsScreening[i].Description);
				}
				if(_screenGroup.SheetDefNum==0) {
					comboSheetDefs.SelectedIndex=0;
				}
				else {
					int idx=_listSheetDefsScreening.FindIndex(x => x.SheetDefNum==_screenGroup.SheetDefNum);
					if(idx==-1) {//Sheet def deleted
						comboSheetDefs.SelectedIndex=0;//Default
					}
					else {
						comboSheetDefs.SelectedIndex=idx+1;
					}
				}
				return;
			}
			labelSheet.Visible=false;
			comboSheetDefs.Visible=false;
		}

		///<summary>After a screening was added, changed or deleted. The patients expected stay as the window has them. When the API doesn't answer, the grid stays as it is.</summary>
		private void FillGrid() {
			ScreenGroupWindowData screenGroupWindowData=null;
			if(SetupListsL.TrySave(() => screenGroupWindowData=ScreenGroups.GetForWindow(_screenGroup.ScreenGroupNum))) {
				ShowScreens(screenGroupWindowData);
			}
		}

		///<summary>A patient who was only just added is not in the answer that the window opened with.</summary>
		private string GetPatientName(long patNum) {
			if(!_dictPatientNames.TryGetValue(patNum,out string name)) {
				name=Patients.GetLim(patNum).GetNameLF();
				_dictPatientNames[patNum]=name;
			}
			return name;
		}

		private void ShowScreens(ScreenGroupWindowData screenGroupWindowData) {
			_listScreens=screenGroupWindowData.ListScreens;
			foreach(KeyValuePair<long,string> keyValuePair in screenGroupWindowData.DictNames) {
				_dictPatientNames[keyValuePair.Key]=keyValuePair.Value;
			}
			gridMain.BeginUpdate();
			gridMain.Columns.Clear();
			GridColumn col;
			col=new GridColumn(Lan.g(this,"#"),30);
			gridMain.Columns.Add(col);
			col=new GridColumn(Lan.g(this,"Name"),99);
			gridMain.Columns.Add(col);
			col=new GridColumn(Lan.g(this,"Grade"),55);
			gridMain.Columns.Add(col);
			col=new GridColumn(Lan.g(this,"Age"),40);
			gridMain.Columns.Add(col);
			col=new GridColumn(Lan.g(this,"Race"),105);
			gridMain.Columns.Add(col);
			col=new GridColumn(Lan.g(this,"Sex"),45);
			gridMain.Columns.Add(col);
			col=new GridColumn(Lan.g(this,"Urgency"),70);
			gridMain.Columns.Add(col);
			if(!Clinics.IsMedicalPracticeOrClinic(Clinics.ClinicNum)) {
				col=new GridColumn(Lan.g(this,"Caries"),45,HorizontalAlignment.Center);
				gridMain.Columns.Add(col);
				col=new GridColumn(Lan.g(this,"ECC"),30,HorizontalAlignment.Center);
				gridMain.Columns.Add(col);
				col=new GridColumn(Lan.g(this,"CarExp"),50,HorizontalAlignment.Center);
				gridMain.Columns.Add(col);
				col=new GridColumn(Lan.g(this,"ExSeal"),45,HorizontalAlignment.Center);
				gridMain.Columns.Add(col);
				col=new GridColumn(Lan.g(this,"NeedSeal"),60,HorizontalAlignment.Center);
				gridMain.Columns.Add(col);
				col=new GridColumn(Lan.g(this,"NoTeeth"),56,HorizontalAlignment.Center);
				gridMain.Columns.Add(col);
			}
			col=new GridColumn(Lan.g(this,"Comments"),100);
			gridMain.Columns.Add(col);
			gridMain.ListGridRows.Clear();
			GridRow row;
			for(int i=0;i<_listScreens.Count();i++) {
				row=new GridRow();
				ScreenPat screenPat=_listScreenPats.FirstOrDefault(x => x.ScreenPatNum==_listScreens[i].ScreenPatNum);
				bool hasSheet=screenGroupWindowData.DictSheetPatNums.TryGetValue(_listScreens[i].ScreenNum,out long patNumSheet);
				bool isSheetOfAnother=screenPat!=null && hasSheet && patNumSheet!=screenPat.PatNum;
				row.Cells.Add(_listScreens[i].ScreenGroupOrder.ToString());
				row.Cells.Add((screenPat==null)?"Anonymous":GetPatientName(screenPat.PatNum));
				row.Cells.Add(_listScreens[i].GradeLevel.ToString());
				row.Cells.Add(_listScreens[i].Age.ToString());
				row.Cells.Add(_listScreens[i].RaceOld.ToString());
				row.Cells.Add(_listScreens[i].Gender.ToString());
				row.Cells.Add(_listScreens[i].Urgency.ToString());
				if(!Clinics.IsMedicalPracticeOrClinic(Clinics.ClinicNum)) {
					row.Cells.Add(_listScreens[i].HasCaries==YN.Yes ? "X":"");
					row.Cells.Add(_listScreens[i].EarlyChildCaries==YN.Yes ? "X":"");
					row.Cells.Add(_listScreens[i].CariesExperience==YN.Yes ? "X":"");
					row.Cells.Add(_listScreens[i].ExistingSealants==YN.Yes ? "X":"");
					row.Cells.Add(_listScreens[i].NeedsSealants==YN.Yes ? "X":"");
					row.Cells.Add(_listScreens[i].MissingAllTeeth==YN.Yes ? "X":"");
				}
				if(isSheetOfAnother) {//Nothing is deleted for it: somebody opens both and decides.
					row.Cells.Add(Lan.g(this,"The screening's sheet is another patient's:")+" "+GetPatientName(patNumSheet)+(_listScreens[i].Comments=="" ? "" : "\r\n"+_listScreens[i].Comments));
					row.ColorText=UiTheme.GetColor(EnumUiColor.Danger);
				}
				else {
					row.Cells.Add(_listScreens[i].Comments);
				}
				gridMain.ListGridRows.Add(row);
			}
			gridMain.Title=Lan.g(this,"Screenings")+" - "+_listScreens.Count;
			gridMain.EndUpdate();
		}

		private void FillScreenPats() {
			gridScreenPats.BeginUpdate();
			gridScreenPats.Title=Lan.g(this,"Patients for Screening")+" - "+_listScreenPats.Count;
			gridScreenPats.Columns.Clear();
			GridColumn col;
			col=new GridColumn(Lan.g(this,"Patient"),200);
			gridScreenPats.Columns.Add(col);
			col=new GridColumn(Lan.g(this,"Permission"),100);
			gridScreenPats.Columns.Add(col);
			col=new GridColumn(Lan.g(this,"Screened"),90,HorizontalAlignment.Center);
			gridScreenPats.Columns.Add(col);
			gridScreenPats.ListGridRows.Clear();
			GridRow row;
			for(int i=0;i<_listScreenPats.Count();i++) {
				row=new GridRow();
				row.Cells.Add(GetPatientName(_listScreenPats[i].PatNum));
				row.Cells.Add(_listScreenPats[i].PatScreenPerm.ToString());
				OpenPmsDentalBusiness.Screen screen=_listScreens.FirstOrDefault(x => x.ScreenPatNum==_listScreenPats[i].ScreenPatNum);
				row.Cells.Add((screen==null)?"":"X");
				gridScreenPats.ListGridRows.Add(row);
			}
			gridScreenPats.EndUpdate();
		}

		///<summary></summary>
		private void AddAnonymousScreens() {
			while(true) {
				using FormScreenEdit formScreenEdit=new FormScreenEdit();
				formScreenEdit.ScreenGroupCur=_screenGroup;
				formScreenEdit.IsNew=true;
				formScreenEdit.ScreenCur=Screens.CreateNext(_listScreens);
				//For Anonymous patients always default to unknowns.
				formScreenEdit.ScreenCur.Gender=PatientGender.Unknown;
				formScreenEdit.ScreenCur.RaceOld=PatientRaceOld.Unknown;
				formScreenEdit.ShowDialog();
				if(formScreenEdit.DialogResult!=DialogResult.OK) {
					return;
				}
				FillGrid();
			}
		}

		///<summary></summary>
		private void AddAnonymousScreensForSheets() {
			//Get the first custom Screening sheet or use the internal one
			SheetDef sheetDef=SheetDefs.GetInternalOrCustom(SheetInternalType.Screening);
			Sheet sheetBefore=null;
			//Create a valid screen so that we can create a screening sheet with the corresponding ScreenNum.
			OpenPmsDentalBusiness.Screen screen=new OpenPmsDentalBusiness.Screen();
			screen.ScreenGroupNum=_screenGroup.ScreenGroupNum;
			screen.ScreenGroupOrder=1;
			if(_listScreens.Count!=0) {
				screen.ScreenGroupOrder=_listScreens.Last().ScreenGroupOrder+1;//increments for next
			}
			while(true) {
				//Each person has a screening and a sheet of their own. Only the grade and the age go along from the one before (PARITY-WEB).
				Sheet sheet=SheetUtil.CreateSheet(sheetDef);
				sheet.IsNew=true;
				SheetParameter.SetParameter(sheet,"ScreenGroupNum",_screenGroup.ScreenGroupNum);
				if(!FormOpenL.TryFill(sheet)) {
					return;
				}
				if(sheetBefore!=null) {
					Screens.FillNextSheet(sheet,sheetBefore);
				}
				SheetUtil.CalculateHeights(sheet);
				screen=new OpenPmsDentalBusiness.Screen { ScreenGroupNum=screen.ScreenGroupNum,ScreenGroupOrder=screen.ScreenGroupOrder };
				screen.IsNew=true;
				screen.ScreenNum=0;
				//For Anonymous patients always default to unknowns.
				List<SheetField> listSheetFields=sheet.SheetFields.FindAll(x => x.FieldType==SheetFieldType.ComboBox);
				for(int i=0;i<listSheetFields.Count();i++) {
					int startIndex=listSheetFields[i].FieldValue.IndexOf(';');
					if(startIndex < 0) {
						continue;//Not a valid value for sheet field type of combo box, do nothing.
					}
					switch(listSheetFields[i].FieldName) {
						case "Race/Ethnicity":
						case "Gender":
							listSheetFields[i].FieldValue="Unknown"+listSheetFields[i].FieldValue.Substring(startIndex);
							break;
					}
				}
				using FormSheetFillEdit formSheetFillEdit=new FormSheetFillEdit();
				formSheetFillEdit.SheetCur=sheet;
				formSheetFillEdit.ShowDialog();
				if(formSheetFillEdit.DialogResult!=DialogResult.OK) {
					return;
				}
				if(!SetupListsL.TrySave(() => Screens.CreateScreenFromSheet(formSheetFillEdit.SheetCur,screen))) {
					return;
				}
				screen.ScreenGroupOrder++;
				FillGrid();
				sheetBefore=formSheetFillEdit.SheetCur;
			}
		}

		private void StartScreensForPats() {
			if(_listScreenPats.Count==0) {
				MsgBox.Show(this,"No patients for screening.");
				return;
			}
			int selectedIdx=gridScreenPats.GetSelectedIndex();
			int i=selectedIdx;
			if(i==-1) {
				i=0;
			}
			while(true) {
				ScreenPat screenPat=_listScreenPats[i];
				if(screenPat.PatScreenPerm!=PatScreenPerm.Allowed) {
					i=(i+1)%_listScreenPats.Count;//Causes the index to loop around when it gets to the end of the list so we can get to the beginning again.
					if(i==selectedIdx && selectedIdx!=-1) {
						break;
					}
					if(i==0 && selectedIdx==-1) {
						break;
					}
					continue;//Skip people who aren't allowed
				}
				if(_listScreens.FirstOrDefault(x => x.ScreenPatNum==screenPat.ScreenPatNum)!=null) {
					i=(i+1)%_listScreenPats.Count;//Causes the index to loop around when it gets to the end of the list so we can get to the beginning again.
					if(i==selectedIdx && selectedIdx!=-1) {
						break;
					}
					if(i==0 && selectedIdx==-1) {
						break;
					}
					continue;//If they already have a screen, don't make a new one.  We might think about opening up their old one for editing at this point.
				}
				using FormScreenEdit formScreenEdit=new FormScreenEdit();
				formScreenEdit.ScreenGroupCur=_screenGroup;
				formScreenEdit.IsNew=true;
				formScreenEdit.ScreenPatCur=screenPat;
				formScreenEdit.ScreenCur=Screens.CreateNext(_listScreens);
				Screens.SetFromPatient(formScreenEdit.ScreenCur,Patients.GetPat(screenPat.PatNum));
				if(formScreenEdit.ShowDialog()!=DialogResult.OK) {
					break;
				}
				FillGrid();
				i=(i+1)%_listScreenPats.Count;//Causes the index to loop around when it gets to the end of the list so we can get to the beginning again.
				if(i==selectedIdx && selectedIdx!=-1) {
					break;
				}
				if(i==0 && selectedIdx==-1) {
					break;
				}
			}
			FillScreenPats();
		}

		private void StartScreensForPatsWithSheets() {
			//Get the first custom Screening sheet or use the internal one
			SheetDef sheetDef=null;
			if(comboSheetDefs.SelectedIndex==0) {
				sheetDef=SheetsInternal.GetSheetDef(SheetInternalType.Screening);
			}
			else {
				sheetDef=_listSheetDefsScreening[comboSheetDefs.SelectedIndex-1];
				SheetDefs.GetFieldsAndParameters(sheetDef);
			}
			int selectedIdx=gridScreenPats.GetSelectedIndex();
			int i=selectedIdx;
			if(i==-1) {
				i=0;
			}
			while(true) {
				ScreenPat screenPat=_listScreenPats[i];
				if(screenPat.PatScreenPerm!=PatScreenPerm.Allowed) {
					i=(i+1)%_listScreenPats.Count;//Causes the index to loop around when it gets to the end of the list so we can get to the beginning again.
					if(i==selectedIdx && selectedIdx!=-1) {
						break;
					}
					if(i==0 && selectedIdx==-1) {
						break;
					}
					continue;//Skip people who aren't allowed
				}
				if(_listScreens.FirstOrDefault(x => x.ScreenPatNum==screenPat.ScreenPatNum)!=null) {
					i=(i+1)%_listScreenPats.Count;//Causes the index to loop around when it gets to the end of the list so we can get to the beginning again.
					if(i==selectedIdx && selectedIdx!=-1) {
						break;
					}
					if(i==0 && selectedIdx==-1) {
						break;
					}
					continue;//If they already have a screen, don't make a new one.  We might think about opening up their old one for editing at this point.
				}
				Sheet sheet=SheetUtil.CreateSheet(sheetDef);
				sheet.IsNew=true;
				sheet.PatNum=screenPat.PatNum;
				long provNum=0;
				if(comboProv.SelectedIndex!=-1) {
					provNum=_listProviders[comboProv.SelectedIndex].ProvNum;
				}
				SheetParameter.SetParameter(sheet,"ScreenGroupNum",_screenGroup.ScreenGroupNum);//I think we may need this.
				SheetParameter.SetParameter(sheet,"PatNum",screenPat.PatNum);
				SheetParameter.SetParameter(sheet,"ProvNum",provNum);
				if(!FormOpenL.TryFill(sheet)) {
					break;
				}
				SheetUtil.CalculateHeights(sheet);
				//Create a valid screen so that we can create a screening sheet with the corresponding ScreenNum.
				OpenPmsDentalBusiness.Screen screen=new OpenPmsDentalBusiness.Screen();
				screen.ScreenPatNum=screenPat.ScreenPatNum;
				screen.ScreenGroupNum=_screenGroup.ScreenGroupNum;
				screen.ScreenGroupOrder=1;
				if(_listScreens.Count!=0) {
					screen.ScreenGroupOrder=_listScreens.Last().ScreenGroupOrder+1;//increments for next
				}
				List<SheetField> listSheetFieldsChartOrigVals=new List<SheetField>();
				SheetField sheetFieldTreatment=sheet.SheetFields.Find(x=>x.FieldName=="ChartSealantTreatment" && x.FieldType==SheetFieldType.ScreenChart);
				SheetField sheetFieldComplete=sheet.SheetFields.Find(x=>x.FieldName=="ChartSealantComplete" && x.FieldType==SheetFieldType.ScreenChart);
				if (sheetFieldTreatment==null) {
					listSheetFieldsChartOrigVals.Add(null);//Adds null entry if it's not found, which is fine.
				}
				else {
					listSheetFieldsChartOrigVals.Add(sheetFieldTreatment.Copy());
				}
				if (sheetFieldComplete==null) {
					listSheetFieldsChartOrigVals.Add(null);//Adds null entry if it's not found, which is fine.
				}
				else {
					listSheetFieldsChartOrigVals.Add(sheetFieldComplete.Copy());
				}
				List<SheetField> listSheetFieldProcOrigVals=new List<SheetField>();
				SheetField sheetFieldAssess=sheet.SheetFields.Find(x=>x.FieldName=="AssessmentProc" && x.FieldType==SheetFieldType.CheckBox);
				SheetField sheetFieldFluoride=sheet.SheetFields.Find(x=>x.FieldName=="FluorideProc" && x.FieldType==SheetFieldType.CheckBox);
				if(sheetFieldAssess!=null) {
					listSheetFieldProcOrigVals.Add(sheetFieldAssess.Copy());
				}
				if(sheetFieldFluoride!=null) {
					listSheetFieldProcOrigVals.Add(sheetFieldFluoride.Copy());
				}
				List<SheetField> listSheetFieldsProcs=sheet.SheetFields.FindAll(x => x.FieldName.StartsWith("Proc") && x.FieldType==SheetFieldType.CheckBox);
				listSheetFieldsProcs.ForEach(x => listSheetFieldProcOrigVals.Add(x.Copy()));//Adds other proc checkbox fields.
				using FormSheetFillEdit formSheetFillEdit=new FormSheetFillEdit();
				formSheetFillEdit.SheetCur=sheet;
				formSheetFillEdit.ShowDialog();
				if(formSheetFillEdit.DialogResult!=DialogResult.OK) {
					break;
				}
				if(formSheetFillEdit.SheetCur!=null) {//It wasn't deleted, create a screen.
					if(!SetupListsL.TrySave(() => Screens.CreateScreenFromSheet(formSheetFillEdit.SheetCur,screen))) {
						break;
					}
					//Now try and process the screening chart for treatment planned sealants.
					if(ProcedureCodes.GetCodeNum("D1351")==0) {
						MsgBox.Show(this,"The required sealant code is not present in the database.  The screening chart will not be processed.");
						break;
					}
					//Process both TP and Compl charts.
					ShowProceduresRefused(Screens.ProcessScreenChart(sheet,ScreenChartType.TP|ScreenChartType.C,provNum,formSheetFillEdit.SheetCur.SheetNum,listSheetFieldsChartOrigVals,listSheetFieldProcOrigVals));
				}
				screen.ScreenGroupOrder++;
				FillGrid();
				i=(i+1)%_listScreenPats.Count;//Causes the index to loop around when it gets to the end of the list so we can get to the beginning again.
				if(i==selectedIdx && selectedIdx!=-1) {
					break;
				}
				if(i==0 && selectedIdx==-1) {
					break;
				}
			}
			FillScreenPats();
		}

		///<summary>MA-ROUTE-PROC: the sheet is saved as it was filled in; the user is told which of its procedures are not in the chart, and why.</summary>
		private void ShowProceduresRefused(string text) {
			if(text!="") {
				MessageBox.Show(this,text);
			}
		}

		private void ViewScreenForPat(OpenPmsDentalBusiness.Screen screenCur) {
			using FormScreenEdit formScreenEdit=new FormScreenEdit();
			formScreenEdit.ScreenGroupCur=_screenGroup;
			formScreenEdit.IsNew=false;
			formScreenEdit.ScreenCur=screenCur;
			ScreenPat screenPat=_listScreenPats.FirstOrDefault(x => x.ScreenPatNum==screenCur.ScreenPatNum);
			formScreenEdit.ScreenPatCur=screenPat;//Null represents anonymous.
			formScreenEdit.ShowDialog();
		}

		private void ViewScreenForPatWithSheets(OpenPmsDentalBusiness.Screen screenCur) {
			Sheet sheet=Sheets.GetSheet(screenCur.SheetNum);
			if(sheet==null) {
				MsgBox.Show(this,"Sheet no longer exists.  It may have been deleted from the Chart Module.");
				return;
			}
			List<SheetField> listSheetFieldsChartOrigVals=new List<SheetField>();
			SheetField sheetFieldTreatment=sheet.SheetFields.Find(x=>x.FieldName=="ChartSealantTreatment");
			SheetField sheetFieldComplete=sheet.SheetFields.Find(x=>x.FieldName=="ChartSealantComplete");
			if (sheetFieldTreatment==null) {
				listSheetFieldsChartOrigVals.Add(null); //Adds null entry if it's not found, which is fine.
			}
			else {
				listSheetFieldsChartOrigVals.Add(sheetFieldTreatment.Copy());
			}
			if (sheetFieldComplete==null) {
				listSheetFieldsChartOrigVals.Add(null); //Adds null entry if it's not found, which is fine.
			}
			else {
				listSheetFieldsChartOrigVals.Add(sheetFieldComplete.Copy());
			}
			List<SheetField> listSheetFieldsProcOrigVals=new List<SheetField>();
			SheetField sheetFieldAssess=sheet.SheetFields.Find(x=>x.FieldName=="AssessmentProc");
			SheetField sheetFieldFluoride=sheet.SheetFields.Find(x=>x.FieldName=="FluorideProc");
			if(sheetFieldAssess!=null) {
				listSheetFieldsProcOrigVals.Add(sheetFieldAssess.Copy());
			}
			if(sheetFieldFluoride!=null) {
				listSheetFieldsProcOrigVals.Add(sheetFieldFluoride.Copy());
			}
			List<SheetField> listSheetFieldProcs=sheet.SheetFields.FindAll(x => x.FieldName.StartsWith("Proc") && x.FieldType==SheetFieldType.CheckBox);
			listSheetFieldProcs.ForEach(x => listSheetFieldsProcOrigVals.Add(x.Copy()));//Adds other proc checkbox fields.
			using FormSheetFillEdit formSheetFillEdit=new FormSheetFillEdit();
			formSheetFillEdit.SheetCur=sheet;
			if(formSheetFillEdit.ShowDialog()==DialogResult.OK) {
				//Now try and process the screening chart for completed sealants.
				if(formSheetFillEdit.SheetCur==null) {
					return;
				}
				if(ProcedureCodes.GetCodeNum("D1351")==0) {
					MsgBox.Show(this,"The required sealant code is not present in the database.  The screening chart will not be processed.");
					return;
				}
				long provNum=0;
				if(comboProv.SelectedIndex!=-1) {
					provNum=_listProviders[comboProv.SelectedIndex].ProvNum;
				}
				ShowProceduresRefused(Screens.ProcessScreenChart(sheet,ScreenChartType.TP|ScreenChartType.C,provNum,formSheetFillEdit.SheetCur.SheetNum,listSheetFieldsChartOrigVals,listSheetFieldsProcOrigVals));						
			}
			else {//what was typed is given up: only what is stored counts (Print, for example, can have saved the sheet before)
				sheet=null;
				if(!SetupListsL.TrySave(() => sheet=Sheets.GetSheet(screenCur.SheetNum)) || sheet==null) {
					return;
				}
			}
			SetupListsL.TrySave(() => _listScreens[gridMain.GetSelectedIndex()]=Screens.CreateScreenFromSheet(sheet,_listScreens[gridMain.GetSelectedIndex()]));
		}

		private void patContextMenuItem_Click(object sender,EventArgs e) {
			if(gridScreenPats.GetSelectedIndex()==-1) {
				return;
			}
			int idx=patContextMenu.Items.IndexOf((ToolStripMenuItem)sender);
			_listScreenPats[gridScreenPats.GetSelectedIndex()].PatScreenPerm=(PatScreenPerm)idx;
			FillScreenPats();
		}

		private void listMain_DoubleClick(object sender, System.EventArgs e) {
			using FormScreenEdit formScreenEdit=new FormScreenEdit();
			formScreenEdit.ScreenCur=_listScreens[gridMain.SelectedIndices[0]];
			formScreenEdit.ScreenGroupCur=_screenGroup;
			formScreenEdit.ShowDialog();
			if(formScreenEdit.DialogResult!=DialogResult.OK) {
				return;
			}
			FillGrid();
		}

		private void textScreenDate_Validating(object sender, System.ComponentModel.CancelEventArgs e) {
			try{
				DateTime.Parse(textScreenDate.Text);
			}
			catch{
				MessageBox.Show("Date invalid");
				e.Cancel=true;
			}
		}

		private void textProvName_KeyUp(object sender, System.Windows.Forms.KeyEventArgs e) {
			comboProv.SelectedIndex=-1;//set the provnum to none.
		}

		private void comboProv_SelectedIndexChanged(object sender, System.EventArgs e) {
			if(comboProv.SelectedIndex!=-1) {//if a prov was selected
				//set the provname accordingly
				textProvName.Text=_listProviders[comboProv.SelectedIndex].LName+", "
					+_listProviders[comboProv.SelectedIndex].FName;
			}
		}

		private void comboProv_KeyDown(object sender, System.Windows.Forms.KeyEventArgs e) {
			if(e.KeyCode==Keys.Back || e.KeyCode==Keys.Delete){
				comboProv.SelectedIndex=-1;
			}
		}

		private void comboCounty_KeyDown(object sender, System.Windows.Forms.KeyEventArgs e) {
			if(e.KeyCode==Keys.Back || e.KeyCode==Keys.Delete){
				comboCounty.SelectedIndex=-1;
			}
		}

		private void comboGradeSchool_KeyDown(object sender, System.Windows.Forms.KeyEventArgs e) {
			if(e.KeyCode==Keys.Back || e.KeyCode==Keys.Delete){
				comboGradeSchool.SelectedIndex=-1;
			}
		}

		private void gridMain_CellDoubleClick(object sender,ODGridClickEventArgs e) {
			if(PrefC.GetBool(PrefName.ScreeningsUseSheets)) {
				ViewScreenForPatWithSheets(_listScreens[e.Row]);
			}
			else {
				ViewScreenForPat(_listScreens[e.Row]);
			}
			FillGrid();
			FillScreenPats();
		}
		
		private void gridScreenPats_CellDoubleClick(object sender,ODGridClickEventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.PatientEdit)) {
				return;
			}
			Family family=Patients.GetFamily(_listScreenPats[gridScreenPats.GetSelectedIndex()].PatNum);
			Patient patient=family.GetPatient(_listScreenPats[gridScreenPats.GetSelectedIndex()].PatNum);
			Patient patientOld=patient.Copy();
			using FormPatientEdit formPatientEdit=new FormPatientEdit();
			formPatientEdit.Patient=patient;
			formPatientEdit.Family=family;
			if(formPatientEdit.ShowDialog()!=DialogResult.OK) {//Information may have changed. Look for screens for this patient that may need changing.
				return;
			}
			patient=formPatientEdit.Patient;
			_dictPatientNames[patient.PatNum]=patient.GetNameLF();
			ScreenPat screenPat=_listScreenPats.FirstOrDefault(x => x.PatNum==patient.PatNum);
			for(int i=0;i<_listScreens.Count();i++) {
				if(_listScreens[i].ScreenPatNum!=screenPat.ScreenPatNum) {//Found a screen belonging to the edited patient.
					continue;
				}
				OpenPmsDentalBusiness.Screen screenOpened=_listScreens[i].Copy();
				if(TakeChangesOfPatient(_listScreens[i],patientOld,patient)) {
					SetupListsL.TrySave(() => Screens.Update(_listScreens[i],screenOpened));
					FillGrid();
				}
			}
		}

		///<summary>What was changed in the chart goes into the screening, too, where the screening had what the chart had before, or nothing. What somebody entered differently in the screening stays. True when something changed.</summary>
		private static bool TakeChangesOfPatient(OpenPmsDentalBusiness.Screen screen,Patient patientOld,Patient patient) {
			bool isChanged=false;
			if(patientOld.IsBirthdateTold && patient.IsBirthdateTold && patient.Birthdate.Date!=patientOld.Birthdate.Date && patient.Birthdate.Year>1880
				&& (screen.Birthdate.Year<1880 || screen.Birthdate.Date==patientOld.Birthdate.Date))
			{
				screen.Birthdate=patient.Birthdate;
				screen.Age=(byte)patient.Age;
				isChanged=true;
			}
			if(patient.Gender!=patientOld.Gender && (screen.Gender==PatientGender.Unknown || screen.Gender==patientOld.Gender)) {
				screen.Gender=patient.Gender;
				isChanged=true;
			}
			if(patient.GradeLevel!=patientOld.GradeLevel && patient.GradeLevel!=0 && (screen.GradeLevel==0 || screen.GradeLevel==patientOld.GradeLevel)) {
				screen.GradeLevel=patient.GradeLevel;
				isChanged=true;
			}
			return isChanged;
		}

		private void butAddAnonymous_Click(object sender,System.EventArgs e) {
			if(PrefC.GetBool(PrefName.ScreeningsUseSheets)) {
				AddAnonymousScreensForSheets();
			}
			else {
				AddAnonymousScreens();
			}
		}

		private void butAddPat_Click(object sender,EventArgs e) {
			FrmPatientSelect frmPatientSelect=new FrmPatientSelect();
			frmPatientSelect.CanAddPatients=true;
			frmPatientSelect.ShowDialog();
			if(frmPatientSelect.IsDialogCancel) {
				return;
			}
			ScreenPat screenPat=_listScreenPats.FirstOrDefault(x => x.PatNum==frmPatientSelect.PatNumSelected);
			if(screenPat!=null) {
				MsgBox.Show(this,"Cannot add patient already in screen group.");
				for(int i=0;i<_listScreenPats.Count;i++) {
					if(_listScreenPats[i].ScreenPatNum==screenPat.ScreenPatNum) {
						gridScreenPats.SetSelected(i,true);
						break;
					}
				}
				return;
			}
			screenPat=new ScreenPat();
			screenPat.PatNum=frmPatientSelect.PatNumSelected;
			screenPat.PatScreenPerm=PatScreenPerm.Unknown;
			screenPat.ScreenGroupNum=_screenGroup.ScreenGroupNum;
			if(!SetupListsL.TrySave(() => ScreenPats.Insert(screenPat))) {
				return;
			}
			_listScreenPats.Add(screenPat);
			_listScreenPatsOld.Add(screenPat.Clone());
			FillScreenPats();
		}
		
		private void butRemovePat_Click(object sender,EventArgs e) {
			if(gridScreenPats.GetSelectedIndex()==-1) {
				MsgBox.Show(this,"Please select a patient to remove first.");
				return;
			}
			_listScreenPats.RemoveAt(gridScreenPats.GetSelectedIndex());
			FillScreenPats();
		}

		private void butDelete_Click(object sender,EventArgs e) {
			if(!MsgBox.Show(this,MsgBoxButtons.OKCancel,"Are you sure you want to delete this screening group? All screenings in this group will be deleted.")) {
				return;
			}
			if(!SetupListsL.TrySave(() => ScreenGroups.Delete(_screenGroup))) {//Also deletes screens.
				return;
			}
			DialogResult=DialogResult.OK;
		}

		private void butStartScreens_Click(object sender,EventArgs e) {
			if(_listScreenPats.Count==0) {
				MsgBox.Show(this,"No patients to screen.");
				return;
			}
			if(PrefC.GetBool(PrefName.ScreeningsUseSheets)) {
				StartScreensForPatsWithSheets();
			}
			else {
				StartScreensForPats();
			}
		}

		private void butSave_Click(object sender,System.EventArgs e) {
			if(_textLimits.IsTooLong()) {
				return;
			}
			if(textDescription.Text=="") {
				MsgBox.Show(this,"Description field cannot be blank.");
				textDescription.Focus();
				return;
			}
			ScreenGroup screenGroup=GetFromWindow();
			if(ImagesCalls.IsOn()) {//MA-ROUTE-FORMS
				if(SetupListsL.TrySave(() => ScreenSaves.SaveGroup(screenGroup,_screenGroupOld,_listScreenPats,_listScreenPatsOld))) {
					DialogResult=DialogResult.OK;
				}
				return;
			}
			if(!ScreenGroups.Update(screenGroup,_screenGroupOld)) {
				MsgBox.Show(this,"This screening group was deleted on another computer.");
				return;
			}
			ScreenPats.Sync(_listScreenPats,_listScreenPatsOld);
			DialogResult=DialogResult.OK;
		}

		///<summary>The group with what the window shows. A county or a sheet that is not in its list any more reads as none; a school shows all the same.</summary>
		private ScreenGroup GetFromWindow() {
			ScreenGroup screenGroup=_screenGroup.Copy();
			screenGroup.SGDate=PIn.Date(textScreenDate.Text);
			screenGroup.Description=textDescription.Text;
			screenGroup.ProvName=textProvName.Text;
			screenGroup.ProvNum=0;//ProvNum 0 is OK for screens.
			if(comboProv.SelectedIndex!=-1) {
				screenGroup.ProvNum=_listProviders[comboProv.SelectedIndex].ProvNum;
			}
			screenGroup.County="";
			if(comboCounty.SelectedIndex!=-1) {
				screenGroup.County=comboCounty.SelectedItem.ToString();
			}
			screenGroup.GradeSchool="";
			if(comboGradeSchool.SelectedIndex!=-1) {
				screenGroup.GradeSchool=comboGradeSchool.SelectedItem.ToString();
			}
			else if(comboGradeSchool.GetSelectedKey<string>(x => 0)==-1) {//not in the list, and nobody cleared it
				screenGroup.GradeSchool=_screenGroup.GradeSchool;
			}
			screenGroup.PlaceService=(PlaceOfService)comboPlaceService.SelectedIndex;
			screenGroup.SheetDefNum=0;
			if(comboSheetDefs.SelectedIndex>=1) {
				screenGroup.SheetDefNum=_listSheetDefsScreening[comboSheetDefs.SelectedIndex-1].SheetDefNum;
			}
			return screenGroup;
		}

		private void FormScreenGroupEdit_FormClosing(object sender,FormClosingEventArgs e) {
			if(_screenGroup.IsNew && DialogResult==DialogResult.Cancel) {
				if(_listScreens!=null && _listScreens.Count>0) {
					if(PatientNoteL.IsLogOffForced) {
						return;//nobody gave the screenings up: they stay
					}
					if(OpenPmsDentalBusiness.Api.AskedRights.IsClosed(OpenPmsDentalBusiness.Api.ApiOperations.DeleteScreenGroup)) {//the server would refuse it, and the group stay after a Yes
						e.Cancel=MessageBox.Show(this,Lan.g(this,"This new screening group is not saved. If you close it, the group and its screenings stay as they are stored now, because you may not delete them.")
							+"\r\n"+OpenPmsDentalBusiness.Api.AskedRights.GetText(OpenPmsDentalBusiness.Api.ApiOperations.DeleteScreenGroup)+"\r\n\r\n"
							+Lan.g(this,"Somebody who has this permission can delete them.")+"\r\n\r\n"+Lan.g(this,"Close it?"),"",MessageBoxButtons.YesNo)!=DialogResult.Yes;
						return;
					}
					if(!MsgBox.Show(this,MsgBoxButtons.YesNo,"This new screening group is not saved. If you close it, the group and all its screenings are deleted.\r\n\r\nDelete them?")) {
						e.Cancel=true;
						return;
					}
				}
				SetupListsL.TrySave(() => ScreenGroups.Delete(_screenGroup));//Also deletes screens.
			}
		}

	}
}