using System;
using System.Diagnostics;
using System.Windows.Forms;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDental.Bridges;
using System.Data.Common;
using System.Collections.Generic;
using System.Linq;
using DataConnectionBase;
using CodeBase;

namespace OpenPmsDental {
	/// <summary>
	/// Summary description for FormBasicTemplate.
	/// </summary>
	public partial class FormReportsMore:FormODBase,IReportPeriodSource {
		///<summary>After this form closes, this value is checked to see if any non-modal dialog boxes are needed.</summary>
		public ReportNonModalSelection ReportNonModalSelection_;
		///<summary>The Date currently selected on the Appointment Module.</summary>
		public DateTime DateSelected;
		private List<DisplayReport> _listDisplayReportsProdInc;
		private List<DisplayReport> _listDisplayReportsMonthly;
		private List<DisplayReport> _listDisplayReportsDaily;
		private List<DisplayReport> _listDisplayReportsList;
		///<summary>listLists in display order (ForkStandardReports.MergeOrder): a displayreport row's index, or ~k for the program's entry k (UI-ORG-1's
		///Supply Usage, UNIQUE-EMAIL's Patients Sharing an E-mail Address); they are no displayreport rows.</summary>
		private List<int> _listListsOrder=new List<int>();
		private List<DisplayReport> _listDisplayReportsPublicHealth;
		private List<DisplayReport> _listDisplayReportsArizonaPrimary;
		private List<GroupPermission> _listGroupPermissions;
		///<summary>RPT-PERIOD part 2: the box "Every report opens with this period" under the menu, made in code (BuildPeriodBox).</summary>
		private UI.GroupBox groupPeriod;
		private ControlReportPeriod controlReportPeriod;
		private ValidDate textPeriodFrom;
		private ValidDate textPeriodTo;
		///<summary>Find: the lists show the reports with these words (ReportSearch). Made in code (BuildFind).</summary>
		private TextBox textFind;

		///<summary></summary>
		public FormReportsMore() {
			//
			// Required for Windows Form Designer support
			//
			InitializeComponent();
			BuildFind();
			BuildPeriodBox();//RPT-PERIOD (docs/specs/report-periods.md, part 2)
			InitializeLayoutManager();
			Lan.F(this);
		}

		private void FormReportsMore_Load(object sender,EventArgs e) {
			Plugins.HookAddCode(this,"FormReportsMore.FormReportsMore_Load_beginning");
			butPW.Visible=Programs.IsEnabled(ProgramName.PracticeWebReports);
			butUserQuery.Visible=FormUserQuery.AreQueriesOffered();
			//hiding feature for 13.3
			//butPatList.Visible=PrefC.GetBool(PrefName.ShowFeatureEhr);
			butPatExport.Visible=PrefC.GetBool(PrefName.ShowFeatureEhr);
			LayoutMenu();
			controlReportPeriod.SetPeriod(EnumReportPeriod.Today);
			FillLists();
			groupBusiness.Visible=Programs.IsEnabled(ProgramName.PracticeByNumbers);
		}

		///<summary>RPT-PERIOD part 2: the period every report opened from this window opens with; false when From or To is not a valid date.</summary>
		public bool TryGetReportRange(out DateTime dateFrom,out DateTime dateTo) {
			dateFrom=DateTime.MinValue;
			dateTo=DateTime.MinValue;
			DateTime? dateFromBox=ReportPeriodRows.GetDate(textPeriodFrom);
			DateTime? dateToBox=ReportPeriodRows.GetDate(textPeriodTo);
			if(dateFromBox==null || dateToBox==null) {
				return false;
			}
			dateFrom=dateFromBox.Value;
			dateTo=dateToBox.Value;
			return true;
		}

		///<summary>The box Find, at the end of the row of buttons above the lists.</summary>
		private void BuildFind() {
			System.Windows.Forms.Label labelFind=new System.Windows.Forms.Label { Location=new System.Drawing.Point(listLists.Left+listLists.Width/2,butLaserLabels.Top+2),
				Size=new System.Drawing.Size(listLists.Width/2,UiGrid.FIELD_HEIGHT),Name="labelFind",Text="Find a report",TextAlign=System.Drawing.ContentAlignment.MiddleRight };
			textFind=new TextBox { Location=new System.Drawing.Point(labelFind.Right+UiGrid.LABEL_GAP,butLaserLabels.Top+2),Size=new System.Drawing.Size(ClientSize.Width-UiGrid.PAD-labelFind.Right-UiGrid.LABEL_GAP,UiGrid.FIELD_HEIGHT),
				Name="textFind" };
			textFind.TextChanged+=(sender,e) => FillLists();
			Controls.Add(labelFind);
			Controls.Add(textFind);
		}

		///<summary>Asked of the practice's patient fields once, and not at each letter of Find. Null: not yet.</summary>
		private bool? _isArizonaPrimaryCareUsed;

		///<summary>The reports of a group that have the words of Find.</summary>
		private List<DisplayReport> GetFound(DisplayReportCategory displayReportCategory,System.Windows.Forms.Label labelGroup) {
			return DisplayReports.GetForCategory(displayReportCategory,false).FindAll(x => ReportSearch.IsMatch(textFind.Text,x.Description,labelGroup.Text));
		}

		///<summary>As high as its lines, but not higher than it was made (heightDesigned, at 96 dpi).</summary>
		private void SetListHeight(OpenPmsDental.UI.ListBox listBox,int count,int heightDesigned) {
			LayoutManager.MoveHeight(listBox,Math.Min((count+1)*LayoutManager.Scale(15),LayoutManager.Scale(heightDesigned)));
		}

		///<summary>RPT-PERIOD part 2: the box under the menu with the period row and typed From and To; everything under the menu moves down by
		///it and the window grows (its lists keep their sizes). Before InitializeLayoutManager, so it is laid out and scaled with the window.</summary>
		private void BuildPeriodBox() {
			const int HEIGHT_GROUP=58;
			int yTop=menuMain.Bottom+UiGrid.PAD;
			int dy=HEIGHT_GROUP+UiGrid.PAD;
			List<(Control Control,System.Drawing.Rectangle Bounds)> listMoves=Controls.Cast<Control>()
				.Select(x => (x,x.Top>=menuMain.Bottom ? new System.Drawing.Rectangle(x.Left,x.Top+dy,x.Width,x.Height) : x.Bounds)).ToList();
			ClientSize=new System.Drawing.Size(ClientSize.Width,ClientSize.Height+dy);
			foreach((Control control,System.Drawing.Rectangle bounds) in listMoves) {
				control.Bounds=bounds;
			}
			groupPeriod=new UI.GroupBox { Location=new System.Drawing.Point(UiGrid.PAD,yTop),Size=new System.Drawing.Size(ClientSize.Width-2*UiGrid.PAD,HEIGHT_GROUP),
				Name="groupPeriod",Text="Every report opens with this period" };
			int yRow=24;
			controlReportPeriod=new ControlReportPeriod { Location=new System.Drawing.Point(UiGrid.PAD,yRow),Name="controlReportPeriod" };
			System.Windows.Forms.Label labelFrom=new System.Windows.Forms.Label { Location=new System.Drawing.Point(controlReportPeriod.Right+UiGrid.SECTION_GAP,yRow),
				Size=new System.Drawing.Size(40,UiGrid.FIELD_HEIGHT),Name="labelPeriodFrom",Text="From",TextAlign=System.Drawing.ContentAlignment.MiddleRight };
			textPeriodFrom=new ValidDate { Location=new System.Drawing.Point(labelFrom.Right+UiGrid.LABEL_GAP,yRow),Size=new System.Drawing.Size(100,UiGrid.FIELD_HEIGHT),
				Name="textPeriodFrom" };
			System.Windows.Forms.Label labelTo=new System.Windows.Forms.Label { Location=new System.Drawing.Point(textPeriodFrom.Right+UiGrid.ITEM_GAP,yRow),
				Size=new System.Drawing.Size(26,UiGrid.FIELD_HEIGHT),Name="labelPeriodTo",Text="To",TextAlign=System.Drawing.ContentAlignment.MiddleRight };
			textPeriodTo=new ValidDate { Location=new System.Drawing.Point(labelTo.Right+UiGrid.LABEL_GAP,yRow),Size=new System.Drawing.Size(100,UiGrid.FIELD_HEIGHT),
				Name="textPeriodTo" };
			groupPeriod.Controls.Add(controlReportPeriod);
			groupPeriod.Controls.Add(labelFrom);
			groupPeriod.Controls.Add(textPeriodFrom);
			groupPeriod.Controls.Add(labelTo);
			groupPeriod.Controls.Add(textPeriodTo);
			Controls.Add(groupPeriod);
			controlReportPeriod.Bind(() => {
				DateTime? dateFrom=ReportPeriodRows.GetDate(textPeriodFrom);
				DateTime? dateTo=ReportPeriodRows.GetDate(textPeriodTo);
				if(dateFrom==null || dateTo==null) {
					return null;
				}
				return (dateFrom.Value,dateTo.Value);
			},(dateFrom,dateTo) => {
				textPeriodFrom.Text=dateFrom.ToShortDateString();
				textPeriodTo.Text=dateTo.ToShortDateString();
			});
			textPeriodFrom.TextChanged+=(sender,e) => controlReportPeriod.SyncFromDates();
			textPeriodTo.TextChanged+=(sender,e) => controlReportPeriod.SyncFromDates();
		}

		private void LayoutMenu() {
			menuMain.BeginUpdate();
			menuMain.Add(new MenuItemOD("Setup",setupToolStripMenuItem_Click));
			menuMain.EndUpdate();
		}

		///<summary>Takes all non-hidden display reports and displays them in their various listboxes.  
		///Hides listboxes that have no display reports.</summary>
		private void FillLists() {
			_listDisplayReportsProdInc=GetFound(DisplayReportCategory.ProdInc,labelProdInc);
			_listDisplayReportsMonthly=GetFound(DisplayReportCategory.Monthly,labelMonthly);
			_listDisplayReportsDaily=GetFound(DisplayReportCategory.Daily,labelDaily);
			_listDisplayReportsList=GetFound(DisplayReportCategory.Lists,labelLists);
			_listDisplayReportsPublicHealth=GetFound(DisplayReportCategory.PublicHealth,labelPublicHealth);
			_listDisplayReportsArizonaPrimary=GetFound(DisplayReportCategory.ArizonaPrimaryCare,labelArizonaPrimaryCare);
			_listGroupPermissions=GroupPermissions.GetPermsForReports(Security.CurUser);
			//add the items to the list boxes and set the list box heights. (positions too?)
			listProdInc.Items.Clear();
			listDaily.Items.Clear();
			listMonthly.Items.Clear();
			listLists.Items.Clear();
			listPublicHealth.Items.Clear();
			listArizonaPrimaryCare.Items.Clear();
			//listUDSReports.Items.Clear();
			//Production and Income------------------------------------------------------------------------------------------------------------------------
			for(int i=0;i<_listDisplayReportsProdInc.Count;i++) {
				if(GroupPermissions.HasPermission(Security.CurUser,EnumPermType.Reports,_listDisplayReportsProdInc[i].DisplayReportNum,listGroupPermissions:_listGroupPermissions)) {
					listProdInc.Items.Add(_listDisplayReportsProdInc[i].Description);
				}
				else {
					listProdInc.Items.Add(_listDisplayReportsProdInc[i].Description+" [Locked]");
				}
			}
			if(_listDisplayReportsProdInc.Count==0) {
				listProdInc.Visible=false;
				labelProdInc.Visible=false;
			}
			else {
				listProdInc.Visible=true;
				labelProdInc.Visible=true;
				SetListHeight(listProdInc,_listDisplayReportsProdInc.Count,121);
			}
			//Daily----------------------------------------------------------------------------------------------------------------------------------------
			for(int i=0;i<_listDisplayReportsDaily.Count;i++) {
				if(GroupPermissions.HasPermission(Security.CurUser,EnumPermType.Reports,_listDisplayReportsDaily[i].DisplayReportNum,listGroupPermissions:_listGroupPermissions)) {
					listDaily.Items.Add(_listDisplayReportsDaily[i].Description);
				}
				else {
					listDaily.Items.Add(_listDisplayReportsDaily[i].Description+" [Locked]");
				}
			}
			if(_listDisplayReportsDaily.Count==0) {
				listDaily.Visible=false;
				labelDaily.Visible=false;
			}
			else {
				listDaily.Visible=true;
				labelDaily.Visible=true;
				SetListHeight(listDaily,_listDisplayReportsDaily.Count,121);
			}
			//Monthly--------------------------------------------------------------------------------------------------------------------------------------
			for(int i=0;i<_listDisplayReportsMonthly.Count;i++) {
				if(GroupPermissions.HasPermission(Security.CurUser,EnumPermType.Reports,_listDisplayReportsMonthly[i].DisplayReportNum,listGroupPermissions:_listGroupPermissions)) {
					listMonthly.Items.Add(_listDisplayReportsMonthly[i].Description);
				}
				else {
					listMonthly.Items.Add(_listDisplayReportsMonthly[i].Description+" [Locked]");
				}
			}
			if(_listDisplayReportsMonthly.Count==0) {
				listMonthly.Visible=false;
				labelMonthly.Visible=false;
			}
			else {
				listMonthly.Visible=true;
				labelMonthly.Visible=true;
				SetListHeight(listMonthly,_listDisplayReportsMonthly.Count,199);
			}
			//Lists----------------------------------------------------------------------------------------------------------------------------------------
			//UI-ORG-1 (docs/specs/ui-organization.md #23): inventory tracking's Supply Usage, and UNIQUE-EMAIL's Patients Sharing an E-mail Address, in
			//their alphabetical places; they are no displayreport rows.
			_listListsOrder=ForkStandardReports.MergeOrder(_listDisplayReportsList.Select(x => x.Description).ToList(),
				ForkStandardReports.ListListsEntries.ToList());
			_listListsOrder.RemoveAll(x => x<0 && !ReportSearch.IsMatch(textFind.Text,Lan.g(this,ForkStandardReports.ListListsEntries[~x]),labelLists.Text));
			foreach(int code in _listListsOrder) {
				if(code<0) {
					listLists.Items.Add(Lan.g(this,ForkStandardReports.ListListsEntries[~code]));
					continue;
				}
				if(GroupPermissions.HasPermission(Security.CurUser,EnumPermType.Reports,_listDisplayReportsList[code].DisplayReportNum,listGroupPermissions:_listGroupPermissions)) {
					listLists.Items.Add(_listDisplayReportsList[code].Description);
				}
				else {
					listLists.Items.Add(_listDisplayReportsList[code].Description+" [Locked]");
				}
			}
			listLists.Visible=_listListsOrder.Count>0;
			labelLists.Visible=_listListsOrder.Count>0;
			SetListHeight(listLists,_listListsOrder.Count,238);
			//Public Health--------------------------------------------------------------------------------------------------------------------------------
			for(int i=0;i<_listDisplayReportsPublicHealth.Count;i++) {
				if(GroupPermissions.HasPermission(Security.CurUser,EnumPermType.Reports,_listDisplayReportsPublicHealth[i].DisplayReportNum,listGroupPermissions:_listGroupPermissions)) {
					listPublicHealth.Items.Add(_listDisplayReportsPublicHealth[i].Description);
				}
				else {
					listPublicHealth.Items.Add(_listDisplayReportsPublicHealth[i].Description+" [Locked]");
				}
			}
			if(_listDisplayReportsPublicHealth.Count==0) {
				listPublicHealth.Visible=false;
				labelPublicHealth.Visible=false;
			}
			else {
				listPublicHealth.Visible=true;
				labelPublicHealth.Visible=true;
				SetListHeight(listPublicHealth,_listDisplayReportsPublicHealth.Count,82);
			}
			//Arizona Primary Care-------------------------------------------------------------------------------------------------------------------------
			//Arizona primary care list and label must only be visible when the Arizona primary
			//care option is checked in the miscellaneous options.
			for(int i=0;i<_listDisplayReportsArizonaPrimary.Count;i++) {
				if(GroupPermissions.HasPermission(Security.CurUser,EnumPermType.Reports,_listDisplayReportsArizonaPrimary[i].DisplayReportNum,listGroupPermissions:_listGroupPermissions)) {
					listArizonaPrimaryCare.Items.Add(_listDisplayReportsArizonaPrimary[i].Description);
				}
				else {
					listArizonaPrimaryCare.Items.Add(_listDisplayReportsArizonaPrimary[i].Description+" [Locked]");
				}
			}
			if(_listDisplayReportsArizonaPrimary.Count==0 || !(_isArizonaPrimaryCareUsed??=UsingArizonaPrimaryCare())) {
				listArizonaPrimaryCare.Visible=false;
				labelArizonaPrimaryCare.Visible=false;
			}
			else {
				listArizonaPrimaryCare.Visible=true;
				labelArizonaPrimaryCare.Visible=true;
				listArizonaPrimaryCare.Height=Math.Min((_listDisplayReportsArizonaPrimary.Count+1) * LayoutManager.Scale(15),49);
			}
		}

		///<summary>Returns true if all of the required patient fields exist which are necessary to run the Arizona Primary Care reports.
		///Otherwise, false is returned.</summary>
		public static bool UsingArizonaPrimaryCare() {
			PatFieldDefs.RefreshCache();
			string[] patientFieldNames=new string[] {
				"SPID#",
				"Eligibility Status",
				"Household Gross Income",
				"Household % of Poverty",
			};
			int[] fieldCounts=new int[patientFieldNames.Length];
			List<PatFieldDef> listPatFieldDefs=PatFieldDefs.GetDeepCopy(true);
			for(int i=0;i<listPatFieldDefs.Count;i++) {
				for(int j=0;j<patientFieldNames.Length;j++) {
					if(listPatFieldDefs[i].FieldName.ToLower()==patientFieldNames[j].ToLower()) {
						fieldCounts[j]++;
						break;
					}
				}
			}
			for(int i=0;i<fieldCounts.Length;i++) {
				//Each field must be defined exactly once. This verifies that each requied field
				//both exists and is not ambiguous with another field of the same name.
				if(fieldCounts[i]!=1) {
					return false;
				}
			}
			return true;
		}

		private void butUserQuery_Click(object sender,EventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.UserQuery)) {
				return;
			}
			if(DataConnection.DBtype==DatabaseType.Oracle) {
				MsgBox.Show(this,"Not allowed while using Oracle.");
				return;
			}
			if(Security.IsAuthorized(EnumPermType.UserQueryAdmin,true)) {
				using FormUserQuery formUserQuery=new FormUserQuery(null);
				formUserQuery.ShowDialog();
				SecurityLogs.MakeLogEntry(EnumPermType.UserQuery,0,"");
			}
			else {
				using FormQueryFavorites formQueryFavorites = new FormQueryFavorites();
				formQueryFavorites.ShowDialog();
				if(formQueryFavorites.DialogResult == DialogResult.OK) {
					using FormUserQuery formUserQuery=new FormUserQuery(formQueryFavorites.UserQueryCur.QueryText,true);
					formUserQuery.textQuery.Text=formQueryFavorites.UserQueryCur.QueryText;
					formUserQuery.textTitle.Text=formQueryFavorites.UserQueryCur.FileName;
					SecurityLogs.MakeLogEntry(EnumPermType.UserQuery,0,Lan.g(this,"User query form accessed."));
					formUserQuery.ShowDialog();
				}
			}
		}

		private void butPW_Click(object sender,EventArgs e) {
			try {
				ODFileUtils.ProcessStart("PWReports.exe");
			}
			catch {
				MessageBox.Show("PracticeWeb Reports module unavailable.");
			}
			SecurityLogs.MakeLogEntry(EnumPermType.Reports,0,"Practice Web");
		}

		private void listProdInc_MouseDown(object sender,MouseEventArgs e) {
			int selected=listProdInc.IndexFromPoint(e.Location);
			if(selected==-1) {
				return;
			}
			if(!GroupPermissions.HasPermission(Security.CurUser,EnumPermType.Reports,_listDisplayReportsProdInc[selected].DisplayReportNum,listGroupPermissions:_listGroupPermissions)) {
				MsgBox.Show(this,"You do not have permission to run this report.");
				return;
			}
			OpenReportLocalHelper(_listDisplayReportsProdInc[selected],_listGroupPermissions,false);
		}

		private void listDaily_MouseDown(object sender,MouseEventArgs e) {
			int selected=listDaily.IndexFromPoint(e.Location);
			if(selected==-1) {
				return;
			}
			OpenReportLocalHelper(_listDisplayReportsDaily[selected],_listGroupPermissions);
		}

		private void listMonthly_MouseDown(object sender,MouseEventArgs e) {
			int selected=listMonthly.IndexFromPoint(e.Location);
			if(selected==-1) {
				return;
			}
			OpenReportLocalHelper(_listDisplayReportsMonthly[selected],_listGroupPermissions);
		}

		private void listLists_MouseDown(object sender,MouseEventArgs e) {
			int selected=listLists.IndexFromPoint(e.Location);
			if(selected==-1) {
				return;
			}
			int code=_listListsOrder[selected];
			if(code<0 && ForkStandardReports.ListListsEntries[~code]==ForkStandardReports.SupplyUsage) {
				//UI-ORG-1: inventory tracking's usage report, as Supply Inventory's Inventory > Usage Report opens it.
				using FormSupplyUsageReport formSupplyUsageReport=new FormSupplyUsageReport();
				formSupplyUsageReport.ShowDialog();
				return;
			}
			if(code<0) {
				//UNIQUE-EMAIL: the patients who share an e-mail address, the list the update that sets the rule waits on.
				List<PatientEmailShared> listShared=FormPatientEmailShared.ReadShared();
				if(listShared==null) {
					return;
				}
				using FormPatientEmailShared formPatientEmailShared=new FormPatientEmailShared(listShared,isUpgrade:false);
				formPatientEmailShared.ShowDialog();
				return;
			}
			OpenReportLocalHelper(_listDisplayReportsList[code],_listGroupPermissions);
		}

		private void listPublicHealth_MouseDown(object sender,MouseEventArgs e) {
			int selected=listPublicHealth.IndexFromPoint(e.Location);
			if(selected==-1) {
				return;
			}
			OpenReportLocalHelper(_listDisplayReportsPublicHealth[selected],_listGroupPermissions);
		}

		private void listArizonaPrimaryCare_MouseDown(object sender,MouseEventArgs e) {
			int selected=this.listArizonaPrimaryCare.IndexFromPoint(e.Location);
			if(selected==-1) {
				return;
			}
			OpenReportLocalHelper(_listDisplayReportsArizonaPrimary[selected],_listGroupPermissions);
		}
		
		///<summary>Called from this form to do OpenReportHelper(...) logic and then close when needed.</summary>
		private void OpenReportLocalHelper(DisplayReport displayReport,List<GroupPermission> listReportPermissions,bool doValidatePerm=true)
		{
			ReportNonModalSelection_=OpenReportHelper(displayReport,DateSelected,listReportPermissions,doValidatePerm);
			switch(displayReport.InternalName) {
				//Non-modal report windows are handled after closing.
				case DisplayReports.ReportNames.UnfinalizedInsPay:
				case DisplayReports.ReportNames.OutstandingInsClaims:
				case DisplayReports.ReportNames.ClaimsNotSent:
				case DisplayReports.ReportNames.CustomAging:
				case DisplayReports.ReportNames.TreatmentFinder:
				case DisplayReports.ReportNames.ProcNotBilledIns:
				case DisplayReports.ReportNames.IncompleteProcNotes:
				case DisplayReports.ReportNames.ODProcOverpaid:
				case DisplayReports.ReportNames.DPPOvercharged:
				case DisplayReports.ReportNames.PatPortionUncollected:
				case DisplayReports.ReportNames.EraAutoProcessed:
					Close();
				break;
			}
			if(ReportNonModalSelection_==ReportNonModalSelection.Shown) {
				Close();//The report's non-modal window opens once this window is closed. See ShowNonModalReport.
			}
		}

		///<summary>True with the permission for all providers, and for a user who is a provider that is in the database.</summary>
		private static bool HasProviders(EnumPermType permTypeAllProviders) {
			return Security.IsAuthorized(permTypeAllProviders,true) || (Security.CurUser.ProvNum!=0 && Providers.GetFirstOrDefault(x => x.ProvNum==Security.CurUser.ProvNum)!=null);
		}

		///<summary>For a button of another window that opens a report: asks for the permission that the report asks for in the Reports menu, and says so when it is missing. A report that is
		///hidden from the menu asks the same.</summary>
		public static bool IsAuthorizedForReport(string internalName) {
			DisplayReport displayReport=DisplayReports.GetByInternalName(internalName);
			if(GroupPermissions.HasPermission(Security.CurUser,EnumPermType.Reports,displayReport==null ? -1 : displayReport.DisplayReportNum)) {
				return true;
			}
			MsgBox.Show("FormReportsMore","You do not have permission to run this report.");
			return false;
		}

		///<summary>For a file that holds the patients' birth dates: whether the user may see them, told if not, before anything is written.</summary>
		public static bool IsAuthorizedForBirthdateFile() {
			if(Security.IsAuthorized(EnumPermType.PatientDOBView,true)) {
				return true;
			}
			MsgBox.Show("FormReportsMore","This file holds the patients' birth dates. It can only be written by a user with the permission Patient Birthdate View.");
			return false;
		}

		///<summary>Handles form and logic for most given displayReports.
		///Returns ReportNonModalSelection.None if modal report is provided.
		///If non-modal report is provided returns valid(not none) RpNonModalSelection to be handled later, See FormOpenDental.SpecialReportSelectionHelper(...)</summary>
		public static ReportNonModalSelection OpenReportHelper(DisplayReport displayReport,DateTime dateSelected
			,List<GroupPermission> listReportPermissions=null,bool doValidatePerm=true)
		{
			if(doValidatePerm) {
				if(listReportPermissions==null) {
					listReportPermissions=GroupPermissions.GetPermsForReports(Security.CurUser);
				}
				if(!GroupPermissions.HasPermission(Security.CurUser,EnumPermType.Reports,displayReport.DisplayReportNum,listGroupPermissions:listReportPermissions)) {
					MsgBox.Show("FormReportsMore","You do not have permission to run this report.");
					return ReportNonModalSelection.None;
				}
			}
			//Here and not in the list's click: the reports in Reports > Standard Favorites come through here too.
			if(displayReport.Category==DisplayReportCategory.ProdInc && !HasProviders(EnumPermType.ReportProdIncAllProviders)) {
				MsgBox.Show("FormReportsMore","The current user needs to be a provider or have the 'All Providers' permission for this report");
				return ReportNonModalSelection.None;
			}
			switch(displayReport.InternalName) {
				case "ODToday"://Today
					using(FormRpProdInc formRpProdInc=new FormRpProdInc()) {
						formRpProdInc.DailyMonthlyAnnual="Daily";
						formRpProdInc.DateStart=DateTime.Today;
						formRpProdInc.DateEnd=DateTime.Today;
						formRpProdInc.ShowDialog();
					}
					ReportRunL.LogOpened(displayReport.InternalName,"Production and Income report run for today.");
					break;
				case "ODYesterday"://Yesterday
					using(FormRpProdInc formRpProdInc = new FormRpProdInc()) {
						formRpProdInc.DailyMonthlyAnnual="Daily";
						if(DateTime.Today.DayOfWeek==DayOfWeek.Monday) {
							formRpProdInc.DateStart=DateTime.Today.AddDays(-3);
							formRpProdInc.DateEnd=DateTime.Today.AddDays(-3);
						}
						else {
							formRpProdInc.DateStart=DateTime.Today.AddDays(-1);
							formRpProdInc.DateEnd=DateTime.Today.AddDays(-1);
						}
						formRpProdInc.ShowDialog();
					}
					ReportRunL.LogOpened(displayReport.InternalName,"Production and Income report run for yesterday.");
					break;
				case "ODThisMonth"://This Month
					using(FormRpProdInc formRpProdInc = new FormRpProdInc()) {
						formRpProdInc.DailyMonthlyAnnual="Monthly";
						formRpProdInc.DateStart=new DateTime(DateTime.Today.Year,DateTime.Today.Month,1);
						formRpProdInc.DateEnd=new DateTime(DateTime.Today.AddMonths(1).Year,DateTime.Today.AddMonths(1).Month,1).AddDays(-1);
						formRpProdInc.ShowDialog();
					}
					ReportRunL.LogOpened(displayReport.InternalName,"Production and Income report run for this month.");
					break;
				case "ODLastMonth"://Last Month
					using(FormRpProdInc formRpProdInc = new FormRpProdInc()) {
						formRpProdInc.DailyMonthlyAnnual="Monthly";
						formRpProdInc.DateStart=new DateTime(DateTime.Today.AddMonths(-1).Year,DateTime.Today.AddMonths(-1).Month,1);
						formRpProdInc.DateEnd=new DateTime(DateTime.Today.Year,DateTime.Today.Month,1).AddDays(-1);
						formRpProdInc.ShowDialog();
					}
					ReportRunL.LogOpened(displayReport.InternalName,"Production and Income report run for last month.");
					break;
				case "ODThisYear"://This Year
					using(FormRpProdInc formRpProdInc = new FormRpProdInc()) {
						formRpProdInc.DailyMonthlyAnnual="Annual";
						formRpProdInc.DateStart=new DateTime(DateTime.Today.Year,1,1);
						formRpProdInc.DateEnd=new DateTime(DateTime.Today.Year,12,31);
						formRpProdInc.ShowDialog();
					}
					ReportRunL.LogOpened(displayReport.InternalName,"Production and Income report run for this year.");
					break;
				case "ODMoreOptions"://More Options
					using(FormRpProdInc formRpProdInc = new FormRpProdInc()) {
						formRpProdInc.ShowDialog();
					}
					ReportRunL.LogOpened(displayReport.InternalName,"Production and Income report 'more options' accessed.");
					break;
				case "ODProviderPayrollSummary":
					using(FormRpProviderPayroll formRpProviderPayroll=new FormRpProviderPayroll()) {
						formRpProviderPayroll.ShowDialog();
					}
					ReportRunL.LogOpened(displayReport.InternalName,"Provider Payroll Summary report run.");
					break;
				case "ODProviderPayrollDetailed":
					using(FormRpProviderPayroll formRpProviderPayroll=new FormRpProviderPayroll(true)) {
						formRpProviderPayroll.ShowDialog();
					}
					ReportRunL.LogOpened(displayReport.InternalName,"Provider Payroll Detailed report run.");
					break;
				case "ODAdjustments"://Adjustments
					if(!HasProviders(EnumPermType.ReportDailyAllProviders)) {
						MsgBox.Show("FormReportsMore","The current user needs to be a provider or have the 'All Providers' permission for Daily reports");
						break;
					}
					using(FormRpAdjSheet formRpAdjSheet=new FormRpAdjSheet()) {
						formRpAdjSheet.ShowDialog();
					}
					ReportRunL.LogOpened(displayReport.InternalName,"Adjustments report run.");
					break;
				case "ODPayments"://Payments
					if(!HasProviders(EnumPermType.ReportDailyAllProviders)) {
						MsgBox.Show("FormReportsMore","The current user needs to be a provider or have the 'All Providers' permission for Daily reports");
						break;
					}
					using(FormRpPaySheet formRpPaySheet=new FormRpPaySheet()) {
						formRpPaySheet.ShowDialog();
					}
					ReportRunL.LogOpened(displayReport.InternalName,"Daily Payments report run.");
					break;
				case DisplayReports.ReportNames.Procedures://Daily Procedures before 24.4: its row is the itemized Procedures report now.
				case DisplayReports.ReportNames.ProceduresIndividual://Procedures (itemized, non-modal)
					if(!HasProviders(EnumPermType.ReportDailyAllProviders)) {
						MsgBox.Show("FormReportsMore","The current user needs to be a provider or have the 'All Providers' permission for Daily reports");
						break;
					}
					ReportRunL.LogOpened(displayReport.InternalName,"Procedures report run.");
					ShowNonModalReport(new FormRpProcedures());
					return ReportNonModalSelection.Shown;
				case DisplayReports.ReportNames.ProductionByProcedure://Production by Procedure
					if(!HasProviders(EnumPermType.ReportDailyAllProviders)) {
						MsgBox.Show("FormReportsMore","The current user needs to be a provider or have the 'All Providers' permission for Daily reports");
						break;
					}
					using(FormRpProcSheet formRpProcSheet=new FormRpProcSheet()) {
						formRpProcSheet.ShowDialog();
					}
					ReportRunL.LogOpened(displayReport.InternalName,"Production by Procedure report run.");
					break;
				case DisplayReports.ReportNames.ODProcOverpaid:
					ReportRunL.LogOpened(displayReport.InternalName,"Procedures overpaid report run.");
					return ReportNonModalSelection.ODProcsOverpaid;
				case "ODWriteoffs"://Writeoffs
					if(!HasProviders(EnumPermType.ReportDailyAllProviders)) {
						MsgBox.Show("FormReportsMore","The current user needs to be a provider or have the 'All Providers' permission for Daily reports");
						break;
					}
					using(FormRpWriteoffSheet formRpWriteoffSheet=new FormRpWriteoffSheet()) {
						formRpWriteoffSheet.ShowDialog();
					}
					ReportRunL.LogOpened(displayReport.InternalName,"Daily Writeoffs report run.");
					break;
				case DisplayReports.ReportNames.IncompleteProcNotes://Incomplete Procedure Notes
					ReportRunL.LogOpened(displayReport.InternalName,"Daily Procedure Notes report run.");
					return ReportNonModalSelection.IncompleteProcNotes;
				case "ODRoutingSlips"://Routing Slips
					using(FormRpRouting formRpRouting=new FormRpRouting()) {
						formRpRouting.DateSelected=dateSelected;
						formRpRouting.ShowDialog();
					}
					ReportRunL.LogOpened(displayReport.InternalName,"Routing Slips report run.");
					break;
				case "ODNetProdDetailDaily":
					if(!HasProviders(EnumPermType.ReportProdIncAllProviders)) {
						MsgBox.Show("FormReportsMore","The current user needs to be a provider or have the 'All Providers' permission for this report");
						break;
					}
					using(FormRpNetProdDetail formRpNetProdDetail=new FormRpNetProdDetail(true)) {
						formRpNetProdDetail.ShowDialog();
					}
					ReportRunL.LogOpened(displayReport.InternalName,"Daily Net Prod report run.");
					break;
				case DisplayReports.ReportNames.UnfinalizedInsPay:
					ReportRunL.LogOpened(displayReport.InternalName,"Unfinalized Insurance Payment report run.");
					return ReportNonModalSelection.UnfinalizedInsPay;
				case DisplayReports.ReportNames.PatPortionUncollected:
					ReportRunL.LogOpened(displayReport.InternalName,"Patient Portion Uncollected report run.");
					return ReportNonModalSelection.PatPortionUncollected;
				case "ODAgingAR"://Aging of Accounts Receivable Report
					using(FormRpAging formRpAging=new FormRpAging()) {
						formRpAging.ShowDialog();
					}
					ReportRunL.LogOpened(displayReport.InternalName,"Aging of A/R report run.");
					break;
				case DisplayReports.ReportNames.ClaimsNotSent://Claims Not Sent
					ReportRunL.LogOpened(displayReport.InternalName,"Claims Not Sent report run.");
					return ReportNonModalSelection.UnsentClaim;
				case "ODCapitation"://Capitation Utilization
					using(FormRpCapitation formRpCapitation=new FormRpCapitation()) {
						formRpCapitation.ShowDialog();
					}
					ReportRunL.LogOpened(displayReport.InternalName,"Capitation report run.");
					break;
				case "ODFinanceCharge"://Finance Charge Report
					using(FormRpFinanceCharge formRpFinanceCharge=new FormRpFinanceCharge()) {
						formRpFinanceCharge.ShowDialog();
					}
					ReportRunL.LogOpened(displayReport.InternalName,"Finance Charges report run.");
					break;
				case DisplayReports.ReportNames.OutstandingInsClaims://Outstanding Insurance Claims
					ReportRunL.LogOpened(displayReport.InternalName,"Outstanding Insurance Claims report run.");
					return ReportNonModalSelection.OutstandingIns;
				case DisplayReports.ReportNames.ProcNotBilledIns://Procedures Not Billed to Insurance
					ReportRunL.LogOpened(displayReport.InternalName,"Procedures not billed to insurance report run.");
					return ReportNonModalSelection.ProcNotBilledIns;
				case "ODPPOWriteoffs"://PPO Writeoffs
					using(FormRpPPOwriteoffs formRpPPOwriteoffs=new FormRpPPOwriteoffs()) {
						formRpPPOwriteoffs.ShowDialog();
					}
					ReportRunL.LogOpened(displayReport.InternalName,"PPO Writeoffs report run.");
					break;
				case "ODPaymentPlans"://Payment Plans
					using(FormRpPayPlans formRpPayPlans=new FormRpPayPlans()) {
						formRpPayPlans.ShowDialog();
					}
					ReportRunL.LogOpened(displayReport.InternalName,"Payment Plans report run.");
					break;
				case "ODReceivablesBreakdown"://Receivable Breakdown
					using(FormRpReceivablesBreakdown formRpReceivablesBreakdown = new FormRpReceivablesBreakdown()) {
						formRpReceivablesBreakdown.ShowDialog();
					}
					ReportRunL.LogOpened(displayReport.InternalName,"Receivable Breakdown report run.");
					break;
				case "ODUnearnedIncome"://Unearned Income
					using(FormRpUnearnedIncome formRpUnearnedIncome=new FormRpUnearnedIncome()) {
						formRpUnearnedIncome.ShowDialog();
					}
					ReportRunL.LogOpened(displayReport.InternalName,"Unearned Income report run.");
					break;
				case "ODInsuranceOverpaid"://Insurance Overpaid
					using(FormRpInsOverpaid formRpInsOverpaid=new FormRpInsOverpaid()) {
						formRpInsOverpaid.ShowDialog();
					}
					ReportRunL.LogOpened(displayReport.InternalName,"Insurance Overpaid report run.");
					break;
				case "ODPresentedTreatmentProd"://Treatment Planned Presenter
					using(FormRpPresentedTreatmentProduction formRpPresentedTreatmentProduction=new FormRpPresentedTreatmentProduction()) {
						formRpPresentedTreatmentProduction.ShowDialog();
					}
					ReportRunL.LogOpened(displayReport.InternalName,"Treatment Plan Presenter report run.");
					break;
				case "ODTreatmentPresentationStats"://Treatment Planned Presenter
					using(FormRpTreatPlanPresentationStatistics formRpTreatPlanPresentationStatistics = new FormRpTreatPlanPresentationStatistics()) {
						formRpTreatPlanPresentationStatistics.ShowDialog();
					}
					ReportRunL.LogOpened(displayReport.InternalName,"Treatment Plan Presented Procedures report run.");
					break;
				case "ODInsurancePayPlansPastDue"://Insurance Payment Plans
					using(FormRpInsPayPlansPastDue formRpInsPayPlansPastDue = new FormRpInsPayPlansPastDue()) {
						formRpInsPayPlansPastDue.ShowDialog();
					}
					ReportRunL.LogOpened(displayReport.InternalName,"Insurance Payment Plan report run.");
					break;
				case DisplayReports.ReportNames.InsAging://Insurance Aging Report
					using(FormRpInsAging formRpInsAging=new FormRpInsAging()) {
						formRpInsAging.ShowDialog();
					}
					ReportRunL.LogOpened(displayReport.InternalName,"Insurance Aging report run");
					break;
				case DisplayReports.ReportNames.CustomAging://Insurance Aging Report
					ReportRunL.LogOpened(displayReport.InternalName,"Custom Aging report run");
					return ReportNonModalSelection.CustomAging;
				case "ODActivePatients"://Active Patients
					using(FormRpActivePatients formRpActivePatients=new FormRpActivePatients()) {
						formRpActivePatients.ShowDialog();
					}
					ReportRunL.LogOpened(displayReport.InternalName,"Active Patients report run.");
					break;
				case "ODAppointments"://Appointments
					using(FormRpAppointments formRpAppointments=new FormRpAppointments()) {
						formRpAppointments.ShowDialog();
					}
					ReportRunL.LogOpened(displayReport.InternalName,"Appointments report run.");
					break;
				case "ODBirthdays"://Birthdays
					using(FormRpBirthday formRpBirthday=new FormRpBirthday()) {
						formRpBirthday.ShowDialog();
					}
					ReportRunL.LogOpened(displayReport.InternalName,"Birthdays report run.");
					break;
				case "ODBrokenAppointments"://Broken Appointments
					using(FormRpBrokenAppointments formRpBrokenAppointments=new FormRpBrokenAppointments()) {
						formRpBrokenAppointments.ShowDialog();
					}
					ReportRunL.LogOpened(displayReport.InternalName,"Broken Appointments report run.");
					break;
				case "ODInsurancePlans"://Insurance Plans
					using(FormRpInsCo formRpInsCo=new FormRpInsCo()) {
						formRpInsCo.ShowDialog();
					}
					ReportRunL.LogOpened(displayReport.InternalName,"Insurance Plans report run.");
					break;
				case "ODNewPatients"://New Patients
					using(FormRpNewPatients formRpNewPatients=new FormRpNewPatients()) {
						formRpNewPatients.ShowDialog();
					}
					ReportRunL.LogOpened(displayReport.InternalName,"New Patients report run.");
					break;
				case "ODPatientsRaw"://Patients - Raw
					if(!Security.IsAuthorized(EnumPermType.UserQuery)) {
						break;
					}
					using(FormRpPatients formRpPatients=new FormRpPatients()) {
						formRpPatients.ShowDialog();
					}
					ReportRunL.LogOpened(displayReport.InternalName,"Patients - Raw report run.");
					break;
				case "ODPatientNotes"://Patient Notes
					if(!Security.IsAuthorized(EnumPermType.UserQuery)) {
						break;
					}
					using(FormSearchPatNotes formSearchPatNotes=new FormSearchPatNotes()) {
						formSearchPatNotes.ShowDialog();
					}
					ReportRunL.LogOpened(displayReport.InternalName,"Patient Notes report run.");
					break;
				case "ODPrescriptions"://Prescriptions
					using(FormRpPrescriptions formRpPrescriptions=new FormRpPrescriptions()) {
						formRpPrescriptions.ShowDialog();
					}
					ReportRunL.LogOpened(displayReport.InternalName,"Rx report run.");
					break;
				case "ODProcedureCodes"://Procedure Codes - Fee Schedules
					using(FormRpProcCodes formRpProcCodes=new FormRpProcCodes()) {
						formRpProcCodes.ShowDialog();
					}
					ReportRunL.LogOpened(displayReport.InternalName,"Procedure Codes - Fee Schedules report run.");
					break;
				case "ODReferralsRaw"://Referrals - Raw
					if(!Security.IsAuthorized(EnumPermType.UserQuery)) {
						break;
					}
					using(FormRpReferrals formRpReferrals=new FormRpReferrals()) {
						formRpReferrals.ShowDialog();
					}
					ReportRunL.LogOpened(displayReport.InternalName,"Referrals - Raw report run.");
					break;
				case "ODReferralAnalysis"://Referral Analysis
					using(FormRpReferralAnalysis formRpReferralAnalysis=new FormRpReferralAnalysis()) {
						formRpReferralAnalysis.ShowDialog();
					}
					ReportRunL.LogOpened(displayReport.InternalName,"Referral Analysis report run.");
					break;
				case DisplayReports.ReportNames.ReferredProcTracking://Referred Proc Tracking
					using(FormReferralProcTrack formReferralProcTrack=new FormReferralProcTrack()) {
						formReferralProcTrack.ShowDialog();
						if(!formReferralProcTrack.IsOpeningTold) {//else the OpenPMS API entered it with the first question
							ReportRunL.LogOpened(displayReport.InternalName,"ReferredProcTracking report run.");
						}
					}
					break;
				case DisplayReports.ReportNames.TreatmentFinder://Treatment Finder
					ReportRunL.LogOpened(displayReport.InternalName,"Treatment Finder report run.");
					return ReportNonModalSelection.TreatmentFinder;
				case "ODRawScreeningData"://Raw Screening Data
					if(!Security.IsAuthorized(EnumPermType.UserQuery)) {
						break;
					}
					using(FormRpPHRawScreen formRpPHRawScreen=new FormRpPHRawScreen()) {
						formRpPHRawScreen.ShowDialog();
					}
					ReportRunL.LogOpened(displayReport.InternalName,"PH Raw Screening");
					break;
				case "ODRawPopulationData"://Raw Population Data
					if(!Security.IsAuthorized(EnumPermType.UserQuery)) {
						break;
					}
					using(FormRpPHRawPop formRpPHRawPop=new FormRpPHRawPop()) {
						formRpPHRawPop.ShowDialog();
					}
					ReportRunL.LogOpened(displayReport.InternalName,"PH Raw population");
					break;
				case "ODDentalSealantMeasure"://FQHC Dental Sealant Measure
					if(Clinics.GetClinicNumsOfAll(Security.CurUser).Count>0) {
						MsgBox.Show("FormReportsMore","This report is for all clinics together. It is not available to a user who is limited to some clinics.");
						break;
					}
					using(FormRpDentalSealantMeasure formRpDentalSealantMeasure=new FormRpDentalSealantMeasure()) {
						formRpDentalSealantMeasure.ShowDialog();
					}
					ReportRunL.LogOpened(displayReport.InternalName,"FQHC Dental Sealant Measure report run.");
					break;
				case DisplayReports.ReportNames.UdsPlus://UDS+ Report for FQHC Dental Services (25.4). The window logs each run and each saved file.
					using(FormRpUdsPlus formRpUdsPlus=new FormRpUdsPlus()) {
						formRpUdsPlus.ShowDialog();
					}
					break;
				case "ODEligibilityFile"://Eligibility File
					using(FormRpArizonaPrimaryCareEligibility formRpArizonaPrimaryCareEligibility=new FormRpArizonaPrimaryCareEligibility()) {
						formRpArizonaPrimaryCareEligibility.ShowDialog();
					}
					ReportRunL.LogOpened(displayReport.InternalName,"Arizona Primary Care Eligibility");
					break;
				case "ODEncounterFile"://Encounter File
					using(FormRpArizonaPrimaryCareEncounter formRpArizonaPrimaryCareEncounter=new FormRpArizonaPrimaryCareEncounter()) {
						formRpArizonaPrimaryCareEncounter.ShowDialog();
					}
					ReportRunL.LogOpened(displayReport.InternalName,"Arizona Primary Care Encounter");
					break;
				case "ODDiscountPlan"://Discount Plans
					using(FormRpDiscountPlan formRpDiscountPlan=new FormRpDiscountPlan()) {
						formRpDiscountPlan.ShowDialog();
					}
					ReportRunL.LogOpened(displayReport.InternalName,"Discount Plans report run.");
					break;
				case "ODMonthlyProductionGoal"://Monthly Production Goal
					using(FormRpProdGoal formRpProdGoal=new FormRpProdGoal()) {
						formRpProdGoal.ShowDialog();
					}
					ReportRunL.LogOpened(displayReport.InternalName,"Monthly Production Goal report run.");
					break;
				case "ODHiddenPaySplits":
					using(FormRpHiddenPaySplits formRpHiddenPaySplits=new FormRpHiddenPaySplits()) {
						formRpHiddenPaySplits.ShowDialog();
					}
					ReportRunL.LogOpened(displayReport.InternalName,"Hidden PaySplits report run.");
					break;
				case "ODDynamicPayPlanOvercharged":
					ReportRunL.LogOpened(displayReport.InternalName,"Payment Plans Overcharged report run.");
					return ReportNonModalSelection.DPPOvercharged;
				case DisplayReports.ReportNames.EraAutoProcessed:
					if(!OpenPmsDentalBusiness.Api.ReportsArea.ReportOpenings.IsTold(OpenPmsDentalBusiness.Api.ApiOperations.GetEraAutoProcessedReport)) {//else the OpenPMS API enters it with the window's first question
						ReportRunL.LogOpened(displayReport.InternalName,"ERAs Automatically Processed report run.");
					}
					return ReportNonModalSelection.EraAutoProcessed;
				case DisplayReports.ReportNames.InsPendingSupplementals://Insurance Pending Supplementals (non-modal)
					ReportRunL.LogOpened(displayReport.InternalName,"Insurance Pending Supplementals report run.");
					ShowNonModalReport(new FormRpInsPendingSupplementals());
					return ReportNonModalSelection.Shown;
				default:
					MsgBox.Show("FormReportsMore","Error finding the report");
					break;
			}
			return ReportNonModalSelection.None;
		}

		///<summary>Shows a non-modal report window after the current message is handled. Called from the Standard Reports window, that window closes
		///first and the main window becomes active again; showing the report afterwards keeps it in front of the main window. The main window's own
		///switch (FormOpenDental.NonModalReportSelectionHelper) does not need to know these reports: OpenReportHelper returns
		///ReportNonModalSelection.Shown for them, which that switch ignores.</summary>
		private static void ShowNonModalReport(Form form) {
			//RPT-PERIOD part 2: the report opens after this window closes, so it is handed this window's period now.
			FormReportsMore formReportsMore=Application.OpenForms.OfType<FormReportsMore>().FirstOrDefault();
			if(formReportsMore!=null && formReportsMore.TryGetReportRange(out DateTime dateFrom,out DateTime dateTo)) {
				ReportPeriodRows.HandOver(form,dateFrom,dateTo);
			}
			Form formMain=Application.OpenForms.OfType<FormOpenDental>().FirstOrDefault();
			if(formMain==null || formMain.IsDisposed || !formMain.IsHandleCreated) {
				form.Show();
				return;
			}
			formMain.BeginInvoke(new Action(() => {
				if(form.IsDisposed) {
					return;
				}
				form.Show();
				if(form.WindowState==FormWindowState.Minimized) {
					form.WindowState=FormWindowState.Normal;
				}
				form.BringToFront();
			}));
		}

		private void butLaserLabels_Click(object sender,EventArgs e) {
			using FormRpLaserLabels formRpLaserLabels = new FormRpLaserLabels();
			formRpLaserLabels.ShowDialog();
		}

		private void setupToolStripMenuItem_Click(object sender,EventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.Setup)) {
				return;
			}
			using FormReportSetup formReportSetup = new FormReportSetup(0,false); //no need to pass in a usergroupnum.
			if(formReportSetup.ShowDialog()==DialogResult.OK) {
				_isArizonaPrimaryCareUsed=null;
				FillLists();
			}
		}

		private void butPatList_Click(object sender,EventArgs e) {
			using FormPatListEHR2014 formPatListEHR2014=new FormPatListEHR2014();
			formPatListEHR2014.ShowDialog();
		}

		private void butPatExport_Click(object sender,EventArgs e) {
			using FormEhrPatientExport formEhrPatientExport=new FormEhrPatientExport();
			formEhrPatientExport.ShowDialog();
		}
		
		private void picturePracticeByNumbers_Click(object sender,EventArgs e) {
			PracticeByNumbers.ShowPage();
		}

	}

	///<summary>Used in FormReportsMore to indicate that a non-modal window should be shown.</summary>
	public enum ReportNonModalSelection {
		///<summary></summary>
		None,
		///<summary></summary>
		TreatmentFinder,
		///<summary></summary>
		OutstandingIns,
		///<summary></summary>
		UnfinalizedInsPay,
		///<summary></summary>
		UnsentClaim,
		CustomAging,
		IncompleteProcNotes,
		ProcNotBilledIns,
		ODProcsOverpaid,
		DPPOvercharged,
		PatPortionUncollected,
		EraAutoProcessed,
		///<summary>OpenReportHelper already opened the report's non-modal window (the reports added from 24.4 on). Nothing more to do.</summary>
		Shown,
	}

}