#region using
using System;
using System.Collections;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Printing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using System.Xml;
using CodeBase;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.AppointmentsArea;
using OpenPmsDentalBusiness.Api.Clinical;
using OpenPmsDentalBusiness.Api.ImagesArea;
using OpenPmsDentalBusiness.Api.Procs;
using OpenPmsDentalBusiness.Api.Hl7;
using OpenPmsDentalBusiness.HL7;
using SparksToothChart;
using OpenPmsDental.Bridges;
using System.Drawing.Imaging;
using ApiSaveScope=OpenPmsDentalBusiness.Api.ApiSaveScope;
using PatientEditReads=OpenPmsDentalBusiness.Api.PatientsArea.PatientEditReads;
//using System.Threading;//no threading in UI
#endregion using

namespace OpenPmsDental {
	///<summary></summary>
	public partial class ControlChart:UserControl	{
		#region Fields - Public
		///<summary>public for plugins.</summary>
		public bool IsTreatmentNoteChanged;
		public LayoutManagerForms LayoutManager=new LayoutManagerForms();
		///<summary>This is a reference to the _pd in FormOpenDental.</summary>
		public PatientData Pd;
		#endregion Fields - Public

		#region Fields - Private
		///<summary>The Layout button's drop-down menu. LayoutToolBar fills it again each time it lays out the toolbar.</summary>
		private ContextMenuStrip _contextMenuStripLayout;
		///<summary>Locker for Apteryx Thumbnail downloads</summary>
		private object _apteryxLocker=new object();
		///<summary>This is a list that is 1:1 with what's showing in current tab.</summary>
		private List<ImageInfo> _listImageInfos;
		///<summary>SPEED step 3: loads the small pictures of the strip in the background.</summary>
		private PictureLoader<Bitmap> _pictureLoaderThumbnails;
		///<summary>a list of the hidden teeth as strings. Includes "1"-"32", and "A"-"Z"</summary>
		private List<string> _listHiddenTeeth;
		///<summary>A list of the DefNums that is 1:1 with the image tabs that are showing.</summary>
		private List<long> _listDefNumsVisImageCats;
		private ProcButton[] _procButtonArray;
		///<summary>This is a filtered list containing only TP procedures.  It's also already sorted by priority and tooth number.</summary>
		private List<Procedure> _listProceduresTPs;
		///<summary>A specific reference to the "eRx" button.  This special reference helps us refresh the notification text on the button after the user changes.</summary>
		private ODToolBarButton toolBarButtonErx;
		private int _chartScrollValue;
		///<summary>Can be null if user has not set up any views.  Defaults to first in list when starting up.</summary>
		private ChartView _chartViewDisplay;
		/// <summary>The default 96 dpi width of the columnHeader stored within the listViewButtons control prior to applying any zoom adjustments.</summary>
		private int _columnHeaderDefaultSize;
		///<summary>The time that we started our last prog note search.</summary>
		private DateTime _dateTimeLastSearch;
		//private Family _family;
		///<summary>Store the default max value since we adjust this when sorting the grid after clicking on a column header.</summary>
		private int _maxPageRowsDefaultGridProg;
		private int _heightHeadingPrint;
		private bool _isHeadingPrinted;
		private float _heightTabProcOrig96=0;
		private int _yValImageSplitterOriginal;
		private bool _isInitializedOnStartup;
		///<summary>True while the eCW medical panel (webViewEcw) shows eCW's page, false when it is blank.</summary>
		private bool _isEcwPanelShown;
		///<summary>Counts the eCW panel's page loads, so a load that a newer one replaced while the browser was starting does not navigate.</summary>
		private int _countEcwPanelLoads;
		///<summary>The start of the eCW panel's browser, once.</summary>
		private System.Threading.Tasks.Task _taskEcwPanelInit;
		///<summary>This keeps track of if the progress notes are being filled.</summary>
		private bool _isFillingProgNotes;
		///<summary>For various reasons, this module can become unselected while clicking around, and there are certain actions we shouldn't take if this happens. See IsPatientNull for further comments.</summary>
		private bool _isModuleSelected;
		/// <summary>TextSearch has changed, but we are waiting for a short time before performing the search.</summary>
		private bool _isSearchPending;
		///<summary>List of images that have been downloaded from Apteryx.</summary>
		private List<ApteryxThumbnail> _listApteryxThumbnails;
		private List<ChartView> _listChartViews;
		///<summary>List of procedures added via quick add or procedure button.  Cleared for each user click before adding.</summary>
		private List<Procedure> _listProceduresCharted=null;
		///<summary>LINGUAL-V: the procedures being charted whose surfaces said L5, marked as a lingual Class V once AddProcHelper has saved them.</summary>
		private List<Procedure> _listProceduresLingualClassV=new List<Procedure>();
		///<summary>List of all procedures (except deleted status) for the current patient.</summary>
		private List<Procedure> _listProcedures;
		///<summary>List containing only rows showing in gridPlanned, can be the same as _tablePlannedAll</summary>
		private List<DataRow> _listDataRowsPlannedAppts;
		private List<ProcButtonQuick> _listProcButtonQuicks;
		///<summary>Used to determine what date the Tooth Chart should display.  Each unique date will have a tick on the time bar.</summary>
		private List<DateTime> _listDateTimesProcedures;
		///<summary>A subset of DataSetMain.  The procedures with valid dates that were skipped when drawing the graphical toothchart</summary>
		private List<DataRow> _listDataRowsProcsSkipped;
		///<summary>A copy of ProcList used to revert list of DataRows back to normal ChartModule after switching to IsTpCharting view.</summary>
		private List<DataRow> _listDataRowsProcsOrig;
		///<summary>A subset of DataSetMain.  The procedures that need to be drawn in the graphical tooth chart.</summary>
		private List<DataRow> _listDataRowsProcsForGraphical;
		///<summary>The control right under the date slider in the current sheet layout, which the TextBelow strip pushes down while it has text
		///(LayoutTextBelow, TC-5), or null; and the place the sheet layout gave it.</summary>
		private Control _controlUnderTextBelow;
		private Rectangle _rectangleUnderTextBelow;
		///<summary>The minimum size the sheet layout gave _controlUnderTextBelow (SheetUtil.SetControlSizeAndAnchors sets it to the field's size). While the
		///strip has text the control is shorter than its field, so LayoutTextBelow lowers the minimum height and puts this back when the text goes.</summary>
		private Size _sizeMinimumUnderTextBelow;
		///<summary>True when the current sheet layout places the date slider (its field TrackToothProcDates), so the TextBelow strip is shown under it
		///while it has text. A custom layout without the slider never shows the strip (LayoutTextBelowAfterSheet, TC-5).</summary>
		private bool _isTextBelowSliderPlaced;
		///<summary>The rows in the prog notes table that matched the last time we searched.</summary>
		private List<DataRow> _listDataRowsSearchResults=new List<DataRow>();
		///<summary>List of every open FormErx per PatNum.  This is to ensure we only open 1 FormErx per PatNum.</summary>
		private List<FormErx> _listFormErxs=new List<FormErx>();
		///<summary>Used to cache the selected AptNums of the items in the main grid, to reselect them after a refresh.</summary>
		private List<long> _listAptNumsSelected=new List<long>();
		///<summary>This gets lazy loaded from db the first time a user clicks to add a procedure.  That way, it can be reused a few times for each new procedure added without going back to db.  Needed in Procedures.ComputeEstimates and Fees.GetListFromObjects.</summary>
		private List<SubstitutionLink> _listSubstitutionLinks;
		///<summary>Deep copy of ToothInitials that is used to fill the Tooth Chart when the track bar date changes. Currently only adds / removes missing teeth due to extractions.</summary>
		private List<ToothInitial> _listToothInitialsCopy;
		///<summary>A subset of _listToothInitials containing just the text entries.</summary>
		private List<ToothInitial> _listToothInitialsText;
		///<summary>List of all TPs for the current patient.  Does not include Saved status.</summary>
		private List<TreatPlan> _listTreatPlans;
		private bool _isMouseDownOnImageSplitter;
		private int _originalImageMousePos;
		private int _countPagesPrinted;
		private int _countPages;
		//private Patient _patient;
		///<summary>Full path to the patient folder, including \ on the end.  Could be null if a patient folder could not be created / found.</summary>
		private string _patFolder;
		///<summary>Gets updated to PatCur.PatNum that the last security log was made with so that we don't make too many security logs for this patient.  When _patNumLast no longer matches PatCur.PatNum (e.g. switched to a different patient within a module), a security log will be entered.  Gets reset (cleared and the set back to PatCur.PatNum) any time a module button is clicked which will cause another security log to be entered.</summary>
		private long _patNumLast;
		///<summary>Used for MenuItemPopup() to tell which row the user clicked on.  Currently only for gridPtInfo</summary>
		private Point _pointLastClicked;
		///<summary>The previous text we used when searching prog notes. Used in optimizing the search results</summary>
		private string _searchTextPrevious="";
		private long _patNumPrevious;
		private ProcStat _procStatNew;
		///<summary>Keeps track of which tab is selected. It's the index of the selected tab.</summary>
		private int _idxImageTabSelected=0;
		///<summary>The class that controls all child control placement and anchoring based off of selected sheetDef layout.</summary>
		private SheetLayoutController _sheetLayoutController;
		private DateTime _dateTimeShowEnd;
		private DateTime _dateTimeShowStart;
		private DataTable _tablePlannedAll;
		//<summary>Thread that downloads Apteryx images.</summary>
		//private ODThread _threadImageRequest;
		private System.Windows.Forms.Timer timerSearch;
		///<summary>Relays commands to SparksToothChart.ToothChartWrapper, the only tooth chart.</summary>
		private ToothChartRelay _toothChartRelay;
		#endregion Fields - Private

		///<summary>The pictures of the toolbar's ImageList by index (UI-9b-1, docs/port-notes/UI-9b.md): the purposes of today's ImageIndex
		///pictures in their order, as icons (ToolBarOD.SetImageListIcons), so a plug-in's button set by ImageIndex (ContrChart.LayoutToolBar_end)
		///still shows the same purpose. The module's own buttons take an EnumIcons; program links add their pictures after these by key.</summary>
		public static readonly EnumIcons[] ArrayIconsImageList=new EnumIcons[] {
			EnumIcons.PatSelect,EnumIcons.Rx,EnumIcons.PerioChart,EnumIcons.Anesthesia,EnumIcons.CommLog,EnumIcons.Print
		};

		#region Constructor
		///<summary></summary>
		public ControlChart() {
			Logger.LogToPath("Ctor",LogPath.Startup,LogPhase.Start);
			InitializeComponent();
			ToolBarMain.SetImageListIcons(ArrayIconsImageList);//UI-9b-1: the list of icons (program links and plug-ins add to it)
			Font=LayoutManagerForms.FontInitial;
			this.toothChartWrapper = new SparksToothChart.ToothChartWrapper();//these lines were causing designer to crash
			this.toothChartWrapper.ColorBackground = System.Drawing.Color.FromArgb(((int)(((byte)(150)))), ((int)(((byte)(145)))), ((int)(((byte)(152)))));
			this.toothChartWrapper.Cursor = System.Windows.Forms.Cursors.Default;
			this.toothChartWrapper.CursorTool = SparksToothChart.CursorTool.Pointer;
			this.toothChartWrapper.DrawMode = OpenPmsDentalBusiness.DrawingMode.Simple2D;
			this.toothChartWrapper.Location = new System.Drawing.Point(0, 26);
			this.toothChartWrapper.Name = "toothChartWrapper";
			this.toothChartWrapper.PerioMode = false;
			this.toothChartWrapper.Size = new System.Drawing.Size(410, 307);
			this.toothChartWrapper.TabIndex = 194;
			this.toothChartWrapper.Visible = false;
			this.toothChartWrapper.SegmentDrawn += new SparksToothChart.ToothChartDrawEventHandler(this.toothChart_SegmentDrawn);
			this.toothChartWrapper.ToothSelectionsChanged += new SparksToothChart.ToothChartSelectionEventHandler(this.toothChart_ToothSelectionsChanged);
			LayoutManager.Add(toothChartWrapper,this);
			if(CultureInfo.CurrentCulture.Name.EndsWith("CA")) {//Canadian. en-CA or fr-CA
				//panelQuickButtons.Enabled=false;
				butBF.Text=Lan.g(this,"B/V");//vestibular instead of facial
				butV.Text=Lan.g(this,"5");
			}
			else {
				menuItemLabFee.Visible=false;
				menuItemLabFeeDetach.Visible=false;
			}
			timerSearch=new System.Windows.Forms.Timer();
			timerSearch.Interval=500;
			timerSearch.Tick += _timerSearch_Tick;
			timerSearch.Enabled=true;
			//no need to remove event handler... ContrChart always exists 1:1 per instance of the program.
			ODEvent.Fired+=ErxBrowserClosed;
			Logger.LogToPath("Ctor",LogPath.Startup,LogPhase.End);
			_columnHeaderDefaultSize=listViewButtons.Width-10;//10 pixels leaves a buffer to prevent text from being cutoff on the right-hand side of the listView
			columnHeader1.Width=LayoutManager.Scale(_columnHeaderDefaultSize);
		}
		#endregion Constructor

		#region Events
		///<summary>Used when an image thumbnail is clicked at the bottom of the Chart. This event bubbles up to the form, which then calls ControlImagesJ.LaunchFloater().</summary>
		[Browsable(false)]
		[DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
		public event EventHandler<EventArgsImageClick> EventImageClick=null;
		#endregion Events

		#region Enums
		private enum EnumSkippedRow {
			None,
			Security,
			RxSecurity,
			SheetSecurity,
			Complete,
			Attached,
			LinkedToOrthoCase,
			AttachedToPreauth,
			NoneButCannotDelete
		}
		#endregion Enums

		#region Properties
		///<summary>List of tab titles for the TabProc control. Used to get accurate preview in sheet layout design view. Returns a list of one item called "Tab" if something goes wrong.</summary>
		public List<string> GetListTabProcPageTitles() {
			List<string> listTabTitles=tabControlProc.TabPages.OfType<UI.TabPage>().Select(x => x.Text).ToList();
			if(listTabTitles.IsNullOrEmpty()) {
				listTabTitles=new List<string>() { "Tab" };
			}
			return listTabTitles;
		}

		///<summary>True if the chart view allows TP Charting or "Is TP View" is checked.</summary>
		private bool GetIsTPChartingAvailable() {
			if(_chartViewDisplay!=null && _chartViewDisplay.IsTpCharting){
				return true;
			}
			if(checkTPChart.Checked){
				return true;
			}
			return false;
		}
		#endregion Properties

		#region Methods - Event Handlers - Buttons
		private void butBig_Click(object sender,EventArgs e) {		
		}

		private void butChartViewAdd_Click(object sender,EventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.ChartViewsEdit)) {
				return;
			}
			int selectedIndex=gridChartViews.GetSelectedIndex();
			using FormChartView formChartView=new FormChartView();
			formChartView.ChartViewCur=new ChartView();
			formChartView.ChartViewCur.IsNew=true;
			formChartView.ChartViewCur.ItemOrder=ListOrder.GetNext(ChartViews.GetDeepCopy().ConvertAll(x => x.ItemOrder));
			if(checkAppt.Checked) {
				formChartView.ChartViewCur.ObjectTypes+=1;
			}
			if(checkComm.Checked) {
				formChartView.ChartViewCur.ObjectTypes+=2;
			}
			if(checkCommFamily.Checked) {
				formChartView.ChartViewCur.ObjectTypes+=4;
			}
			if(checkCommSuperFamily.Checked) {
				formChartView.ChartViewCur.ObjectTypes+=256;
			}
			if(checkTasks.Checked) {
				formChartView.ChartViewCur.ObjectTypes+=8;
			}
			if(checkEmail.Checked) {
				formChartView.ChartViewCur.ObjectTypes+=16;
			}
			if(checkLabCase.Checked) {
				formChartView.ChartViewCur.ObjectTypes+=32;
			}
			if(checkRx.Checked) {
				formChartView.ChartViewCur.ObjectTypes+=64;
			}
			if(checkSheets.Checked) {
				formChartView.ChartViewCur.ObjectTypes+=128;
			}
			if(checkShowTP.Checked) {
				formChartView.ChartViewCur.ProcStatuses+=1;
			}
			if(checkShowC.Checked) {
				formChartView.ChartViewCur.ProcStatuses+=2;
			}
			if(checkShowE.Checked) {
				formChartView.ChartViewCur.ProcStatuses+=4;
			}
			if(checkShowR.Checked) {
				formChartView.ChartViewCur.ProcStatuses+=16;
			}
			if(checkShowCn.Checked) {
				formChartView.ChartViewCur.ProcStatuses+=64;
			}
			if(formChartView.ChartViewCur.IsNew) {
				formChartView.ChartViewCur.IsTpCharting=true;//default to TP view for new chart views
			}
			formChartView.ChartViewCur.SelectedTeethOnly=checkShowTeeth.Checked;
			formChartView.ChartViewCur.ShowProcNotes=checkNotes.Checked;
			formChartView.ChartViewCur.IsAudit=checkAudit.Checked;
			formChartView.ShowDialog();
			FillChartViewsGrid();
			int index=_listChartViews.Count-1;
			if(index<0) { //If there are no chart views, then we do not set a selected chart view, simply return.
				return;
			}
			if(formChartView.DialogResult==DialogResult.Cancel) {
				if(selectedIndex.Between(0,index)) { //if the user cancelled, i.e. did not add a chart, set to the originally selected value
					index=selectedIndex;
				}
				else { 
					index=0;//if the originally selected index is no longer a valid index, set to the first chart view.
				}
			}
			gridChartViews.SetSelected(index,true);
			SetChartView(_listChartViews[index]);
		}

		private void butChartViewDown_Click(object sender,EventArgs e) {
			MoveChartView(Direction.Down);
		}

		private void butChartViewUp_Click(object sender,EventArgs e) {
			MoveChartView(Direction.Up);
		}

		private void MoveChartView(Direction direction) {
			if(!Security.IsAuthorized(EnumPermType.ChartViewsEdit)) {
				return;
			}
			if(gridChartViews.SelectedIndices.Length==0) {
				MsgBox.Show(this,"Please select a view first.");
				return;
			}
			if(gridChartViews.GetSelectedIndex()!=-1) {
				int oldIdx=gridChartViews.GetSelectedIndex();
				int newIdx=oldIdx+(int)direction;
				SwapChartViews(newIdx,oldIdx);
			}
		}

		private enum Direction {
			Up=-1,
			Down=1,
		}

		private void SwapChartViews(int newIdx,int oldIdx) {
			if(!newIdx.Between(0,_listChartViews.Count-1)) {
				return;//can't move up or down any more
			}
			if(!SetupSaveL.TrySave(() => ChartViews.Move(_listChartViews,oldIdx,newIdx))) {
				FillChartViewsGrid();
				return;
			}
			FillChartViewsGrid();
			gridChartViews.SetSelected(newIdx,true);
			SetChartView(_listChartViews[newIdx]);
		}


		private void butNewTP_Click(object sender,EventArgs e) {
			using ApiSaveScope apiSaveScope=SavesOfChart();//READS-CHART
			using FormTreatPlanCurEdit formTreatPlanCurEdit=new FormTreatPlanCurEdit();
			formTreatPlanCurEdit.TreatPlanCur=new TreatPlan() {
				Heading=TreatPlans.GetHeading(TreatPlans.HEADING_INACTIVE),
				Note=PrefC.GetString(PrefName.TreatmentPlanNote),
				PatNum=Pd.PatNum,
				TPStatus=TreatPlanStatus.Inactive,//the window finds the type itself
			};
			formTreatPlanCurEdit.ShowDialog();
			if(formTreatPlanCurEdit.DialogResult!=DialogResult.OK) {
				return;
			}
			FillTreatPlans();
			_listTreatPlans.ForEach(x => gridTreatPlans.SetSelected(_listTreatPlans.IndexOf(_listTreatPlans.FirstOrDefault(y => y.TreatPlanNum==x.TreatPlanNum)),
				formTreatPlanCurEdit.TreatPlanCur.TreatPlanNum==x.TreatPlanNum));
			if(gridTreatPlans.GetSelectedIndex()>-1) {
				gridTreatPlans.ScrollToIndex(gridTreatPlans.GetSelectedIndex());
			}
			ModuleSelected(Pd.PatNum);//refreshes TPs
		}

		private void butShowDateRange_Click(object sender,EventArgs e) {
			using FormChartViewDateFilter formChartViewDateFilter=new FormChartViewDateFilter();
			formChartViewDateFilter.DateStart=_dateTimeShowStart;
			formChartViewDateFilter.DateEnd=_dateTimeShowEnd;
			formChartViewDateFilter.ShowDialog();
			if(formChartViewDateFilter.DialogResult!=DialogResult.OK) {
				return;
			}
			_dateTimeShowStart=formChartViewDateFilter.DateStart;
			_dateTimeShowEnd=formChartViewDateFilter.DateEnd;
			if(gridChartViews.ListGridRows.Count>0) {//enable custom view label
				labelCustView.Visible=true;
			}
			chartCustViewChanged=true; 
			FillDateRange();
			FillProgNotes();
		}
		#endregion Methods - Event Handlers - Buttons

		#region Methods - Event Handlers - ChartViews Clicked
		private void ChartViewsCellClicked(ODGridClickEventArgs e) {
			SetChartView(_listChartViews[e.Row]);
			gridChartViews.SetSelected(e.Row,true);
			RefreshModuleScreen(false);//Update UI to reflect any changed dynamic SheetDefs.
			LayoutControls();//Changes the progress notes grid width, which changes the layout.
		}

		private void ChartViewsDoubleClicked(ODGridClickEventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.ChartViewsEdit)) {
				return;
			}
			using FormChartView formChartView=new FormChartView();
			formChartView.ChartViewCur=_listChartViews[e.Row];
			formChartView.ShowDialog();
			FillChartViewsGrid();
			int count=_listChartViews.Count;
			if(count==0) {
				FillProgNotes();
				return;//deleted last view, so display default
			}
			if(formChartView.ChartViewCur.ItemOrder!=0 && e.Row < count) {
				gridChartViews.SetSelected(e.Row,true);
				SetChartView(_listChartViews[e.Row]);
			}
			else {
				gridChartViews.SetSelected(0,true);
				SetChartView(_listChartViews[0]);
			}
			RefreshModuleScreen(false);//Update UI to reflect any changed dynamic SheetDefs.
			LayoutControls();
		}
		#endregion Methods - Event Handlers - ChartViews Clicked

		#region Methods - Event Handlers - Checkboxes
		private void checkToday_CheckedChanged(object sender,EventArgs e) {
			if(checkToday.Checked) {
				textDate.Text=DateTime.Today.ToShortDateString();
			}
			else {
				//
			}
		}

		private void checkTPChart_Click(object sender,EventArgs e) {
			if(gridChartViews.ListGridRows.Count>0) {
				labelCustView.Visible=true;
			}
			if(_chartViewDisplay!=null) {
				_chartViewDisplay.IsTpCharting=((UI.CheckBox)sender).Checked;
			}
			chartCustViewChanged=true;
			FillProgNotes();
		}

		///<summary>Uses the UserODPref to store ShowAutomatedCommlog separately from the chart module.</summary>
		private void checkShowCommAuto_Click(object sender,EventArgs e) {
			UserOdPref userOdPrefShowAutoCommlog=UserOdPrefs.GetFirstOrNewByUserAndFkeyType(Security.CurUser.UserNum,UserOdFkeyType.ShowAutomatedCommlog);
			userOdPrefShowAutoCommlog.ValueString=POut.Bool(checkShowCommAuto.Checked);
			UserOdPrefs.Upsert(userOdPrefShowAutoCommlog);
			DataValid.SetInvalid(InvalidType.UserOdPrefs);
			if(!_isModuleSelected) {
				return;
			}
			ModuleSelected(Pd.PatNum);
		}
		#endregion Methods - Event Handlers - Checkboxes

		#region Methods - Event Handlers - ErxBrowsers
		///<summary>CRITICAL: If we ever decide to launch eRx in an eternal browser window again, then we will need another way to sync the medications from eRx.  If we use an external browser window, then we have no way to know when the user is done with the exernal browser, and therefore we would not know when to sync.  Currently this event function knows when the browser closes, so we know when to sync.</summary>
		private void ErxBrowserClosed(ODEventArgs e) {
			if(e.EventType!=ODEventType.ErxBrowserClosed) {
				return;
			}
			Patient patient=(Patient)e.Tag;
			if(patient==null) {
				return;//A subwindow of FormErx was opened due to a link being clicked into a new window instance.
			}
			//Remove the FormErx session from the list so that another FormErx can be opened for this patient if the user tries again.
			FormErx formErx=_listFormErxs.Find(x=>x.PatientCur.PatNum==patient.PatNum);
			_listFormErxs.Remove(formErx);
			if(IsPatientNull() || Pd.PatNum!=patient.PatNum) {
				return;//FormErx was closed for another patient.
			}
			//Refresh prescriptions from the eRx vendor, since the user probably just added at least one. Not throttled: the user just used eRx.
			this.Cursor=Cursors.WaitCursor;
			Application.DoEvents();
			if(NewCropRefreshPrescriptions(isForced:true)) {
				ModuleSelected(Pd.PatNum);
			}
			RefreshDoseSpotNotifications(isForced:true);
			this.Cursor=Cursors.Default;
		}
		#endregion Methods - Event Handlers - ErxBrowsers

		#region Methods - Event Handlers - Forms
		/// <summary>Event handler for closing FormExamSheets when it is non-modal.</summary>
		private void FormExamSheets_FormClosing(object sender,FormClosingEventArgs e) {
			long formPatNum=((FormExamSheets)sender).PatNum;
			if(!IsPatientNull() && Pd.PatNum==formPatNum) { //Only refresh if we have a patient selected and are currently on the chart module matching this exam sheet.
				if(IsReadThroughApi) {//READS-CHART
					ModuleSelected(formPatNum);
					return;
				}
				Pd.TableProgNotes=ChartModules.GetProgNotes(formPatNum,checkAudit.Checked,GetChartModuleComponents());
				RefreshModuleScreen();
			}
		}

		/// <summary>Event handler for closing FormSheetFillEdit when it is non-modal.</summary>
		private void FormSheetFillEdit_FormClosing(object sender,FormClosingEventArgs e) {
			FormSheetFillEdit formSheetFillEdit=((FormSheetFillEdit)sender);
			if(formSheetFillEdit.DialogResult!=DialogResult.OK || IsPatientNull()) {
				return;
			}
			//If the user deleted the sheet, forcefully refresh the chart module regardless of what patient is selected.
			//Otherwise; only refresh the chart module if the same patient is selected.
			if(formSheetFillEdit.SheetCur==null || formSheetFillEdit.SheetCur.PatNum==Pd.PatNum) {
				ModuleSelected(Pd.PatNum);
			}
		}
		#endregion Methods - Event Handlers - Forms

		#region Methods - Event Handlers - Grids
		private void gridChartViews_CellClick(object sender,ODGridClickEventArgs e) {
			ChartViewsCellClicked(e);
		}

		private void gridChartViews_DoubleClick(object sender,ODGridClickEventArgs e) {
			ChartViewsDoubleClicked(e);
		}

		private void gridProg_CellClick(object sender,ODGridClickEventArgs e) {
			DataTable tableProgNotes=Pd.TableProgNotes;
			//DataRow rowClicked=progNotes.Rows[e.Row];
			DataRow dataRowClicked=(DataRow)gridProg.ListGridRows[e.Row].Tag;
			long procNum=PIn.Long(dataRowClicked["ProcNum"].ToString());
			if(procNum==0) {//if not a procedure
				return;
			}
			long codeNum=PIn.Long(dataRowClicked["CodeNum"].ToString());
			if(ProcedureCodes.GetStringProcCode(codeNum,doThrowIfMissing:false)!=ProcedureCodes.GroupProcCode) {//if not a group note
				return;
			}
			List<ProcGroupItem> listProcGroupItems=IsReadThroughApi ? Pd.ListProcGroupItems.FindAll(x => x.GroupNum==procNum) : ProcGroupItems.GetForGroup(procNum);
			//for(int i=0;i<progNotes.Rows.Count;i++){
			for(int i=0;i<gridProg.ListGridRows.Count;i++) {
				DataRow dataRow=(DataRow)gridProg.ListGridRows[i].Tag;
				if(dataRow["ProcNum"].ToString()=="0") {
					continue;
				}
				long procNum2=PIn.Long(dataRow["ProcNum"].ToString());
				for(int j=0;j<listProcGroupItems.Count;j++) {
					if(procNum2==listProcGroupItems[j].ProcNum) {
						gridProg.SetSelected(i,true);
					}
				}
			}
		}

		private void gridProg_ColumnSortClick(object sender,EventArgs e) {
			FillProgNotes(hasPageNav:false);
		}

		private void gridProg_MouseDown(object sender,MouseEventArgs e) {
			NoteRow_GridMouseDown(e);//FB-2a: leaving the row saves its note; a click on a note line opens it
			if(e.Button==MouseButtons.Right) {
				//This hook was here before we changed this method to be MouseDown instead of MouseUp
				Plugins.HookAddCode(this,"ContrChart.gridProg_MouseUp_end",menuProgRight,gridProg,Pd.Patient);
			}
		}

		private void gridPtInfo_CellDoubleClick(object sender,ODGridClickEventArgs e) {
			using ApiSaveScope apiSaveScope=SavesOfChart();//READS-CHART
			if(Plugins.HookMethod(this,"ContrChart.gridPtInfo_CellDoubleClick",Pd.Patient,Pd.Family,e,Pd.PatientNote)) {
				return;
			}
			if(TerminalActives.PatIsInUse(Pd.PatNum)) {
				MsgBox.Show(this,"Patient is currently entering info at a reception terminal.  Please try again later.");
				return;
			}
			if(TryOpenHealthWaiting(gridPtInfo.ListGridRows[e.Row])) {
				return;
			}
			if(gridPtInfo.ListGridRows[e.Row].Tag==null || gridPtInfo.ListGridRows[e.Row].Tag.ToString()=="DOB") {
				if(!Security.IsAuthorized(EnumPermType.PatientEdit)) {
					return;
				}
				bool isReadByWindow=PatientEditReads.IsOn();//READS-EDITPAT: it needs to know only who it is
				Patient patientToEdit=isReadByWindow ? Pd.Patient : GetPatientWhole();
				Family familyToEdit=isReadByWindow ? Pd.Family : GetFamilyWhole();
				if(PatientWindowsOpen!=null) {//FB-2d-2: beside the program
					long patNumShown=Pd.PatNum;
					BesideProgramWindows.ShowPatientEdit(PatientWindowsOpen,FindForm(),patientToEdit,familyToEdit,
						patientSaved => BesideProgramWindows.AfterPatientEdit(this,patNumShown,patientSaved,() => RefreshIfShowing(patNumShown,patientSaved!=null ? true : (bool?)null)));
					return;
				}
				using FormPatientEdit formPatientEdit=new FormPatientEdit();
				formPatientEdit.Patient=patientToEdit;
				formPatientEdit.Family=familyToEdit;
				formPatientEdit.IsNew=false;
				formPatientEdit.ShowDialog();
				if(formPatientEdit.DialogResult==DialogResult.OK) {
					GlobalFormOpenDental.PatientSelected(formPatientEdit.Patient,false);
				}
				ModuleSelected(Pd.PatNum);
				return;
			}
			if(new[] { "tabMedical","tabProblems","tabMedications","tabAllergies","tabTobaccoUse" }.Contains(gridPtInfo.ListGridRows[e.Row].Tag.ToString())) {
				using FormMedical formMedical=new FormMedical(Pd.PatientNote,Pd.Patient,gridPtInfo.ListGridRows[e.Row].Tag.ToString());
				formMedical.ShowDialog();
				ModuleSelected(Pd.PatNum);
				return;
			}
			if(gridPtInfo.ListGridRows[e.Row].Tag.ToString()=="Referral") {
				//RefAttach refattach=(RefAttach)gridPat.Rows[e.Row].Tag;
				FrmReferralsPatient frmReferralsPatient=new FrmReferralsPatient();
				frmReferralsPatient.PatNum=Pd.PatNum;
				frmReferralsPatient.ShowDialog();
				ModuleSelected(Pd.PatNum);
				return;
			}
			if(gridPtInfo.ListGridRows[e.Row].Tag.ToString()=="Payor Types") {
				using FormPayorTypes formPayorTypes=new FormPayorTypes();
				formPayorTypes.PatientCur=GetPatientWhole();
				formPayorTypes.ShowDialog();
				if(formPayorTypes.DialogResult==DialogResult.OK) {
					FillPtInfo();
				}
				return;
			}
			if(gridPtInfo.ListGridRows[e.Row].Tag.ToString()=="Broken Appts") {					
				return;//This row is just for display; it can't be edited.
			}
			if(gridPtInfo.ListGridRows[e.Row].Tag is PatFieldDef patFieldDef) {//patfield for an existing PatFieldDef
				Pd.FillIfNeeded(EnumPdTable.PatField);
				PatField patField=Pd.ListPatFields.Find(x=>x.FieldName==patFieldDef.FieldName);
				PatFieldL.OpenPatField(patField,patFieldDef,Pd.PatNum);
			}
			else if(gridPtInfo.ListGridRows[e.Row].Tag is PatField patField) {//PatField for a PatFieldDef that no longer exists
				using FormPatFieldEdit formPatFieldEdit=new FormPatFieldEdit(patField);
				formPatFieldEdit.ShowDialog();
			}
			ModuleSelected(Pd.PatNum);
		}

		private void gridPtInfo_MouseDown(object sender,MouseEventArgs e) {
			_pointLastClicked=e.Location;
		}

		private void gridTpProcs_CellDoubleClick(object sender,ODGridClickEventArgs e) {
			using ApiSaveScope apiSaveScope=SavesOfChart();//READS-CHART
			if(gridTpProcs.ListGridRows[e.Row].Tag==null) {
				return;//clicked on header row
			}
			ProcTP procTpSelected=(ProcTP)gridTpProcs.ListGridRows[e.Row].Tag;
			Procedure procedure=FormProcEdit.GetToOpen(procTpSelected.ProcNumOrig,Pd.PatNum);
			using FormProcEdit formProcEdit=new FormProcEdit(procedure,IsProcEditRead ? Pd.Patient : GetPatientWhole(),IsProcEditRead ? Pd.Family : GetFamilyWhole(),listToothInitials:Pd.ListToothInitials);
			if(IsProcEditRead) {//READS-CHART
				formProcEdit.FuncGetClaimProcHists=GetClaimProcHistsLater(procedure.ProcNum,isByPriority:true);
			}
			else {
				List<ClaimProc> listClaimProcs=ClaimProcs.RefreshForTP(Pd.PatNum);
				//generate a new loop list containing only the procs before this one in it
				List<ClaimProcHist> listClaimProcHistsLoop=new List<ClaimProcHist>();
				FillTreatPlanProcedures();
				for(int i=0;i<_listProceduresTPs.Count;i++) {
					if(_listProceduresTPs[i].ProcNum==procedure.ProcNum) {
						break;
					}
					listClaimProcHistsLoop.AddRange(ClaimProcs.GetHistForProc(listClaimProcs,_listProceduresTPs[i],_listProceduresTPs[i].CodeNum));
				}
				formProcEdit.ListClaimProcHistsLoop=listClaimProcHistsLoop;
				Pd.FillIfNeeded(EnumPdTable.ClaimProcHist);
				formProcEdit.ListClaimProcHists=Pd.ListClaimProcHists;
			}
			formProcEdit.ShowDialog();
			List<long> listSelectedTpNums=gridTreatPlans.SelectedIndices.Select(x => _listTreatPlans[x].TreatPlanNum).ToList();
			TreatPlanType treatPlanType=GetTreatPlanType(Pd.PatNum);
			AuditTreatPlans(Pd.PatNum,treatPlanType);
			if(IsReadThroughApi) {//READS-CHART: what changed comes with the save, and the selection stays
				ChartLook();
				return;
			}
			RefreshModuleData(Pd.PatNum,true);
			FillProgNotes();
			gridTreatPlans.SetAll(false);
			listSelectedTpNums.ForEach(x => gridTreatPlans.SetSelected(_listTreatPlans.IndexOf(_listTreatPlans.FirstOrDefault(y => y.TreatPlanNum==x)),true));
			FillTpProcs();
			for(int i=0;i<gridTpProcs.ListGridRows.Count;i++) {
				if(gridTpProcs.ListGridRows[i].Tag==null) {
					continue;
				}
				ProcTP procTp=(ProcTP)gridTpProcs.ListGridRows[i].Tag;
				gridTpProcs.SetSelected(i,(procTp.ProcNumOrig==procTpSelected.ProcNumOrig && procTp.TreatPlanNum==procTpSelected.TreatPlanNum));
			}
		}

		private void gridTreatPlans_CellClick(object sender,ODGridClickEventArgs e) {
			gridTpProcs.SetAll(false);
			FillTpProcs();
			FillToothChart(false);
		}

		private void gridTpProcs_CellClick(object sender,ODGridClickEventArgs e) {
			if(!CultureInfo.CurrentCulture.Name.EndsWith("CA")) {
				return;
			}
			if(gridTpProcs.ListGridRows[e.Row].Tag==null) {
				return;//skip any hightlighted subtotal lines
			}
			CanadianSelectedRowHelper(((ProcTP)gridTpProcs.ListGridRows[e.Row].Tag));
		}

			///<summary>Selects any associated lab procedures for the given selectedProcTp in gridTpProcs.</summary>
		private void CanadianSelectedRowHelper(ProcTP procTpSelected) {
			if(!CultureInfo.CurrentCulture.Name.EndsWith("CA")) {
				return;
			}
			Procedure procedureSelected=GetProcedureShown(procTpSelected.ProcNumOrig);
			if(procedureSelected==null) {
				return;
			}
			for(int i=0;i<gridTpProcs.ListGridRows.Count;i++) {
				if(gridTpProcs.ListGridRows[i].Tag==null) {
					continue;
				}
				ProcTP procTP=(ProcTP)gridTpProcs.ListGridRows[i].Tag;
				Procedure procedureLab=GetProcedureShown(procTP.ProcNumOrig);
				if(procedureLab==null) {
					continue;
				}
				if((procedureSelected.ProcNumLab==0 && procedureSelected.ProcNum==procedureLab.ProcNumLab)//we have selected a procedure attach any labs 
					|| (procedureSelected.ProcNumLab!=0 && procedureSelected.ProcNumLab==procedureLab.ProcNum)// we have selected a lab, attach procedures
					|| (procedureSelected.ProcNumLab!=0 && procedureSelected.ProcNumLab==procedureLab.ProcNumLab))//we have selected a lab, attach other labs
				{ 
					gridTpProcs.SetSelected(i, true);
				}
			}
			return;
		}

		private void gridTreatPlans_CellDoubleClick(object sender,ODGridClickEventArgs e) {
			using ApiSaveScope apiSaveScope=SavesOfChart();//READS-CHART
			TreatPlan treatPlan=_listTreatPlans[e.Row];
			using FormTreatPlanCurEdit formTreatPlanCurEdit=new FormTreatPlanCurEdit();
			formTreatPlanCurEdit.TreatPlanCur=treatPlan;
			formTreatPlanCurEdit.ShowDialog();
			if(formTreatPlanCurEdit.DialogResult!=DialogResult.OK) {
				return;
			}
			FillTreatPlans();
			_listTreatPlans.ForEach(x => gridTreatPlans.SetSelected(_listTreatPlans.IndexOf(_listTreatPlans.FirstOrDefault(y => y.TreatPlanNum==x.TreatPlanNum)),
				formTreatPlanCurEdit.TreatPlanCur.TreatPlanNum==x.TreatPlanNum));
			if(gridTreatPlans.GetSelectedIndex()>-1) {
				gridTreatPlans.ScrollToIndex(gridTreatPlans.GetSelectedIndex());
			}
			ModuleSelected(Pd.PatNum);
		}
		#endregion Methods - Event Handlers - Grids

		#region Methods - Event Handlers - LayoutMenuItems
		private void LayoutMenuItem_Click(object sender,EventArgs e) {
			ToolStripMenuItem menuItem=(sender as ToolStripMenuItem);
			if(menuItem.Tag is SheetDef sheetDef) {
				menuItem.Owner.Items.OfType<ToolStripMenuItem>().ForEach(x => x.Checked=(x==menuItem));
				_sheetLayoutController.InitLayoutForSheetDef(sheetDef,LayoutSheet_GetMode(),LayoutSheet_GetControlDict(),isUserSelection:true);
				LayoutControls();
				return;
			}
			Tool_Layout_Click();
		}
		#endregion Methods - Event Handlers - LayoutMenuItems

		#region Methods - Event Handlers - Lists
		///<summary>Updates priority of all selected procedures to the selected priority.</summary>
		private void listPriorities_MouseClick(object sender,MouseEventArgs e) {
			using ApiSaveScope apiSaveScope=SavesOfChart();//READS-CHART
			int clickedRow=listPriorities.IndexFromPoint(e.Location);
			if(clickedRow==-1) {
				return;//nothing clicked, do nothing.
			}
			List<long> listTreatPlanNumsSelected=new List<long>();
			listTreatPlanNumsSelected.AddRange(gridTreatPlans.SelectedIndices.Select(x => _listTreatPlans[x].TreatPlanNum));
			//Priority of Procedures is dependent on which TP it is attached to. Track selected procedures by TPNum and ProcNum
			List<Tuple<long,long>> listSelectedTpNumProcNums=new List<Tuple<long,long>>();
			listSelectedTpNumProcNums.AddRange(gridTpProcs.SelectedIndices.Where(x => gridTpProcs.ListGridRows[x].Tag!=null).Select(x => (ProcTP)gridTpProcs.ListGridRows[x].Tag)
				.Select(x => new Tuple<long,long>(x.TreatPlanNum,x.ProcNumOrig)));
			List<TreatPlanAttach> listTreatPlanAttachesAll=gridTreatPlans.SelectedIndices.ToList().SelectMany(x => (List<TreatPlanAttach>)gridTreatPlans.ListGridRows[x].Tag).ToList();
			List<TreatPlanAttach> listTreatPlanAttachesChanged=new List<TreatPlanAttach>();
			for(int i=0;i<gridTpProcs.SelectedIndices.Length;i++){
			//foreach(int selectedIdx in gridTpProcs.SelectedIndices) {
				if(gridTpProcs.ListGridRows[gridTpProcs.SelectedIndices[i]].Tag==null) {
					continue;//must be a header row.
				}
				ProcTP procTp=(ProcTP)gridTpProcs.ListGridRows[gridTpProcs.SelectedIndices[i]].Tag;
				TreatPlanAttach treatPlanAttach=listTreatPlanAttachesAll.FirstOrDefault(x => x.ProcNum==procTp.ProcNumOrig && x.TreatPlanNum==procTp.TreatPlanNum);
				if(treatPlanAttach==null) {
					continue;//should never happen.
				}
				treatPlanAttach.Priority=0;
				if(clickedRow>0) {//Not 'no priority'
					treatPlanAttach.Priority=(listPriorities.Items.GetObjectAt(clickedRow) as Def).DefNum;
				}
				listTreatPlanAttachesChanged.Add(treatPlanAttach);
			}
			if(!TreatPlansL.TrySave(this,() => TreatPlanAttaches.UpdatePriorities(listTreatPlanAttachesChanged,Pd.PatNum))) {
				ModuleSelected(Pd.PatNum);//MA-ROUTE-TP: the priorities as they are stored
				return;
			}
			TreatPlanType treatPlanType=GetTreatPlanType(Pd.PatNum);
			AuditTreatPlans(Pd.PatNum,treatPlanType);//consider adding logic here to update active plan priorities instead of calling the entire AuditPlans function
			listTreatPlanNumsSelected.ForEach(x => gridTreatPlans.SetSelected(_listTreatPlans.IndexOf(_listTreatPlans.FirstOrDefault(y => y.TreatPlanNum==x)),true));
			FillTpProcs();
			//Reselect TPs and Procs.
			for(int i=0;i<gridTpProcs.ListGridRows.Count;i++) {
				if(gridTpProcs.ListGridRows[i].Tag==null) {
					continue;
				}
				ProcTP procTp=(ProcTP)gridTpProcs.ListGridRows[i].Tag;
				gridTpProcs.SetSelected(i,listSelectedTpNumProcNums.Contains(new Tuple<long,long>(procTp.TreatPlanNum,procTp.ProcNumOrig)));
			}
		}

		private void listProcStatusCodes_MouseUp(object sender,MouseEventArgs e) {
			if(gridChartViews.ListGridRows.Count>0) {
				labelCustView.Visible=true;
			}
			chartCustViewChanged=true;
			FillProgNotes();
		}

		private void listViewImages_DoubleClick(object sender, EventArgs e) {
			if(listViewImages.SelectedIndices.Count==0) {
				return;//clicked on white space.
			}
			/*
			ApteryxImage apteryxImg=listViewImages.SelectedItems[0].Tag as ApteryxImage;
			if(apteryxImg!=null) {//can be other images or documents here. XVWeb downloads have tags to store info.
				string text=listViewImages.SelectedItems[0].Text;
				Bitmap bitmapApiImage=null;
				double fileSizeMB=(double)apteryxImg.FileSize/1024/1024;
				using FormProgress formProgress=new FormProgress(maxVal:fileSizeMB);
				formProgress.DisplayText="?currentVal MB of ?maxVal MB copied";
				ODThread ODThreadGetBitmap=new ODThread(new ODThread.WorkerDelegate((o) => {
					bitmapApiImage=XVWeb.GetBitmap(apteryxImg,formProgress);
				}));
				ODThreadGetBitmap.Name="DownloadApteryxImage"+apteryxImg.Id;
				ODThreadGetBitmap.Start(true);
				//display the progress dialog to the user:
				formProgress.ShowDialog();
				if(formProgress.DialogResult==DialogResult.Cancel) {
					ODThreadGetBitmap.QuitAsync();
					return;
				}
				if(!ODThreadGetBitmap.Join(2000)) {//give thread some time to finish before trying to display the image.
					//Join no longer aborts the thread (net10-plan, S3a-1): it finishes the download on its own and nothing reads its bitmap.
					MessageBox.Show(Lan.g(this,"The image did not finish downloading. Please try again."));
					return;
				}
				if(_formImageViewer==null || !_formImageViewer.Visible) {
					_formImageViewer=new FormImageViewer();
					_formImageViewer.Show();
				}
				if(_formImageViewer.WindowState==FormWindowState.Minimized) {
					_formImageViewer.WindowState=FormWindowState.Normal;
				}
				_formImageViewer.BringToFront();
				_formImageViewer.SetImage(bitmapApiImage,text);
				//if they want to save in the db & image doesn't already exist
				Document docSavedImage=XVWeb.SaveApteryxImageToDoc(apteryxImg,bitmapApiImage,_patCur);
				if(docSavedImage!=null) {
					listViewImages.SelectedItems[0].Tag=null;
					_listApteryxThumbnails.Remove(_listApteryxThumbnails.Find(x => x.Image.Id==apteryxImg.Id));//So that this image is not displayed twice
					int docListIndex=_arrayDocuments.GetLength(0);
					Array.Resize(ref _arrayDocuments,docListIndex+1);
					_arrayDocuments[docListIndex]=Documents.GetByNum(docSavedImage.DocNum);
					FillImages();
				}
				bitmapApiImage.Dispose();
				return;
			}*/
			ImageInfo imageInfo=_listImageInfos[listViewImages.SelectedIndices[0]];
			if(imageInfo.MountNum==0) {//Not a mount
				Document document=Pd.ListDocuments.Find(x=>x.DocNum==imageInfo.DocNum);
				if(document is null) {
					return;
				}
				if(!ImageHelper.IsPicture(document.FileName)) {//Not a picture file, try to launch the process
					try {
						FileAtoZ.StartProcess(StoredFiles.GetPath(GetPatFolder(),document));
					}
					catch(Exception ex) {
						MessageBox.Show(ex.Message);
					}
					return;
				}
			}
			EventImageClick?.Invoke(this,new EventArgsImageClick(Pd.PatNum,imageInfo.MountNum,imageInfo.DocNum));
			/*
			[(int)_arrayListVisImages[listViewImages.SelectedIndices[0]]];
			if(_formImageViewer==null || !_formImageViewer.Visible) {
				_formImageViewer=new FormImageViewer();
				_formImageViewer.Show();
			}
			if(_formImageViewer.WindowState==FormWindowState.Minimized) {
				_formImageViewer.WindowState=FormWindowState.Normal;
			}
			_formImageViewer.BringToFront();
			_formImageViewer.SetImage(document,_patCur.GetNameLF()+" - "
				+document.DateCreated.ToShortDateString()+": "+document.Description);*/
		}

		private void listViewImages_ItemMouseHover(object sender,ListViewItemMouseHoverEventArgs e) {
			Cursor=Cursors.Default;
		}
		#endregion Methods - Event Handlers - Lists

		#region Methods - Event Handlers - Menu Items
		private void menuItemChartBig_Click(object sender,EventArgs e) {
			//Check for patient because the tooth chart will be expecting data from a patient's chart.
			if(IsPatientNull()) {
				MsgBox.Show(this,"Please select a patient.");
				return;
			}
			FormToothChartingBig formToothChartingBig=new FormToothChartingBig(checkShowTeeth.Checked);
			formToothChartingBig.ListToothInitials=Pd.ListToothInitials;
			formToothChartingBig.ListDataRowsProcs=_listDataRowsProcsForGraphical;
			formToothChartingBig.ListOrthoHardwares=Pd.ListOrthoHardwares;
			formToothChartingBig.PatientCur=Pd.Patient.Copy();
			formToothChartingBig.ListAppointments=Pd.ListAppointments;
			formToothChartingBig.IsOrthoMode=checkOrthoMode.Checked;
			formToothChartingBig.Show();
		}

		private void menuItemChartSave_Click(object sender,EventArgs e) {
			//Check for patient because the tooth chart will be expecting data from a patient's chart.
			if(IsPatientNull()) {
				MsgBox.Show(this,"Please select a patient.");
				return;
			}
			long defNum=Defs.GetImageCat(ImageCategorySpecial.T);
			if(defNum==0) {//no category set for Tooth Charts.
				MessageBox.Show(Lan.g(this,"No Def set for Tooth Charts."));
				return;
			}
			Bitmap bitmapChart=null;
			//If current user is a provider with chart color preference turned on, we need to recolor the toothchart so that this isn't taken
			// into consideration when generating a printout. Then immediately switch it back.
			if(_toothChartRelay.HasToothColorUserPref()) {
				DrawProcGraphics(true);
				bitmapChart=_toothChartRelay.GetBitmap();
				DrawProcGraphics(false);
			}
			else {
				bitmapChart=_toothChartRelay.GetBitmap();
			}
			try {
				ImageStore.Import(bitmapChart,defNum,ImageType.Photo,GetPatientWhole(),doPrintHeading:true,documentOrigin:DocumentOrigin.ToothChart);
			}
			catch(Exception ex) {
				MessageBox.Show(Lan.g(this,"Unable to save file: ")+ex.Message);
				return;
			}
			finally {//Executes regardles of above returns in the catches, "Saved." msgbox will not show.
				if(bitmapChart!=null) {
					bitmapChart.Dispose();
					bitmapChart=null;
				}
			}
			MsgBox.Show(this,"Saved.");
		}

		private void menuItemDelete_Click(object sender,EventArgs e) {
			DeleteRows();
		}

		private void menuItemDoseSpotPendingPescr_Click(object sender,EventArgs e) {
			Tool_eRx_Click(true);
		}

		private void menuItemDoseSpotRefillReqs_Click(object sender,EventArgs e) {
			Tool_eRx_Click(true);
		}

		private void menuItemDoseSpotTransactionErrors_Click(object sender,EventArgs e) {
			Tool_eRx_Click(true);
		}

		private void menuItemEditSelected_Click(object sender,EventArgs e) {
			using ApiSaveScope apiSaveScope=SavesOfChart();//READS-CHART
			if(gridProg.SelectedIndices.Length==0) {
				MsgBox.Show(this,"Please select procedures first.");
				return;
			}
			DataRow dataRow;
			List<Procedure> listProcedures=new List<Procedure>();
			for(int i=0;i<gridProg.SelectedIndices.Length;i++) {
				dataRow=(DataRow)gridProg.ListGridRows[gridProg.SelectedIndices[i]].Tag;
				if(!CanEditRow(dataRow,isCheckDb:i==0,isSilent:false,listProcedures)) {//READS-CLINICAL: read once for all of them
					return;
				}
			}
			using FormProcEditAll formProcEditAll=new FormProcEditAll();
			formProcEditAll.ListProcedures=listProcedures;
			formProcEditAll.ListClaimProcsKnown=_chartModuleData?.Facts.ListClaimProcs;//READS-CLINICAL
			formProcEditAll.ShowDialog();
			if(formProcEditAll.DialogResult==DialogResult.OK) {
				ModuleSelected(Pd.PatNum);
			}
		}

		///<summary>Manuall refresh prescriptions from eRx.</summary>
		private void menuItemErxRefresh_Click(object sender,EventArgs e) {
			this.Cursor=Cursors.WaitCursor;
			Application.DoEvents();
			if(NewCropRefreshPrescriptions(isForced:true)) {
				ModuleSelected(Pd.PatNum);
			}
			RefreshDoseSpotNotifications(isForced:true);
			this.Cursor=Cursors.Default;
		}

		private void menuItemGroupMultiVisit_Click(object sender,EventArgs e) {
			using ApiSaveScope apiSaveScope=SavesOfChart();//READS-CHART
			FillProgNotes(retainToothSelection:true);//Refresh to ensure data is not stale before grouping.
			if(gridProg.SelectedIndices.Length==0) {
				return;
			}
			List<Procedure> listProcedures=new List<Procedure>();
			for(int i=0;i<gridProg.SelectedIndices.Count();i++) {
				DataRow dataRow=(DataRow)gridProg.ListGridRows[gridProg.SelectedIndices[i]].Tag;
				if(!CanGroupMultiVisit(dataRow,isCheckDb:i==0,isSilent:false)) {//READS-CLINICAL: read once for all of them
					return;
				}
				Procedure procedure=new Procedure();
				procedure.ProcNum=PIn.Long(dataRow["ProcNum"].ToString());
				procedure.ProcStatus=PIn.Enum<ProcStat>(dataRow["ProcStatus"].ToString());
				procedure.PatNum=Pd.PatNum;
				listProcedures.Add(procedure);
			}
			try {
				ProcMultiVisits.CreateGroup(listProcedures);
			}
			catch(OpenPmsDentalBusiness.Api.ApiException ex) {//MA-ROUTE-PROC
				ProceduresQuestionL.ShowRefusal(this,ex);
				return;
			}
			if(!IsReadThroughApi) {//else the answer of the save brings the module
				Pd.ClearAndFill(EnumPdTable.ProcMultiVisit);
			}
			FillProgNotes(retainToothSelection:true,isRefreshData:false);//Refresh to show potential status change.
			MsgBox.Show(this,"Done.");
		}

		private void menuItemGroupSelected_Click(object sender,EventArgs e) {
			using ApiSaveScope apiSaveScope=SavesOfChart();//READS-CHART
			List<Procedure> listProcedures=new List<Procedure>();
			if(!CanAddGroupNote(doGetProcNote:true,isSilent:false,listProcedures,isCheckDb:true)) {
				return;
			}
			Procedure procedureGroup=GroupNoteL.Insert(Pd.PatNum,listProcedures,out List<ProcGroupItem> listProcGroupItems);
			//FB-4a 2.5 (docs/specs/fb4-revisions.md; owner, 2026-12-15): the new group note opens the Group Note window, with Auto Note and the
			//procedures attached; it replaces FB-2a 3.6, where it opened for typing in its row.
			NoteRow_OpenNewGroupNote(procedureGroup,listProcGroupItems,listProcedures);
		}

		private void menuItemLabFee_Click(object sender,EventArgs e) {
			using ApiSaveScope apiSaveScope=SavesOfChart();//READS-CHART
			List<long> listProcNumsReg=new List<long>();
			List<long> listProcNumsLab=new List<long>();
			if(!CanAttachLabFee(isSilent:false,listProcNumsReg,listProcNumsLab)) {
				return;
			}
			List<ClaimProc> listClaimProcsForProc=GetClaimProcsOfRow(listProcNumsReg[0]);
			Procedure procedure=GetProcedureShown(listProcNumsReg[0]);
			if(Procedures.IsAttachedToClaim(procedure,listClaimProcsForProc)) {
				MsgBox.Show(this,Lan.g(this,"Cannot attach a lab fee to a procedure already on a claim."));
				return;
			}
			if(ProceduresArea.IsOn()) {
				AttachLabsRouted(listProcNumsReg[0],listProcNumsLab);//MA-ROUTE-PROC, ControlChart.Routed.cs
				return;
			}
			//We only alter the lab procedure(s), not the regular procedure.
			Procedure procedureLab=null;
			Procedure procedureOld;
			bool isAttachedToClaim=false;
			List<ClaimProc> listClaimProcsLab=ClaimProcs.RefreshForProcs(listProcNumsLab);
			for(int i=0;i<listProcNumsLab.Count;i++) {
				procedureLab=Procedures.GetOneProc(listProcNumsLab[i],false);
				listClaimProcsForProc=listClaimProcsLab.FindAll(x => x.ProcNum==listProcNumsLab[i]);
				if(Procedures.IsAttachedToClaim(procedureLab,listClaimProcsForProc)) {
					isAttachedToClaim=true;
					continue;
				}
				procedureOld=procedureLab.Copy();
				procedureLab.ProcNumLab=listProcNumsReg[0];
				Procedures.Update(procedureLab,procedureOld);
			}
			if(isAttachedToClaim){
				MsgBox.Show(this,"Skipped attaching one or more lab procedures because they are on a claim.");
			}
			if(procedureLab!=null) {
				CanadianLabFeeHelper(procedureLab.ProcNumLab);
			}
			ModuleSelected(Pd.PatNum);
		}

		private void menuItemLabFeeDetach_Click(object sender,EventArgs e) {
			using ApiSaveScope apiSaveScope=SavesOfChart();//READS-CHART
			if(gridProg.SelectedIndices.Length!=1) {
				MsgBox.Show(this,"Please select exactly one lab procedure first.");
				return;
			}
			DataRow dataRow=(DataRow)gridProg.ListGridRows[gridProg.SelectedIndices[0]].Tag;
			if(!CanDetachLabFee(dataRow,isSilent:false)) {
				return;
			}
			Procedure procedureLab=Procedures.GetOneProc(PIn.Long(dataRow["ProcNum"].ToString()),false);
			List<ClaimProc> listClaimProcsForProc=GetClaimProcsOfRow(procedureLab.ProcNum);
			if(Procedures.IsAttachedToClaim(procedureLab,listClaimProcsForProc)) {
				MsgBox.Show(this,"Cannot detach a lab procedure already on a claim.");
				return;
			}
			if(ProceduresArea.IsOn()) {
				DetachLabRouted(procedureLab.ProcNum);//MA-ROUTE-PROC, ControlChart.Routed.cs
				return;
			}
			Procedure procedureOld=procedureLab.Copy();
			procedureLab.ProcNumLab=0;
			Procedures.Update(procedureLab,procedureOld);
			CanadianLabFeeHelper(procedureOld.ProcNumLab);
			ModuleSelected(Pd.PatNum);
		}

		///<summary>Just prior to displaying the context menu, enable or disables the UnmaskSSN option</summary>
		private void MenuItemPopupUnmaskDOB(object sender,EventArgs e) {
			ToolStripMenuItem menuItemDOB=gridPtInfo.ContextMenuStrip.Items.OfType<ToolStripMenuItem>().FirstOrDefault(x => x.Name=="ViewDOB");
			if(menuItemDOB==null) { 
				return;//Should not happen
			}
			ToolStripSeparator menuItemSeperator=gridPtInfo.ContextMenuStrip.Items.OfType<ToolStripSeparator>().FirstOrDefault();//the first separator, the grid's
			if(menuItemSeperator==null) { 
				return;//Should not happen
			}
			int idxRowClick=gridPtInfo.PointToRow(_pointLastClicked.Y);
			int idxColClick=gridPtInfo.PointToCol(_pointLastClicked.X);//Make sure the user clicked within the bounds of the grid.
			if(idxRowClick>-1 && idxColClick>-1 && (gridPtInfo.ListGridRows[idxRowClick].Tag!=null)
				&& gridPtInfo.ListGridRows[idxRowClick].Tag is string
				&& ((string)gridPtInfo.ListGridRows[idxRowClick].Tag=="DOB")) 
			{
				if(Security.IsAuthorized(EnumPermType.PatientDOBView,true) 
					&& gridPtInfo.ListGridRows[idxRowClick].Cells[gridPtInfo.ListGridRows[idxRowClick].Cells.Count-1].Text!="") 
				{
					menuItemDOB.Visible=true;
					menuItemDOB.Enabled=true;
				}
				else {
					menuItemDOB.Visible=true;
					menuItemDOB.Enabled=false;
				}
				menuItemSeperator.Visible=true;
				menuItemSeperator.Enabled=true;
				return;
			}
			menuItemDOB.Visible=false;
			menuItemDOB.Enabled=false;
			if(gridPtInfo.ContextMenuStrip.Items.OfType<ToolStripMenuItem>().Count(x => x.Available)>1) {//Available: Visible is false until the menu shows
				//There is more than one item showing, we want the seperator.
				menuItemSeperator.Visible=true;
				menuItemSeperator.Enabled=true;
				return;
			}
			//We dont want the separator to be there with only one option.
			menuItemSeperator.Visible=false;
			menuItemSeperator.Enabled=false;
		}

		private void menuItemPrintDay_Click(object sender,EventArgs e) {
			if(gridProg.SelectedIndices.Length==0) {
				MsgBox.Show(this,"Please select at least one item first.");
				return;
			}
			if(!IsChartComplete()) {//a part of the day can be among the older ones
				return;
			}
			DataRow dataRow=(DataRow)gridProg.ListGridRows[gridProg.SelectedIndices[0]].Tag;
			//hospitalDate=PIn.DateT(row["ProcDate"].ToString());
			//Store the state of all checkboxes in temporary variables
			bool showRx=this.checkRx.Checked;
			bool showComm=this.checkComm.Checked;
			bool showApt=this.checkAppt.Checked;
			bool showEmail=this.checkEmail.Checked;
			bool showTask=this.checkTasks.Checked;
			bool showLab=this.checkLabCase.Checked;
			bool showSheets=this.checkSheets.Checked;
			bool showTeeth=this.checkShowTeeth.Checked;
			bool showAudit=this.checkAudit.Checked;
			DateTime dateStartShow=_dateTimeShowStart;
			DateTime dateEndShow=_dateTimeShowEnd;
			bool showTP=this.checkShowTP.Checked;
			bool showComplete=this.checkShowC.Checked;
			bool showExist=this.checkShowE.Checked;
			bool showRefer=this.checkShowR.Checked;
			bool showCond=this.checkShowCn.Checked;
			bool showProcNote=this.checkNotes.Checked;
			bool isCustomView=this.chartCustViewChanged;
			//Set the checkboxes to desired values for print out
			checkRx.Checked=false;
			checkComm.Checked=false;
			checkAppt.Checked=false;
			checkEmail.Checked=false;
			checkTasks.Checked=false;
			checkLabCase.Checked=false;
			checkSheets.Checked=false;
			checkShowTeeth.Checked=false;
			checkAudit.Checked=false;
			_dateTimeShowStart=PIn.DateT(dataRow["ProcDate"].ToString());
			_dateTimeShowEnd=PIn.DateT(dataRow["ProcDate"].ToString());
			checkShowTP.Checked=false;
			checkShowC.Checked=true;
			checkShowE.Checked=false;
			checkShowR.Checked=false;
			checkShowCn.Checked=false;
			checkNotes.Checked=true;
			chartCustViewChanged=true;//custom view will not reset the check boxes so we force it true.
			//Fill progress notes with only desired rows to be printed, then print.
			object[] objectArray={checkComm.Checked,checkAppt.Checked};
			Plugins.HookAddCode(this,"ControlChart.menuItemPrintDay_Click_update",objectArray);
			checkComm.Checked=(bool)objectArray[0];
			checkAppt.Checked=(bool)objectArray[1];
			if(Plugins.HookMethod(this,"ControlChart.menuItemPrintDay_Click_fillProgNotes")) {
				//We're not really sure why this hook was requested. Perhaps they are running FillProgNotes in a slightly different way.
				goto HookSkipFillProgressNotes;
			}
			FillProgNotes();
			HookSkipFillProgressNotes:
			if(gridProg.ListGridRows.Count==0) {
				MsgBox.Show(this,"No completed procedures or notes to print");
			}
			else {
				_countPagesPrinted=0;
				_isHeadingPrinted=false;
				try {
					PrinterL.TryPrintOrDebugRpPreview(pd2_PrintPageDay,
						PrintedItem.OfPatient(PrintedKind.HospitalDayReport,Pd.PatNum),
						margins:new Margins(0,0,0,0),
						printoutOrigin:PrintoutOrigin.AtMargin
					);
				}
				catch {
				}
			}
			//Set Date values and checkboxes back to original values, then refill progress notes.
			//hospitalDate=DateTime.MinValue;
			checkRx.Checked=showRx;
			checkComm.Checked=showComm;
			checkAppt.Checked=showApt;
			checkEmail.Checked=showEmail;
			checkTasks.Checked=showTask;
			checkLabCase.Checked=showLab;
			checkSheets.Checked=showSheets;
			checkShowTeeth.Checked=showTeeth;
			checkAudit.Checked=showAudit;
			_dateTimeShowStart=dateStartShow;
			_dateTimeShowEnd=dateEndShow;
			checkShowTP.Checked=showTP;
			checkShowC.Checked=showComplete;
			checkShowE.Checked=showExist;
			checkShowR.Checked=showRefer;
			checkShowCn.Checked=showCond;
			checkNotes.Checked=showProcNote;
			chartCustViewChanged=isCustomView;
			FillProgNotes();
		}

		private void menuItemPrintProg_Click(object sender,EventArgs e) {
			Tool_Print_Click();
		}

		private void menuItemPrintRouteSlip_Click(object sender,EventArgs e) {
			if(!CanPrintRoutingSlip(isSilent: false)) {
				return;
			}
			//for now, this only allows one type of routing slip.  But it could be easily changed.
			using FormRpRouting formRpRouting=new FormRpRouting();
			formRpRouting.AptNum=PIn.Long(((DataRow)gridProg.ListGridRows[gridProg.SelectedIndices[0]].Tag)["AptNum"].ToString());
			List<SheetDef> listSheetDefsCustom=SheetDefs.GetCustomForType(SheetTypeEnum.RoutingSlip);
			if(listSheetDefsCustom.Count==0) {
				formRpRouting.SheetDefNum=0;
			}
			else {
				formRpRouting.SheetDefNum=listSheetDefsCustom[0].SheetDefNum;
			}
			formRpRouting.ShowDialog();
		}

		private void menuItemRxManage_Click(object sender,EventArgs e) {
			using ApiSaveScope apiSaveScope=SavesOfChart();//READS-CHART
			using FormRxManage formRxManage=new FormRxManage(Pd.Patient);
			formRxManage.ShowDialog();
			ModuleSelected(Pd.PatNum);
		}

		private void menuItemSetComplete_Click(object sender,EventArgs e) {
			using ApiSaveScope apiSaveScope=SavesOfChart();//READS-CHART
			if(!IsAuditMode(isSilent:false)) {
				return;
			}
			//get list of DataRows from the selected row's tags in gridProg, in case the grid is refilled and our selections are cleared
			//(happens if right-clicking and marking a task done and with the prompt message box up another task is edited before pressing the OK button)
			List<DataRow> listDataRowsSelected=gridProg.SelectedIndices.Where(x => x>-1 && x<gridProg.ListGridRows.Count)
				.Select(x => (DataRow)gridProg.ListGridRows[x].Tag).ToList();
			long patNum=Pd.PatNum;//local patNum variable to make sure the patient hasn't changed since the above list was created
			#region One Appointment
			bool isSilent=!CanDisplayAppointment();
			List<Appointment> listAppointmentsShown=IsReadThroughApi ? _chartModuleData?.Facts.ListAppointments : null;//the check reads them anew, and the Chart can be drawn anew behind the question
			if(CanCompleteAppointment(isCheckDb:true,isSilent:isSilent)) {
				if(!isSilent && !MsgBox.Show(this,MsgBoxButtons.OKCancel,"Set appointment complete?")) {
					return;
				}
				DataRow dataRowApt=listDataRowsSelected.First();
				Appointment appointment=Appointments.GetOneApt(PIn.Long(dataRowApt["AptNum"].ToString()));
				if(appointment==null) {//deleted while the question was open
					ChangedElsewhereL.ShowChosenGone(this);
					ModuleSelected(patNum);
					return;
				}
				if(ProceduresArea.IsOn()) {
					CompleteAppointmentRouted(appointment,listAppointmentsShown?.Find(x => x.AptNum==appointment.AptNum));//MA-ROUTE-PROC, ControlChart.Routed.cs
					ModuleSelected(Pd.PatNum);
					return;
				}
				DateTime datePrevious=appointment.DateTStamp;
				InsSub insSub1=InsSubs.GetSub(PatPlans.GetInsSubNum(Pd.ListPatPlans,PatPlans.GetOrdinal
					(PriSecMed.Primary,Pd.ListPatPlans,Pd.ListInsPlans,Pd.ListInsSubs)),Pd.ListInsSubs);
				InsSub insSub2=InsSubs.GetSub(PatPlans.GetInsSubNum(Pd.ListPatPlans,PatPlans.GetOrdinal(PriSecMed.Secondary,Pd.ListPatPlans,Pd.ListInsPlans,Pd.ListInsSubs)),Pd.ListInsSubs);
				ApptStatus apptStatusOld=appointment.AptStatus;
				Appointments.SetAptStatusComplete(appointment,insSub1.PlanNum,insSub2.PlanNum);
				AutomationL.Trigger(EnumAutomationTrigger.ApptComplete,null,appointment.PatNum);
				Appointments.TryAddPerVisitProcCodesToAppt(appointment,apptStatusOld);
				ODEvent.Fire(ODEventType.AppointmentEdited,appointment);
				List<Procedure> listProceduresForAppt=Procedures.GetProcsForSingle(appointment.AptNum,false);
				bool removeCompletedProcs=ProcedureL.DoRemoveCompletedProcs(appointment,listProceduresForAppt.FindAll(x => x.AptNum==appointment.AptNum && x.ProcStatus==ProcStat.C));
				ProcedureL.SetCompleteInAppt(appointment,Pd.ListInsPlans,Pd.ListPatPlans,Pd.Patient,Pd.ListInsSubs,removeCompletedProcs);//loops through each proc, also makes completed security logs
				SecurityLogs.MakeLogEntry(EnumPermType.AppointmentEdit, appointment.PatNum,
					appointment.ProcDescript+", "+appointment.AptDateTime.ToString()+", Set Complete",
					appointment.AptNum,datePrevious);
				//If there is an existing HL7 def enabled, send a SIU message if there is an outbound SIU message defined
				if(HL7Msgs.IsToBeSent(Pd.PatNum,appointment.AptNum)) {
					//S14 - Appt Modification event
					MessageHL7 messageHL7=MessageConstructor.GenerateSIU(GetPatientWhole(),GetFamilyWhole().GetPatient(Pd.Patient.Guarantor),EventTypeHL7.S14,appointment);
					//Will be null if there is no outbound SIU message defined, so do nothing
					if(messageHL7!=null) {
						HL7Msg hl7Msg=new HL7Msg();
						hl7Msg.AptNum=appointment.AptNum;
						hl7Msg.HL7Status=HL7MessageStatus.OutPending;//it will be marked outSent by the HL7 service.
						hl7Msg.MsgText=messageHL7.ToString();
						hl7Msg.PatNum=Pd.PatNum;
						HL7Msgs.Insert(hl7Msg);
						if(ODBuild.IsDebug()) { 
							MessageBox.Show(this,messageHL7.ToString());
						}
					}
				}
				if(HieClinics.IsEnabled()) {
					HieQueues.Insert(new HieQueue(Pd.PatNum));
				}
				Recalls.Synch(Pd.PatNum);//SP-RECALL: the OpenPMS API's synchRecalls also sets the scheduled dates
				ModuleSelected(Pd.PatNum);
				return;
			}
			#endregion One Appointment
			#region One task
			isSilent=!CanDisplayTask();
			if(CanCompleteTask(isCheckDb:true,isSilent: isSilent)) {
				if(!isSilent && !MsgBox.Show(this,MsgBoxButtons.OKCancel,"The selected task will be marked Done and will affect all users.")) {
					return;
				}
				long taskNum=PIn.Long(listDataRowsSelected[0]["TaskNum"].ToString());
				Task task=Tasks.GetOne(taskNum);
				if(task==null) {//deleted while the question was open
					MsgBox.Show(this,"The task has been deleted or moved.  Try again.");
					return;
				}
				List<long> listSignalNums;
				try {
					listSignalNums=Tasks.MarkDoneAndSignal(task);
				}
				catch(Exception ex) {
					MessageBox.Show(ex.Message);
					return;
				}
				UserControlTasks.RefillLocalTaskGrids(task,TaskNotes.GetForTask(task.TaskNum),listSignalNums);
				ModuleSelected(Pd.PatNum);
				return;
			}
			#endregion One task
			//Sometimes we get to this point with a single appointment, which will cause MenuItemSetSelectedProcsStatus() to give an incorrect MessageBox error.
			//Check to make sure the selected rows are one or more procedures before continuing.
			if(listDataRowsSelected.Count==1 && listDataRowsSelected[0]["ProcNum"].ToString()=="0") {
				return;
			}
			#region Multiple procedures
			MenuItemSetSelectedProcsStatus(ProcStat.C);
			#endregion
		}

		private void menuItemSetEC_Click(object sender,EventArgs e) {
			MenuItemSetSelectedProcsStatus(ProcStat.EC);
		}

		private void menuItemSetEO_Click(object sender,EventArgs e) {
			MenuItemSetSelectedProcsStatus(ProcStat.EO);
		}

		private void menuItemViewMultiVisitGroup_Click(object sender,EventArgs e) {
			List<DisplayField> listDisplayFields;
			//Get the display fields to pass to the form
			if(gridChartViews.ListGridRows.Count==0) {
				listDisplayFields=DisplayFields.GetDefaultList(DisplayFieldCategory.None);
			}
			else {
				listDisplayFields=DisplayFields.GetForChartView(_chartViewDisplay.ChartViewNum);
			}
			//Get the list of selected procedures' ProcNums (already verified to be part of multi-visit groups)
			List<long> listProcNumsSelected=gridProg.SelectedIndices.Select(x => PIn.Long(((DataRow)gridProg.ListGridRows[x].Tag)["ProcNum"].ToString())).ToList();
			//Get all PMVs from all selected procedures' MV groups
			Pd.FillIfNeeded(EnumPdTable.ProcMultiVisit);
			List<long> listGroupProcMultiVisitNumsDistinct=Pd.ListProcMultiVisits.FindAll(x => listProcNumsSelected.Contains(x.ProcNum))
				.Select(x=>x.GroupProcMultiVisitNum).Distinct().ToList();//usually just one GroupProcMultiVisitNum because there's usually just one row selected.
			//Store the location of each new FormMultiVisitGroup so the windows can all be cascaded
			int xPrevious=0;
			int yPrevious=0;
			const int cascadeWindowOffset=25;//The X and Y amount to offset each subsequent window by
			for(int i=0;i<listGroupProcMultiVisitNumsDistinct.Count();i++) {
				List<ProcMultiVisit> listProcMultiVisitsForGroup=Pd.ListProcMultiVisits.FindAll(x => x.GroupProcMultiVisitNum==listGroupProcMultiVisitNumsDistinct[i]);
				List<long> listProcNums=listProcMultiVisitsForGroup.Select(x=>x.ProcNum).ToList();
				FormMultiVisitGroup formMultiVisitGroup=new FormMultiVisitGroup();
				formMultiVisitGroup.ListGridColumns=gridProg.Columns.ToList();
				formMultiVisitGroup.GridTitle=gridProg.Title;
				formMultiVisitGroup.ListDisplayFieldsGrid=listDisplayFields;
				formMultiVisitGroup.FuncBuildGridRow=(t) => GridProgRowConstruction(t,listDisplayFields);
				formMultiVisitGroup.ListDataRows=new List<DataRow>();
				for(int j=0;j<listProcNums.Count();j++) {
					formMultiVisitGroup.ListDataRows.AddRange(Pd.TableProgNotes.Select().Where(x => listProcNums[j]==PIn.Long(x["ProcNum"].ToString())));
				}
				formMultiVisitGroup.FormClosing+=FormMultiVisitGroup_FormClosing;
				formMultiVisitGroup.Show();
				//Cascade the windows if there are multiple
				if(!(xPrevious==0&&yPrevious==0)) {
					formMultiVisitGroup.Location=new Point(xPrevious+cascadeWindowOffset,yPrevious+cascadeWindowOffset);
				}
				xPrevious=formMultiVisitGroup.Location.X;
				yPrevious=formMultiVisitGroup.Location.Y;
			}
		}

		private void FormMultiVisitGroup_FormClosing(object sender,FormClosingEventArgs e) {
			//Refresh if we've changed something
			FormMultiVisitGroup formMultiVisitGroup=(FormMultiVisitGroup)sender;
			if(formMultiVisitGroup.Changed && !IsHoldingCommands) {
				FillProgNotes(retainToothSelection:true,isRefreshData:true);
				if(!IsReadThroughApi) {
					Pd.ClearAndFill(EnumPdTable.ProcMultiVisit);
				}
			}
		}

		private void MenuItemUnmaskDOB_Click(object sender,EventArgs e) {
			//Preference and permissions check has already happened by this point.
			//Guaranteed to be clicking on a valid row & column.
			int rowClick = gridPtInfo.PointToRow(_pointLastClicked.Y);
			if(!SetupListsL.TrySave(() => Patients.LogBirthdateView(Pd.PatNum,OpenPmsDentalBusiness.Api.PatientsArea.PatientImports.FieldViewPlace.ChartModule))) {
				return;//its line in the Audit Trail was not written: it stays masked
			}
			gridPtInfo.BeginUpdate();
			GridRow row=gridPtInfo.ListGridRows[rowClick];
			row.Cells[row.Cells.Count-1].Text=Patients.DOBFormatHelper(GetPatientWhole().Birthdate,false);
			gridPtInfo.EndUpdate();
		}
		#endregion Methods - Event Handlers - Menu Items

		#region Methods - Event Handlers - Menu Other
		private void menuConsent_Click(object sender,EventArgs e) {
			SheetDef sheetDef=(SheetDef)(((ToolStripMenuItem)sender).Tag);
			SheetDefs.GetFieldsAndParameters(sheetDef);
			Sheet sheet=SheetUtil.CreateSheet(sheetDef,Pd.PatNum);
			SheetParameter.SetParameter(sheet,"PatNum",Pd.PatNum);
			if(SheetDefs.ContainsGrids(sheetDef,"ProcsWithFee","ProcsNoFee")) {
				using FormSheetProcSelect formSheetProcSelect=new FormSheetProcSelect();
				formSheetProcSelect.PatNum=Pd.PatNum;
				formSheetProcSelect.ShowDialog();
				if(formSheetProcSelect.DialogResult==DialogResult.OK) {
					SheetParameter.SetParameter(sheet,"ListProcNums",formSheetProcSelect.ListProcNumsSelected);
				}
			}
			//Displays FormApptsOther if the user needs to select an appointment or procedures to show on this sheet.
			if(!SheetUtilL.SetApptProcParamsForSheet(sheet,sheetDef,Pd.PatNum) || !FormOpenL.TryFill(sheet)) {
				return;
			}
			SheetUtil.CalculateHeights(sheet);
			FormSheetFillEdit.ShowForm(sheet,FormSheetFillEdit_FormClosing);
		}

		private void menuConsent_Popup(object sender,CancelEventArgs e) {
			menuConsent.Items.Clear();
			List<SheetDef> listSheetDefs=SheetDefs.GetCustomForType(SheetTypeEnum.Consent);
			ToolStripMenuItem menuItem;
			for(int i=0;i<listSheetDefs.Count;i++) {
				menuItem=new ToolStripMenuItem(listSheetDefs[i].Description);
				menuItem.Tag=listSheetDefs[i];
				menuItem.Click+=new EventHandler(menuConsent_Click);
				menuConsent.Items.Add(menuItem);
			}
			e.Cancel=menuConsent.Items.Count==0;//filled here: a ContextMenuStrip without items starts its Opening cancelled
		}

		private void menuOrthoChart_Click(object sender,EventArgs e) {
			int orthoChartTabIndex=(int)(((ToolStripMenuItem)sender).Tag);
			FormOrthoChart.ShowNonModal(FindForm(),GetPatientWhole(),orthoChartTabIndex,OrthoChartSaved);//25.3: no longer blocks the program.
		}

		private void menuOrthoChart_Popup(object sender,CancelEventArgs e) {
			menuOrthoChart.Items.Clear();
			List<OrthoChartTab> listOrthoChartTabs=OrthoChartTabs.GetDeepCopy(true);
			for(int i=1;i<listOrthoChartTabs.Count;i++) {//Start i at 1 so tha we do not duplicate the first ortho tab (the main button)
				ToolStripMenuItem menuItem=new ToolStripMenuItem(listOrthoChartTabs[i].TabName);
				menuItem.Tag=i;
				menuItem.Click+=new EventHandler(menuOrthoChart_Click);
				menuOrthoChart.Items.Add(menuItem);
			}
			e.Cancel=menuOrthoChart.Items.Count==0;//filled here: a ContextMenuStrip without items starts its Opening cancelled
		}

		///<summary>The menu will display all items that are relevant to at least one selected row. If there is at least one selected row that is not relevant, the menu item will be disabled but visible.</summary>
		private void menuProgRight_Popup(object sender,CancelEventArgs e) {
			//Permissions on some menu items will not get checked until clicking on the menu item which will then stop the user if not allowed.
			ShowMenuItemHelper(menuItemDelete,x => CanDeleteRow(x.DataRow,isCheckDb:false,isSilent:true)==EnumSkippedRow.None);
			ShowMenuItemHelper(menuItemSetEO,x => CanChangeProcsStatus(ProcStat.EO,x.DataRow,isCheckDb:false,isSilent:true));
			ShowMenuItemHelper(menuItemSetEC,x => CanChangeProcsStatus(ProcStat.EC,x.DataRow,isCheckDb:false,isSilent:true));
			ShowMenuItemHelper(menuItemSetComplete,x => CanChangeProcsStatus(ProcStat.C,x.DataRow,isCheckDb:false,isSilent:true));
			ShowMenuItemHelper(menuItemEditSelected,x => CanEditRow(x.DataRow,isCheckDb:false,isSilent:true,new List<Procedure> { }));
			if(gridProg.SelectedIndices.Length==0) {
				//25.1: with nothing selected, Group Note makes an empty group note.
				menuItemGroupSelected.Visible=!IsPatientNull();
			}
			else {
				ShowMenuItemHelper(menuItemGroupSelected,x => CanGroupRow(x.DataRow,isSilent:true,new List<Procedure> { },isCheckDb:false));
			}
			ShowMenuItemHelper(menuItemPrintDay,x => CanPrintDay(x.DataRow,x.Index));
			ShowMenuItemHelper(menuItemLabFeeDetach,x => CanDetachLabFee(x.DataRow,isSilent:true));
			ShowMenuItemHelper(menuItemLabFee,x => CanAttachLabFee(isSilent:true,new List<long> { },new List<long> { }));
			if(CanDisplayRoutingSlip()) {
				menuItemPrintRouteSlip.Visible=true;
				menuItemPrintRouteSlip.Enabled=CanPrintRoutingSlip(isSilent:true);
			}
			else {
				menuItemPrintRouteSlip.Visible=false;
			}
			menuItemGroupSelected.Enabled=CanAddGroupNote(doGetProcNote:false,isSilent:true,new List<Procedure>(),isCheckDb:false);
			if(CanDisplayAppointment() || CanDisplayTask()) {
				menuItemSetComplete.Visible=true;
				menuItemSetComplete.Enabled=(CanCompleteAppointment(isCheckDb:false,isSilent:true) || CanCompleteTask(isCheckDb:false,isSilent:true));
			}
			ShowMenuItemHelper(menuItemGroupMultiVisit,x => CanGroupMultiVisit(x.DataRow,isCheckDb:false,isSilent:true));
			ShowMenuItemHelper(menuItemViewMultiVisitGroup,x => CanUngroupMultiVisit(x.DataRow,isCheckDb:false,isSilent:true));
			ChartLetters_MenuPopup();
			NoteRow_MenuPopup();//FB-2a
			BeforeAfter_MenuPopup();
		}

		private void menuToothChart_Popup(object sender,CancelEventArgs e) {
			//ComputerPref computerPref=ComputerPrefs.GetForLocalComputer();
			//only enable the big button if 3D graphics
			/*if(computerPref.GraphicsSimple) {
				menuItemChartBig.Enabled=false;
			}
			else {
				menuItemChartBig.Enabled=true;
			}*/
		}
		#endregion Methods - Event Handlers - Menu Other

		#region Methods - Event Handlers - Panels
		private void panelImages_MouseDown(object sender,MouseEventArgs e) {
			if(e.Y>3) {
				return;
			}
			_isMouseDownOnImageSplitter=true;
			_yValImageSplitterOriginal=panelImages.Top;
			_originalImageMousePos=panelImages.Top+e.Y;
		}

		private void panelImages_MouseLeave(object sender,EventArgs e) {
			panelImages.Cursor=Cursors.Default;
		}

		private void panelImages_MouseMove(object sender,MouseEventArgs e) {
			if(!_isMouseDownOnImageSplitter) {
				if(e.Y<=3) {
					panelImages.Cursor=Cursors.HSplit;
					return;
				}
				panelImages.Cursor=Cursors.Default;
				return;
			}
			//panelNewTop
			int panelOldH=panelImages.Height;//Keep track of panelImages old height
			int panelNewH=panelImages.Bottom-(_yValImageSplitterOriginal+(panelImages.Top+e.Y)-_originalImageMousePos);//-top
			if(panelNewH<10){//cTeeth.Bottom)
				panelNewH=10;//cTeeth.Bottom;//keeps it from going too low
			}
			if(panelNewH>panelImages.Bottom-_toothChartRelay.Bottom){
				panelNewH=panelImages.Bottom-_toothChartRelay.Bottom;//keeps it from going too high
			}
			//The top of the panel needs to adjust based on its current value minus the difference of its new height and hold height
			panelImages.Top=panelImages.Top-(panelNewH-panelOldH);
			LayoutManager.MoveHeight(panelImages,panelNewH);
			if(!UsingEcwTightOrFull()) {
				return;
			}
			if(panelImages.Visible) {
				LayoutManager.MoveHeight(panelEcw,tabControlImages.Top-panelEcw.Top+1-(panelImages.Height+2));
				return;
			}
			LayoutManager.MoveHeight(panelEcw,tabControlImages.Top-panelEcw.Top+1);
		}

		private void panelImages_MouseUp(object sender,MouseEventArgs e) {
			if(!_isMouseDownOnImageSplitter) {
				return;
			}
			_isMouseDownOnImageSplitter=false;
			LayoutControls();//Re-Layout the controls after we have adjusted the image panel
		}

		///<summary>Handles single clicks that occur on button items. Not double clicks, not labels, and not empty space.</summary>
		private void panelQuickButtons_ItemClickBut(object sender,ODButtonPanelEventArgs e) {
			ProcButtonQuick procButtonQuick=null;
			for(int i=0;i<e.Item.Tags.Count;i++) {
				if(e.Item.Tags[i].GetType()!=typeof(ProcButtonQuick)) {
					continue;
				}
				procButtonQuick=(ProcButtonQuick)e.Item.Tags[i];//should always happen
			}
			if(procButtonQuick==null) {
				return;//should never happen.
			}
			ProcButtonClicked(null,procButtonQuick);
		}
		#endregion Methods - Event Handlers - Panels

		#region Methods - Event Handlers - Printing
		private void pd2_PrintPage(object sender,PrintPageEventArgs e) {
			Rectangle rectangleBounds=new Rectangle(25,40,800,1000);//1035);//Some printers can handle up to 1042
			Graphics g=e.Graphics;
			string text;
			using Font fontHeading=new Font("Arial",13,FontStyle.Bold);
			using Font fontSubHeading=new Font("Arial",10,FontStyle.Bold);
			int yPos=rectangleBounds.Top;
			int center=rectangleBounds.X+rectangleBounds.Width/2;
			#region printHeading
			text="Chart Progress Notes";//heading
			g.DrawString(text,fontHeading,Brushes.Black,center-g.MeasureString(text,fontHeading).Width/2,yPos);
			text=DateTime.Today.ToShortDateString();//date
			g.DrawString(text,fontSubHeading,Brushes.Black,rectangleBounds.Right-g.MeasureString(text,fontSubHeading).Width,yPos);
			yPos+=(int)g.MeasureString(text,fontHeading).Height;
			text=Pd.Patient.GetNameFL()+" - "+Pd.Patient.PatNum.ToString();//name; CHART-PATNUM: the patient number, never the chart number
			if(g.MeasureString(text,fontSubHeading).Width>700) {
				//extremely long name
				text=Pd.Patient.GetNameFirst()[0]+". "+Pd.Patient.LName;//example: J. Sparks
			}
			string[] stringArrayHeaderText={ text };
			Plugins.HookAddCode(this,"ContrChart.pd2_PrintPage_middle",Pd.Patient,e,g,stringArrayHeaderText);
			text=stringArrayHeaderText[0];
			g.DrawString(text,fontSubHeading,Brushes.Black,center-g.MeasureString(text,fontSubHeading).Width/2,yPos);
			text="Page "+(_countPagesPrinted+1)+" / "+_countPages;
			g.DrawString(text,fontSubHeading,Brushes.Black,rectangleBounds.Right-g.MeasureString(text,fontSubHeading).Width,yPos);
			yPos+=30;
			_isHeadingPrinted=true;
			_heightHeadingPrint=yPos;
			#endregion
			//If using zoom, we need to adjust the gridProg's size back to it's non-zoomed state before printing.
			//This is only because we are using GridOld, which is only used in this one place.
			//Once we refactor to move this over to GridOD, then this is not needed.
			Size sizeGridProg=gridProg.Size;
			float scaleMS=LayoutManager.GetScaleMS();
			float zoomLocal=LayoutManager.GetZoomLocal();
			if(LayoutManager.ScaleMy()!=1) {				
				LayoutManager.MoveSize(gridProg,new Size((int)(gridProg.Size.Width/LayoutManager.ScaleMy()),(int)(gridProg.Size.Height/LayoutManager.ScaleMy())));
				gridProg.SetScaleAndFont(1,1);
			}
			yPos=gridProg.PrintPage(g,_countPagesPrinted,rectangleBounds,_heightHeadingPrint,true);
			//Restore the grid's size back to it's original state.
			if(LayoutManager.ScaleMy()!=1) {
				LayoutManager.MoveSize(gridProg,sizeGridProg);
				gridProg.SetScaleAndFont(scaleMS,zoomLocal);
			}
			_countPagesPrinted++;
			if(yPos==-1) {
				e.HasMorePages=true;
				return;
			}
			if(!PrefC.GetBool(PrefName.EasyHideHospitals)) {
				g.DrawString("Signature_________________________________________________________    Date_________________________",
					fontSubHeading,Brushes.Black,40,yPos+20);
			}
			e.HasMorePages=false;
			_countPagesPrinted=0;
			_isHeadingPrinted=false;
			_heightHeadingPrint=0;
		}

		private void pd2_PrintPageDay(object sender,PrintPageEventArgs e) {
			if(Plugins.HookMethod(this,"ControlChart.PrintPageDay_begin",Pd,e,gridProg)) {
				return;
			}
			Rectangle rectangleBounds=new Rectangle(25,40,800,1000);//Some printers can handle up to 1042
			Graphics g=e.Graphics;
			string text;
			Font fontHeading=new Font("Arial",13,FontStyle.Bold);
			Font fontSubHeading=new Font("Arial",10,FontStyle.Bold);
			int yPos=rectangleBounds.Top;
			int center=rectangleBounds.X+rectangleBounds.Width/2;
			#region printHeading
			if(!_isHeadingPrinted) {
				if(Plugins.HookMethod(this,"ControlChart.pd2_PrintPageDay_heading")) {
					goto HookSkipHeadingText;
				}
				text="Chart Progress Notes";
				g.DrawString(text,fontHeading,Brushes.Black,center-g.MeasureString(text,fontHeading).Width/2,yPos);
				yPos+=(int)g.MeasureString(text,fontHeading).Height;
				//practice
				text=PrefC.GetString(PrefName.PracticeTitle);
				if(PrefC.HasClinicsEnabled) {
					DataRow dataRow;
					long procNum;
					long clinicNum;
					for(int i=0;i<gridProg.ListGridRows.Count;i++) {
						dataRow=(DataRow)gridProg.ListGridRows[i].Tag;
						procNum=PIn.Long(dataRow["ProcNum"].ToString());
						if(procNum==0) {
							continue;
						}
						clinicNum=GetClinicNumOfRow(procNum);
						if(clinicNum!=0) {//The first clinicNum that's encountered
							//Description is used here because it can be printed and shown to the patient.
							text=Clinics.GetDesc(clinicNum);
							break;
						}
					}
				}
				g.DrawString(text,fontSubHeading,Brushes.Black,center-g.MeasureString(text,fontSubHeading).Width/2,yPos);
				yPos+=(int)g.MeasureString(text,fontSubHeading).Height;
				//name
				text=Pd.Patient.GetNameFL();
				g.DrawString(text,fontSubHeading,Brushes.Black,center-g.MeasureString(text,fontSubHeading).Width/2,yPos);
				yPos+=(int)g.MeasureString(text,fontSubHeading).Height;
				text="Birthdate: "+Patients.GetBirthdateForPrint(GetPatientWhole());
				g.DrawString(text,fontSubHeading,Brushes.Black,center-g.MeasureString(text,fontSubHeading).Width/2,yPos);
				yPos+=(int)g.MeasureString(text,fontSubHeading).Height;
				text="Printed: "+DateTime.Today.ToShortDateString();
				g.DrawString(text,fontSubHeading,Brushes.Black,center-g.MeasureString(text,fontSubHeading).Width/2,yPos);
				yPos+=(int)g.MeasureString(text,fontSubHeading).Height;
				text="Ward: "+Pd.Patient.Ward;
				g.DrawString(text,fontSubHeading,Brushes.Black,center-g.MeasureString(text,fontSubHeading).Width/2,yPos);
				yPos+=20;
				HookSkipHeadingText:
				//Patient images are not shown when the A to Z folders are disabled.
				if(PrefC.AtoZfolderUsed==DataStorageType.LocalAtoZ || CloudStorage.IsCloudStorage) {
					if(Plugins.HookMethod(this,"ControlChart.pd2_PrintPageDay_patImages")) {
						goto HookSkipHeadingImage;
					}
					Bitmap bitmapPatPic=Documents.GetPatPict(Pd.PatNum,ImageStore.GetPatientFolder(Pd.Patient,ImageStore.GetPreferredAtoZpath()));
					if(bitmapPatPic!=null) {
						Bitmap bitmap80=ImageHelper.GetBitmapSquare(bitmapPatPic,80);
						g.DrawImage(bitmap80,center-40,yPos,80,80);
						bitmap80.Dispose();
						bitmapPatPic.Dispose();
						yPos+=80;
					}
					HookSkipHeadingImage:
					yPos+=30;
					object[] objectArray={ Pd,e,gridProg,yPos };
					Plugins.HookAddCode(null,"ControlChart.pd2_PrintPageDay_afterSkipImage",objectArray);
					yPos=(int)objectArray[3];
					_isHeadingPrinted=true;
					_heightHeadingPrint=yPos;
				}
			}
			#endregion
			yPos=gridProg.PrintPage(g,_countPagesPrinted,rectangleBounds,_heightHeadingPrint);
			_countPagesPrinted++;
			if(yPos==-1) {
				e.HasMorePages=true;
				return;
			}
			if(Plugins.HookMethod(this,"ControlChart.pd2_PrintPageDay_signature")) {
				goto HookSkipSignature;
			}
			g.DrawString("Signature_________________________________________________________",
				fontSubHeading,Brushes.Black,160,yPos+20);
			HookSkipSignature: 
			Plugins.HookAddCode(null,"ControlChart.pd2_PrintPageDay_afterSkipSignature",g,yPos);
			e.HasMorePages=false;
		}
		#endregion Methods - Event Handlers - Printing

		#region Methods - Event Handlers - Resizing
		private void tabControlProc_Resize(object sender,EventArgs e) {
			//Couldn't get this to work if used listViewButtons_Resize.
			//Hscroll was visible until clicked.
			//FB-3b: the buttons list takes treatment entry's added width (LayoutTreatmentEntryWidth)
			columnHeader1.Width=Math.Max(LayoutManager.Scale(_columnHeaderDefaultSize),listViewButtons.Width-LayoutManager.Scale(10));
		}
		#endregion

		#region Methods - Event Handlers - Tabs General
		private void tabControlImages_Selecting(object sender,int e) {
			if(tabControlImages.SelectedIndex==e){//clicked on a tab that was already selected
				if(panelImages.Visible) {
					panelImages.Visible=false;
				}
				else {
					panelImages.Visible=true;
				}
			}
			else {//clicked on a new tab
				if(!panelImages.Visible) {
					panelImages.Visible=true;
				}
			}
			tabControlImages.SelectedIndex=e;
			FillImages();//it will not actually fill the images unless panelImages is visible.
			if(UsingEcwTightOrFull()) {
				if(panelImages.Visible) {
					LayoutManager.MoveHeight(panelEcw,tabControlImages.Top-panelEcw.Top+1-(panelImages.Height+2));
				}
				else {
					LayoutManager.MoveHeight(panelEcw,tabControlImages.Top-panelEcw.Top+1);
				}
			}
			RefreshModuleScreen(false);//Update UI to reflect any changed dynamic SheetDefs.
			LayoutControls();
		}

		private void tabControlProc_Selecting(object sender,int e) {
			//The behavior is tolerable, but I would prefer the old behavior where tabs didn't expand when refreshing module.
			//That would probably involve adding a Collapsed status to tabControl and fiddling with the complex LayoutControls().
			ToggleCheckTreatPlans();
			if(_heightTabProcOrig96==0) {
				//Save original height. It will get reset to 0 every time it is expanded.
				//We reset it in case user changes layouts with differenct tabProc heights.
				_heightTabProcOrig96=LayoutManager.UnscaleF(tabControlProc.Height);
			}
			//Since AutoCheck is set to false, we handle all clicks here.
			if(e==tabControlProc.SelectedIndex){//clicked on the tab that was already selected
				if(tabControlProc.Height>tabEnterTx.Top){//tab was already expanded
					LayoutManager.MoveHeight(tabControlProc,tabEnterTx.Top);//collapse it
					tabControlProc.Invalidate();
				}
				else{//was collapsed
					LayoutManager.MoveHeight(tabControlProc,LayoutManager.Scale(_heightTabProcOrig96));//expand it
					_heightTabProcOrig96=0;//Set 0 so that we save height again next time. Height could change with different layout.
					tabControlProc.Invalidate();
				}
			}
			else{//clicked on a new tab
				tabControlProc.SelectedIndex=e;//don't expand or collapse.
			}
			if(PrefC.GetBool(PrefName.ChartOrthoTabAutomaticCheckboxes)){
				if(tabControlProc.SelectedTab==tabOrtho){
					//see the click events for these two checkboxes
					if(!checkOrthoMode.Checked){
						checkOrthoMode.Checked=true;
						FillToothChart(false);
					}
					if(!checkShowOrtho.Checked){
						checkShowOrtho.Checked=true;
						LayoutControls();
						FillOrthoTabs();
						FillOrthoChartRows();
						FillGridOrtho();
					}
				}
				else{//any other tab
					if(checkOrthoMode.Checked){
						checkOrthoMode.Checked=false;
						FillToothChart(false);
					}
					if(checkShowOrtho.Checked){
						checkShowOrtho.Checked=false;
						LayoutControls();//this hides the ortho grids and instead shows the progress notes
					}
				}
			}
			//Now that tabProc has collapsed or expanded, we need to refresh the layout to account for Chart Module sheet growth behavior of other controls.
			//FB-4i (staff report, 2026-12-20: after a tab, the Chart's parts are out of place): the grids' refresh alone put Patient Info and Progress
			//Notes back at their places for the tooth chart's usual size, under the chart at the user's size. The whole layout now, treatment entry
			//kept collapsed when it is (expanded, it has the sheet's height); the user's tooth chart size is applied after it, as on every layout.
			LayoutControls(tabControlProc.Height<=tabEnterTx.Top ? tabControlProc.Height : 0);
			//If enabled, the Ortho tab may also need to be adjusted, this will follow the space used by panelGrid to grow and shrink if necessary.
			if(!checkShowOrtho.Checked || tabControlProc.SelectedTab!=tabOrtho){
				return;
			}
			LayoutManager.MoveLocation(tabControlOrthoCategories,new Point(panelGridProg.Left,panelGridProg.Top));
			LayoutManager.MoveSize(tabControlOrthoCategories,new Size(panelGridProg.Width,LayoutManager.Scale(23)));
			LayoutManager.MoveLocation(gridOrtho,new Point(panelGridProg.Left,tabControlOrthoCategories.Bottom));
			LayoutManager.MoveSize(gridOrtho,new Size(panelGridProg.Width,panelGridProg.Bottom-gridOrtho.Top));
		}
		#endregion Methods - Event Handlers - Tabs General

		#region Methods - Event Handlers - Tab EnterTx
		private void butAddProc_Click(object sender,EventArgs e) {
			if(!IsEntryDateValid()) {
				return;
			}
			using ApiSaveScope apiSaveScope=SavesOfChart();//READS-CHART
			if(_procStatNew==ProcStat.C) {
				if(!PrefC.GetBool(PrefName.AllowSettingProcsComplete)) {
					MsgBox.Show("Set the procedure complete by setting the appointment complete. "
						+"If you want to be able to set procedures complete, you must turn on that option in Setup | Preferences | Chart - General | Procedures.");
					return;
				}
				//We will call Security.IsAuthorized again once we know the ProcCode and the ProcFee.
				if(!ProcedureCodes.DoAnyBypassLockDate() && !Security.IsAuthorized(EnumPermType.ProcComplCreate,PIn.Date(textDate.Text))) {
					return;
				}
			}
			bool isValid;
			TreatmentArea treatmentArea;
			using FormProcCodes formProcCodes=new FormProcCodes();
			formProcCodes.IsSelectionMode=true;
			formProcCodes.CanAllowMultipleSelections=true;
			formProcCodes.ShowDialog();
			if(formProcCodes.DialogResult!=DialogResult.OK) {
				return;
			}
			if(formProcCodes.ListProcedureCodesSelected.Count>1) {//CODES-SEVERAL (docs/specs/choose-several-codes.md): in one click, as a procedure button with these codes
				EnterCodes(null,null,formProcCodes.ListProcedureCodesSelected.ConvertAll(x => x.CodeNum));
				return;
			}
			ProcedureCode procedureCode=ProcedureCodes.GetProcCode(formProcCodes.CodeNumSelected);
			List<Fee> listFees=GetFeesForEntry(new List<ProcedureCode>(){procedureCode });
			List<string> listProcCodes=new List<string>();
			//broken appointment procedure codes shouldn't trigger DateFirstVisit update.
			if(!ProceduresArea.IsOn()
				&& ProcedureCodes.GetStringProcCode(formProcCodes.CodeNumSelected)!="D9986" && ProcedureCodes.GetStringProcCode(formProcCodes.CodeNumSelected)!="D9987") {
				Procedures.SetDateFirstVisit(DateTime.Today,1,Pd.Patient);
			}
			Procedure procedure;
			for(int n=0;n==0 || n<_toothChartRelay.SelectedTeeth.Count;n++) {
				isValid=true;
				procedure=new Procedure();//going to be an insert, so no need to set Procedures.CurOld
				//Procedure
				procedure.CodeNum = formProcCodes.CodeNumSelected;
				//Procedures.Cur.ProcCode=ProcButtonItems.CodeList[i];
				treatmentArea=procedureCode.TreatArea;
				if((treatmentArea==TreatmentArea.None
					|| treatmentArea==TreatmentArea.Arch
					|| treatmentArea==TreatmentArea.Mouth
					|| treatmentArea==TreatmentArea.Quad
					|| treatmentArea==TreatmentArea.Sextant
					|| treatmentArea==TreatmentArea.ToothRange)//the only two left are tooth and surf
					&& n>0) 
				{
					continue;//only entered if n=0, so they don't get entered more than once.
				}
				if(procedureCode.AreaAlsoToothRange) { // if AreaAlsoToothRange==true and procedureCode set for Quad or Arch
					if(_toothChartRelay.SelectedTeeth.Count==0) {
						AddProcedure(procedure,listFees);
					}
					else { 
						if(treatmentArea==TreatmentArea.Arch) { 
							AddArchProcsWithToothRange(procedure,listFees);
						}
						else if(treatmentArea==TreatmentArea.Quad) {
							AddQuadProcsWithToothRange(procedure,listFees);
						}
					}
				}
				else if(treatmentArea==TreatmentArea.Quad) {
					AddQuadProcs(procedure,listFees);
				}
				else if(treatmentArea==TreatmentArea.Surf) {
					if(_toothChartRelay.SelectedTeeth.Count==0) {
						isValid=false;
					}
					else {
						procedure.ToothNum=_toothChartRelay.SelectedTeeth[n];
						//Procedures.Cur=ProcCur;
					}
					if(textSurf.Text=="") {
						isValid=false;
					}
					else {
						procedure.Surf=SurfFromDisplayCharting(procedure,textSurf.Text);
					}
					if(isValid) {
						AddQuick(procedure,listFees);
					}
					else {
						AddProcedure(procedure,listFees);
					}
				}
				else if(treatmentArea==TreatmentArea.Tooth) {
					if(_toothChartRelay.SelectedTeeth.Count==0) {
						//Procedures.Cur=ProcCur;
						AddProcedure(procedure,listFees);
					}
					else {
						procedure.ToothNum=_toothChartRelay.SelectedTeeth[n];
						//Procedures.Cur=ProcCur;
						AddQuick(procedure,listFees);
					}
				}
				else if(treatmentArea==TreatmentArea.ToothRange) {
					if(_toothChartRelay.SelectedTeeth.Count==0) {
						//Procedures.Cur=ProcCur;
						AddProcedure(procedure,listFees);
					}
					else {
						procedure.ToothRange="";
						for(int b=0;b<_toothChartRelay.SelectedTeeth.Count;b++) {
							if(b!=0) procedure.ToothRange+=",";
							procedure.ToothRange+=_toothChartRelay.SelectedTeeth[b];
						}
						//Procedures.Cur=ProcCur;
						AddProcedure(procedure,listFees);//it's nice to see the procedure to verify the range
					}
				}
				else if(treatmentArea==TreatmentArea.Arch) {
					if(_toothChartRelay.SelectedTeeth.Count==0) {
						procedure.Surf=CodeMapping.GetArchSurfaceFromProcCode(ProcedureCodes.GetProcCode(procedure.CodeNum));
						//Procedures.Cur=ProcCur;
						AddProcedure(procedure,listFees);
						continue;
					}
					List<string> listArches=Tooth.GetArchesForTeeth(_toothChartRelay.SelectedTeeth);// U or L or U,L
					for(int i=0;i<listArches.Count;i++) {
						Procedure proc=procedure.Copy();
						proc.Surf=listArches[i];
						AddQuick(proc,listFees);
					}
				}
				else if(treatmentArea==TreatmentArea.Sextant) {
					//Procedures.Cur=ProcCur;
					AddProcedure(procedure,listFees);
				}
				else {//mouth
					//Procedures.Cur=ProcCur;
					AddQuick(procedure,listFees);
				}
				listProcCodes.Add(ProcedureCodes.GetProcCode(procedure.CodeNum).ProcCode);
			}//for n
			if(!ChartEntry_Send()) {//MA-ROUTE-PROC: nothing to send unless the area is routed
				listProcCodes.Clear();//nothing was completed
			}
			//this was requiring too many irrelevant queries and going too slowly   //ModuleSelected(PatCur.PatNum);
			RefreshMarks(EnumPdTable.ToothInitial);
			FillToothChart(false);
			ClearButtons();
			FillProgNotes();
			if(_procStatNew==ProcStat.C) {
				AutomationL.Trigger(EnumAutomationTrigger.ProcedureComplete,listProcCodes,Pd.PatNum);
			}
		}

		private void butBF_Click(object sender,EventArgs e) {
			if(_toothChartRelay.SelectedTeeth.Count==0) {
				return;
			}
			if(butBF.IsChosen) {
				butBF.IsChosen=false;
			}
			else {
				butBF.IsChosen=true;
			}
			UpdateSurf();
		}

		private void butD_Click(object sender,EventArgs e) {
			if(_toothChartRelay.SelectedTeeth.Count==0) {
				return;
			}
			if(butD.IsChosen) {
				butD.IsChosen=false;
			}
			else {
				butD.IsChosen=true;
			}
			UpdateSurf();
		}

		private void butL_Click(object sender,EventArgs e) {
			if(_toothChartRelay.SelectedTeeth.Count==0) {
				return;
			}
			if(butL.IsChosen) {
				butL.IsChosen=false;
			}
			else {
				butL.IsChosen=true;
				butL5.IsChosen=false;//L and L5 exclude each other (LINGUAL-V)
			}
			UpdateSurf();
		}

		///<summary>The lingual Class V (LINGUAL-V): L5, saved as L with the procedure's mark. L and L5 exclude each other.</summary>
		private void butL5_Click(object sender,EventArgs e) {
			if(_toothChartRelay.SelectedTeeth.Count==0) {
				return;
			}
			if(butL5.IsChosen) {
				butL5.IsChosen=false;
			}
			else {
				butL5.IsChosen=true;
				butL.IsChosen=false;
			}
			UpdateSurf();
		}

		private void butM_Click(object sender,EventArgs e) {
			if(_toothChartRelay.SelectedTeeth.Count==0) {
				return;
			}
			if(butM.IsChosen) {
				butM.IsChosen=false;
			}
			else {
				butM.IsChosen=true;
			}
			UpdateSurf();
		}

		private void butOI_Click(object sender,EventArgs e) {
			if(_toothChartRelay.SelectedTeeth.Count==0) {
				return;
			}
			if(butOI.IsChosen) {
				butOI.IsChosen=false;
			}
			else {
				butOI.IsChosen=true;
			}
			UpdateSurf();
		}

		private void butOK_Click(object sender,EventArgs e) {
			EnterTypedCode();
		}

		private void butV_Click(object sender,EventArgs e) {
			if(_toothChartRelay.SelectedTeeth.Count==0) {
				return;
			}
			if(butV.IsChosen) {
				butV.IsChosen=false;
			}
			else {
				butV.IsChosen=true;
			}
			UpdateSurf();
		}

		private void checkTreatPlans_Click(object sender,EventArgs e) {
			if(IsReadThroughApi && checkTreatPlans.Checked) {//READS-CHART: the plans are asked for, brought in step and drawn
				ModuleSelected(Pd.PatNum);
				return;
			}
			if(checkTreatPlans.Checked) {
				TreatPlanType treatPlanType=GetTreatPlanType(Pd.PatNum);
				AuditTreatPlans(Pd.PatNum,treatPlanType);
			}
			gridTreatPlans.SetAll(false);
			if(_listTreatPlans!=null && _listTreatPlans.Count>0) {
				gridTreatPlans.SetSelected(0,true);
			}
			FillProgNotes();
			RefreshModuleScreen(isClinicRefresh:false);//Update UI to reflect any changed dynamic SheetDefs.
			LayoutControls();
		}

		private void ComboPrognosis_SelectionChangeCommitted(object sender,EventArgs e) {
			if(comboPrognosis.SelectedIndex<1//0 index is 'no prognosis' and does not need to be verified.yy
				|| Defs.GetDefsForCategory(DefCat.Prognosis,true).Any(x => x.DefNum==comboPrognosis.GetSelectedDefNum()))
			{
				return;
			}
			MsgBox.Show(this,"The selected Prognosis has been hidden.");
			ModuleSelected(Pd.PatNum);
		}

		private void comboPriority_SelectionChangeCommitted(object sender,EventArgs e) {
			if(comboPriority.SelectedIndex<1//0 is 'no priority'
				|| Defs.GetDefsForCategory(DefCat.TxPriorities,true).Any(x => x.DefNum==comboPriority.GetSelectedDefNum())) {
				return;
			}
			//this only happens if the user selects a priority that was just hidden by someone else
			MsgBox.Show(this,"The selected Priority has been hidden.");
			ModuleSelected(Pd.PatNum);
		}

		private void gridProg_CellDoubleClick(object sender,ODGridClickEventArgs e) {
			if(NoteRow_DoubleClick(e.Row)) {//FB-3a: a group note opens in its row at the click; a procedure opens Procedure Info below
				return;
			}
			OpenProgNotesRow(e.Row);
		}

		///<summary>Opens the row's window: what the double-click did before FB-2a, and Edit Procedure... or Open... on the right-click menu.</summary>
		private void OpenProgNotesRow(int rowIndex) {
			using ApiSaveScope apiSaveScope=SavesOfChart();//READS-CHART
			_chartScrollValue=gridProg.ScrollValue;
			DataRow row=(DataRow)gridProg.ListGridRows[rowIndex].Tag;
			switch(ChartModules.GetRowType(row,out long rowPk)){
				case ProgNotesRowType.Proc:
					if(checkAudit.Checked){
						MsgBox.Show(this,"Not allowed to edit procedures when in audit mode.");
						return;
					}
					//READS-CHART: the row says what it is, and the window reads the rest.
					Procedure procedure=FormProcEdit.GetToOpen(rowPk,Pd.PatNum);
					string procCode=IsProcEditRead ? row["ProcCode"].ToString() : ProcedureCodes.GetStringProcCode(procedure.CodeNum,doThrowIfMissing:false);
					if(procCode==ProcedureCodes.GroupProcCode) {
						using FormProcGroup formProcGroup=new FormProcGroup();
						formProcGroup.SetStored(procedure.ProcNum,procedure.PatNum);
						formProcGroup.ShowDialog();
						if(formProcGroup.DialogResult==DialogResult.OK) {
							ModuleSelected(Pd.PatNum);
						}
						return;
					}
					else if(IsProcEditRead) {
						if(!OpenProcEditRead(procedure)) {
							return;
						}
					}
					else {
						List<ClaimProcHist> listClaimProcHistsLoop=new List<ClaimProcHist>();
						List<ClaimProc> listClaimProc=ClaimProcs.RefreshForTP(Pd.PatNum);
						List<Procedure> listProcedures=Procedures.GetTpForPats(new List<long>(){Pd.PatNum});
						for(int i=0;i<listProcedures.Count;i++) {
							if(listProcedures[i].ProcNum==procedure.ProcNum) {
								break;
							}
							listClaimProcHistsLoop.AddRange(ClaimProcs.GetHistForProc(listClaimProc,listProcedures[i],listProcedures[i].CodeNum));
						}
						if(PatientWindowsOpen!=null) {//FB-2d-3: beside the program; the plug-in hooks run before it opens and after it closes
							long patNumShown=Pd.PatNum;
							Pd.FillIfNeeded(EnumPdTable.ClaimProcHist);
							List<ClaimProcHist> listClaimProcHists=Pd.ListClaimProcHists;
							FormProcEdit formProcEditBeside=null;
							BesideProgramWindows.ShowProcEdit(PatientWindowsOpen,FindForm(),procedure,GetPatientWhole(),GetFamilyWhole(),formProcEditPrepare => {
								formProcEditBeside=formProcEditPrepare;
								formProcEditPrepare.ListClaimProcHistsLoop=listClaimProcHistsLoop;
								formProcEditPrepare.ListClaimProcHists=listClaimProcHists;
								Plugins.HookAddCode(this, "ContrChart.gridProg_CellDoubleClick_proc", procedure, formProcEditPrepare);
							},isSaved => {
								Plugins.HookAddCode(this, "ContrChart.gridProg_CellDoubleClick_proc2", procedure, formProcEditBeside);
								RefreshIfShowing(patNumShown,isSaved);
							},listToothInitials:Pd.ListToothInitials);
							return;
						}
						using FormProcEdit formProcEdit=new FormProcEdit(procedure,GetPatientWhole(),GetFamilyWhole(),listToothInitials:Pd.ListToothInitials);
						formProcEdit.ListClaimProcHistsLoop=listClaimProcHistsLoop;
						Pd.FillIfNeeded(EnumPdTable.ClaimProcHist);
						formProcEdit.ListClaimProcHists=Pd.ListClaimProcHists;
						Plugins.HookAddCode(this, "ContrChart.gridProg_CellDoubleClick_proc", procedure, formProcEdit);
						if(!formProcEdit.IsDisposed) { //Form might be disposed by the above hook.
							formProcEdit.ShowDialog();
						} 
						Plugins.HookAddCode(this, "ContrChart.gridProg_CellDoubleClick_proc2", procedure, formProcEdit);
						if(formProcEdit.DialogResult!=DialogResult.OK) {
							return;
						}
					}
					break;
				case ProgNotesRowType.CommLog:
					Commlog commlog=Commlogs.GetOne(rowPk);
					if(commlog==null) {
						MsgBox.Show(this,"This commlog has been deleted by another user.");
					}
					else if(PatientWindowsOpen!=null) {//FB-2d-2: beside the program; the module refreshes when it closes
						long patNumShown=commlog.PatNum;
						BesideProgramWindows.ShowCommlog(PatientWindowsOpen,commlog,isSaved => RefreshIfShowing(patNumShown,isSaved));
						return;
					}
					else {
						FrmCommItem frmCommItem=new FrmCommItem(commlog);
						frmCommItem.ShowDialog();
						if(!frmCommItem.IsDialogOK) {
							return;
						}
					}
					break;
				case ProgNotesRowType.Rx:
					if(PIn.Enum<RxTypes>(row["RxType"].ToString(),isEnumAsString:true)!=RxTypes.Rx) {
						MsgBox.Show(this,"This is an access log for a prescription drug management program and cannot be edited or deleted.");
						return;
					}
					RxPat rxPat=FormRxEdit.GetToOpen(rowPk,Pd.PatNum);
					if(rxPat==null) {
						MsgBox.Show(this,"This prescription has been deleted by another user.");
					}
					else {
						using FormRxEdit formRxEdit=new FormRxEdit(Pd.Patient,rxPat);
						formRxEdit.ShowDialog();
						if(formRxEdit.DialogResult!=DialogResult.OK) {
							return;
						}
					}
					break;
				case ProgNotesRowType.LabCase:
					//READS-APPT: through the API the window reads it by its number, in one question with all else, and says when it is gone
					LabCase labCase=ApiListWindow.IsReadThroughApi ? new LabCase { LabCaseNum=rowPk,PatNum=Pd.PatNum } : LabCases.GetOne(rowPk);
					if(labCase==null) {
						MsgBox.Show(this,"This LabCase has been deleted by another user.");
					}
					else if(PatientWindowsOpen!=null) {//FB-2d-1: beside the program
						BesideProgramWindows.ShowLabCase(PatientWindowsOpen,FindForm(),labCase,false,() => RefreshIfShowing(labCase.PatNum),patient:Pd.Patient);
					}
					else {
						using FormLabCaseEdit formLabCaseEdit=new FormLabCaseEdit();
						formLabCaseEdit.LabCaseCur=labCase;
						formLabCaseEdit.ShowDialog();
						//needs to always refresh due to complex ok/cancel
					}
					break;
				case ProgNotesRowType.Task:
					FormTaskEdit formTaskEdit=FormTaskEdit.CreateFor(rowPk);
					if(formTaskEdit==null) {
						MsgBox.Show(this,"This task has been deleted by another user.");
					}
					else {
						formTaskEdit.Show();//non-modal
					}
					break;
				case ProgNotesRowType.Apt:
					if(PatientWindowsOpen!=null && !Programs.UsingEcwTightOrFullMode()) {//FB-2d-3: beside the program (eCW's Complete closes the program: blocking)
						long patNumShown=Pd.PatNum;
						BesideProgramWindows.ShowApptEdit(PatientWindowsOpen,FindForm(),rowPk,isSaved => RefreshIfShowing(patNumShown,isSaved),
							formApptEditPrepare => formApptEditPrepare.IsInChartModule=true,patNum:patNumShown);
						return;
					}
					FormApptEdit formApptEdit=new FormApptEdit(rowPk);//Disposed below because of variable.
					//PinIsVisible=false
					formApptEdit.IsInChartModule=true;
					formApptEdit.ShowDialog();
					if(formApptEdit.IsEcwCloseOD) {//Only true when using ECW and user clicks FormApptEdit.butComplete.
						this.FindForm().Close();
						return;
					}
					if(formApptEdit.DialogResult!=DialogResult.OK) {
						return;
					}
					formApptEdit.Dispose();
					if(!_isModuleSelected) {
						//Example: Sent the appt to the pinboard from the chart.
						//There is no need to perform a module selected at the end of this method since the module has been refreshed already.
						return;
					}
					break;
				case ProgNotesRowType.EmailMessage:
					EmailMessage emailMessage=EmailReadsL.GetOne(FindForm(),rowPk);
					if(emailMessage==null) {
						return;//said
					}
					using(FormEmailMessageEdit formEmailMessageEdit=new FormEmailMessageEdit(emailMessage)) {
						formEmailMessageEdit.ShowDialog();
						if(formEmailMessageEdit.DialogResult!=DialogResult.OK) {
							return;
						}
					}
					break;
				case ProgNotesRowType.Sheet:
					if(!FormOpenL.TryGetSheet(rowPk,out Sheet sheet)) {
						return;
					}
					SheetUtilL.ShowSheet(sheet,GetPatientWhole(),FormSheetFillEdit_FormClosing);
					break;
				case ProgNotesRowType.EForm:
					if(!FormOpenL.TryGetEForm(rowPk,out EForm eForm)) {
						return;
					}
					FrmEFormFillEdit frmEFormFillEdit=new FrmEFormFillEdit();
					frmEFormFillEdit.EFormCur=eForm;
					frmEFormFillEdit.ShowDialog();
					if(frmEFormFillEdit.IsDialogCancel){
						//User truly cancelled. If they deleted, then dialog would have been ok.
						return;
					}
					//It will refresh below
					break;
				case ProgNotesRowType.ChartLetter:
					ChartLetters_OpenReadOnly(rowPk);//A read-only copy opens in another program; nothing here changes.
					return;
				case ProgNotesRowType.FormPat:
					if(!FormFormPatEdit.TryRead(rowPk,out FormPat formPat)) {
						return;
					}
					using(FormFormPatEdit formFormPatEdit=new FormFormPatEdit()) {
						formFormPatEdit.FormPatCur=formPat;
						formFormPatEdit.ShowDialog();
						if(formFormPatEdit.DialogResult==DialogResult.OK) {
							ModuleSelected(Pd.PatNum);//Why is this called here and down 3 lines? Do we need the Allocator, or should we return here?
						}
					}
					break;
			}
			ModuleSelected(Pd.PatNum);
			if(Pd.Patient==null) {//Don't worry about running the Allocator if the patient is already deleted.
				return;
			}
			Reporting.Allocators.MyAllocator1_ProviderPayment.AllocateWithToolCheck(Pd.Patient.Guarantor);
		}

		private void gridProg_KeyDown(object sender,KeyEventArgs e) {
			if(NoteRow_GridKeyDown(e)) {//FB-3a: Enter or F2 opens a group note in its row
				return;
			}
			if(e.KeyCode==Keys.Delete || e.KeyCode==Keys.Back) {
				DeleteRows();
			}
		}

		private void listButtonCats_Click(object sender,EventArgs e) {
			FillProcButtons();
		}

		private void listDx_SelectionChangeCommitted(object sender,EventArgs e) {
			if(listDx.SelectedIndex==-1 //Just in case
				|| Defs.GetDefsForCategory(DefCat.Diagnosis,true).Any(x => x.DefNum==listDx.GetSelected<Def>().DefNum))//Cached def was hidden by another user.
			{
				return;
			}
			MsgBox.Show(this,"The selected Diagnosis has been hidden.");
			ModuleSelected(Pd.PatNum);
		}

		private void listViewButtons_Click(object sender,EventArgs e) {
			if(listViewButtons.SelectedIndices.Count>0 && !IsEntryDateValid()) {
				return;
			}
			if(_procStatNew==ProcStat.C) {
				if(!PrefC.GetBool(PrefName.AllowSettingProcsComplete)) {
					MsgBox.Show(this,"Set the procedure complete by setting the appointment complete. "
						+"If you want to be able to set procedures complete, you must turn on that option in Setup | Preferences | Chart - General | Procedures.");
					return;
				}
				if(!Security.IsAuthorized(EnumPermType.ProcComplCreate,PIn.Date(textDate.Text))) {
					return;
				}
			}
			if(listViewButtons.SelectedIndices.Count==0) {
				return;
			}
			ProcButton procButton=_procButtonArray[listViewButtons.SelectedIndices[0]];
			ProcButtonClicked(procButton);
		}

		private void radioEntryC_CheckedChanged(object sender,EventArgs e) {
			_procStatNew=ProcStat.C;
		}

		private void radioEntryCn_CheckedChanged(object sender,EventArgs e) {
			_procStatNew=ProcStat.Cn;
		}

		private void radioEntryEC_CheckedChanged(object sender,EventArgs e) {
			_procStatNew=ProcStat.EC;
		}

		private void radioEntryEO_CheckedChanged(object sender,EventArgs e) {
			_procStatNew=ProcStat.EO;
		}

		private void radioEntryR_CheckedChanged(object sender,EventArgs e) {
			_procStatNew=ProcStat.R;
		}

		private void radioEntryTP_CheckedChanged(object sender,EventArgs e) {
			_procStatNew=ProcStat.TP;
		}

		public void TaskGoToEvent(object sender,CancelEventArgs e) {
			if(!_isModuleSelected) {
				return;
			}
			FormTaskEdit formTaskEdit=(FormTaskEdit)sender;
			TaskObjectType taskObjectType=formTaskEdit.TaskObjectTypeGoTo;
			long keyNum=formTaskEdit.KeyNumGoTo;
			if(taskObjectType==TaskObjectType.None) {
				if(!IsHoldingCommands) {//else the next patient is on the way, and must not be left for nobody
					ModuleSelected(Pd.PatNum);
				}
				return;
			}
			if(taskObjectType==TaskObjectType.Patient) {
				if(keyNum!=0) {
					Patient patient=Patients.GetPat(keyNum);
					GlobalFormOpenDental.PatientSelected(patient,false);
					ModuleSelected(patient.PatNum);
					return;
				}
			}
			if(taskObjectType==TaskObjectType.Appointment) {
				//There's nothing to do here, since we're not in the appt module.
				return;
			}
		}

		///<summary>Before procedures are entered or set complete, which take the date of the box. False when it has a date that is none: it is said and stays in the box. Before, today's date was taken for it, or the
		///permission was looked up for 01/01/0001. An empty box is today, as always.</summary>
		private bool IsEntryDateValid() {
			if(string.IsNullOrWhiteSpace(textDate.Text) || textDate.IsValid()) {
				return true;
			}
			MsgBox.Show(this,"Please enter a valid date.");
			return false;
		}

		private void textDate_Leave(object sender,EventArgs e) {
			if(IsHoldingCommands) {//nobody left it: another patient is on the way
				return;
			}
			if(!DateTime.TryParse(textDate.Text, out DateTime dateTimeSelected)) {
				MsgBox.Show(this,"Please enter a valid date.");
				return;
			}
			if(dateTimeSelected.Date>DateTime.Today && !PrefC.GetBool(PrefName.FutureTransDatesAllowed)) {
				MsgBox.Show(this,"Procedure cannot be set for future date.");
				textDate.Text=DateTime.Today.Date.ToString();
			}
		}

		private void textProcCode_Enter(object sender,EventArgs e) {
			if(textProcCode.Text==Lan.g(this,"Type Proc Code")) {
				textProcCode.Text="";
			}
		}

		private void textProcCode_KeyDown(object sender,KeyEventArgs e) {
			if(e.KeyCode!=Keys.Return || IsHoldingCommands) {
				return;
			}
			EnterTypedCode();
			e.Handled=true;
			e.SuppressKeyPress=true;
		}

		private void textProcCode_TextChanged(object sender,EventArgs e) {
			if(textProcCode.Text!="d") {
				return;
			}
			textProcCode.Text="D";
			textProcCode.SelectionStart=1;
		}
		#endregion Methods - Event Handlers - Tab EnterTx

		#region Methods - Event Handlers - Tab MissingTeeth
		///<summary>What one button does to the marks of the teeth: through the OpenPMS API in one save (MA-ROUTE-CHART); refused, the user is told and the chart shows what is
		///stored.</summary>
		private void SaveToothMarks(Action actionWrites) {
			using ApiSaveScope apiSaveScope=SavesOfChart();//READS-CHART
			ClinicalL.TrySave(() => ToothSaves.Run(Pd.PatNum,actionWrites));
		}

		private void butEdentulous_Click(object sender,EventArgs e) {
			SaveToothMarks(() => {
				ToothInitials.ClearAllValuesForType(Pd.PatNum,ToothInitialType.Missing);
				for(int i=1;i<=32;i++) {
					ToothInitials.SetValueQuick(Pd.PatNum,i.ToString(),ToothInitialType.Missing,0);
				}
			});
			RefreshMarks(EnumPdTable.ToothInitial);
			FillToothChart(false);
		}

		private void butHidden_Click(object sender,EventArgs e) {
			if(_toothChartRelay.SelectedTeeth.Count==0) {
				MsgBox.Show(this,"Please select teeth first.");
				return;
			}
			SaveToothMarks(() => {
				for(int i=0;i<_toothChartRelay.SelectedTeeth.Count;i++) {
					ToothInitials.SetValue(Pd.PatNum,_toothChartRelay.SelectedTeeth[i],ToothInitialType.Hidden);
				}
			});
			RefreshMarks(EnumPdTable.ToothInitial);
			FillToothChart(false);
		}

		private void butMissing_Click(object sender,EventArgs e) {
			if(_toothChartRelay.SelectedTeeth.Count==0) {
				MsgBox.Show(this,"Please select teeth first.");
				return;
			}
			SaveToothMarks(() => {
				for(int i=0;i<_toothChartRelay.SelectedTeeth.Count;i++) {
					ToothInitials.SetValue(Pd.PatNum,_toothChartRelay.SelectedTeeth[i],ToothInitialType.Missing);
				}
			});
			RefreshMarks(EnumPdTable.ToothInitial);
			FillToothChart(false);
		}

		private void butNotMissing_Click(object sender,EventArgs e) {
			if(_toothChartRelay.SelectedTeeth.Count==0) {
				MsgBox.Show(this,"Please select teeth first.");
				return;
			}
			SaveToothMarks(() => {
				for(int i=0;i<_toothChartRelay.SelectedTeeth.Count;i++) {
					ToothInitials.ClearValue(Pd.PatNum,_toothChartRelay.SelectedTeeth[i],ToothInitialType.Missing);
				}
			});
			RefreshMarks(EnumPdTable.ToothInitial);
			FillToothChart(false);
		}

		private void butUnhide_Click(object sender,EventArgs e) {
			if(listHidden.SelectedIndex==-1) {
				MsgBox.Show(this,"Please select an item from the list first.");
				return;
			}
			SaveToothMarks(() => {
				ToothInitials.ClearValue(Pd.PatNum,(string)_listHiddenTeeth[listHidden.SelectedIndex],ToothInitialType.Hidden);
			});
			RefreshMarks(EnumPdTable.ToothInitial);
			FillToothChart(false);
		}		
		#endregion Methods - Event Handlers - Tab MissingTeeth

		#region Methods - Event Handlers - Tab Movements
		private void butApplyMovements_Click(object sender,EventArgs e) {
			if(!textShiftM.IsValid()
				|| !textShiftO.IsValid()
				|| !textShiftB.IsValid()
				|| !textRotate.IsValid()
				|| !textTipM.IsValid()
				|| !textTipB.IsValid())
			{
				MsgBox.Show(this,"Please fix errors first.");
				return;
			}
			SaveToothMarks(() => {
				for(int i=0;i<_toothChartRelay.SelectedTeeth.Count;i++) {
					if(textShiftM.Text!=""){
						ToothInitials.SetValue(Pd.PatNum,_toothChartRelay.SelectedTeeth[i],ToothInitialType.ShiftM,PIn.Float(textShiftM.Text));
					}
					if(textShiftO.Text!="") {
						ToothInitials.SetValue(Pd.PatNum,_toothChartRelay.SelectedTeeth[i],ToothInitialType.ShiftO,PIn.Float(textShiftO.Text));
					}
					if(textShiftB.Text!="") {
						ToothInitials.SetValue(Pd.PatNum,_toothChartRelay.SelectedTeeth[i],ToothInitialType.ShiftB,PIn.Float(textShiftB.Text));
					}
					if(textRotate.Text!="") {
						ToothInitials.SetValue(Pd.PatNum,_toothChartRelay.SelectedTeeth[i],ToothInitialType.Rotate,PIn.Float(textRotate.Text));
					}
					if(textTipM.Text!="") {
						ToothInitials.SetValue(Pd.PatNum,_toothChartRelay.SelectedTeeth[i],ToothInitialType.TipM,PIn.Float(textTipM.Text));
					}
					if(textTipB.Text!="") {
						ToothInitials.SetValue(Pd.PatNum,_toothChartRelay.SelectedTeeth[i],ToothInitialType.TipB,PIn.Float(textTipB.Text));
					}
				}
			});
			RefreshMarks(EnumPdTable.ToothInitial);
			FillToothChart(true);
		}

		private void butClearAllMovements_Click(object sender,EventArgs e) {
			if(!MsgBox.Show(this,MsgBoxButtons.OKCancel,"Clear all movements on all teeth for this patient?")) {
				return;
			}
			SaveToothMarks(() => {
				ToothInitials.ClearAllValuesForType(Pd.PatNum,ToothInitialType.Rotate);
				ToothInitials.ClearAllValuesForType(Pd.PatNum,ToothInitialType.ShiftB);
				ToothInitials.ClearAllValuesForType(Pd.PatNum,ToothInitialType.ShiftM);
				ToothInitials.ClearAllValuesForType(Pd.PatNum,ToothInitialType.ShiftO);
				ToothInitials.ClearAllValuesForType(Pd.PatNum,ToothInitialType.TipB);
				ToothInitials.ClearAllValuesForType(Pd.PatNum,ToothInitialType.TipM);
			});
			RefreshMarks(EnumPdTable.ToothInitial);
			FillToothChart(true);
		}

		private void butClearSelectedMovements_Click(object sender, EventArgs e) {
			SaveToothMarks(() => {
				for(int i=0;i<_toothChartRelay.SelectedTeeth.Count;i++) {
					ToothInitials.ClearValue(Pd.PatNum,_toothChartRelay.SelectedTeeth[i],ToothInitialType.Rotate);
					ToothInitials.ClearValue(Pd.PatNum,_toothChartRelay.SelectedTeeth[i],ToothInitialType.ShiftB);
					ToothInitials.ClearValue(Pd.PatNum,_toothChartRelay.SelectedTeeth[i],ToothInitialType.ShiftM);
					ToothInitials.ClearValue(Pd.PatNum,_toothChartRelay.SelectedTeeth[i],ToothInitialType.ShiftO);
					ToothInitials.ClearValue(Pd.PatNum,_toothChartRelay.SelectedTeeth[i],ToothInitialType.TipB);
					ToothInitials.ClearValue(Pd.PatNum,_toothChartRelay.SelectedTeeth[i],ToothInitialType.TipM);
				}
			});
			RefreshMarks(EnumPdTable.ToothInitial);
			FillToothChart(true);
		}

		private void butRotateMinus_Click(object sender,EventArgs e) {
			if(_toothChartRelay.SelectedTeeth.Count==0) {
				MsgBox.Show(this,"Please select teeth first.");
				return;
			}
			SaveToothMarks(() => {
				for(int i=0;i<_toothChartRelay.SelectedTeeth.Count;i++) {
					ToothInitials.AddMovement(Pd.ListToothInitials,Pd.PatNum,_toothChartRelay.SelectedTeeth[i],ToothInitialType.Rotate,-20);
				}
			});
			RefreshMarks(EnumPdTable.ToothInitial);
			FillToothChart(true);
		}

		private void butRotatePlus_Click(object sender,EventArgs e) {
			if(_toothChartRelay.SelectedTeeth.Count==0) {
				MsgBox.Show(this,"Please select teeth first.");
				return;
			}
			SaveToothMarks(() => {
				for(int i=0;i<_toothChartRelay.SelectedTeeth.Count;i++) {
					ToothInitials.AddMovement(Pd.ListToothInitials,Pd.PatNum,_toothChartRelay.SelectedTeeth[i],ToothInitialType.Rotate,20);
				}
			});
			RefreshMarks(EnumPdTable.ToothInitial);
			FillToothChart(true);
		}

		private void butShiftBminus_Click(object sender,EventArgs e) {
			if(_toothChartRelay.SelectedTeeth.Count==0) {
				MsgBox.Show(this,"Please select teeth first.");
				return;
			}
			SaveToothMarks(() => {
				for(int i=0;i<_toothChartRelay.SelectedTeeth.Count;i++) {
					ToothInitials.AddMovement(Pd.ListToothInitials,Pd.PatNum,_toothChartRelay.SelectedTeeth[i],ToothInitialType.ShiftB,-2);
				}
			});
			RefreshMarks(EnumPdTable.ToothInitial);
			FillToothChart(true);
		}

		private void butShiftBplus_Click(object sender,EventArgs e) {
			if(_toothChartRelay.SelectedTeeth.Count==0) {
				MsgBox.Show(this,"Please select teeth first.");
				return;
			}
			SaveToothMarks(() => {
				for(int i=0;i<_toothChartRelay.SelectedTeeth.Count;i++) {
					ToothInitials.AddMovement(Pd.ListToothInitials,Pd.PatNum,_toothChartRelay.SelectedTeeth[i],ToothInitialType.ShiftB,2);
				}
			});
			RefreshMarks(EnumPdTable.ToothInitial);
			FillToothChart(true);
		}

		private void butShiftMminus_Click(object sender,EventArgs e) {
			if(_toothChartRelay.SelectedTeeth.Count==0) {
				MsgBox.Show(this,"Please select teeth first.");
				return;
			}
			SaveToothMarks(() => {
				for(int i=0;i<_toothChartRelay.SelectedTeeth.Count;i++) {
					ToothInitials.AddMovement(Pd.ListToothInitials,Pd.PatNum,_toothChartRelay.SelectedTeeth[i],ToothInitialType.ShiftM,-2);
				}
			});
			RefreshMarks(EnumPdTable.ToothInitial);
			FillToothChart(true);
		}

		private void butShiftMplus_Click(object sender,EventArgs e) {
			if(_toothChartRelay.SelectedTeeth.Count==0) {
				MsgBox.Show(this,"Please select teeth first.");
				return;
			}
			SaveToothMarks(() => {
				for(int i=0;i<_toothChartRelay.SelectedTeeth.Count;i++) {
					ToothInitials.AddMovement(Pd.ListToothInitials,Pd.PatNum,_toothChartRelay.SelectedTeeth[i],ToothInitialType.ShiftM,2);
				}
			});
			RefreshMarks(EnumPdTable.ToothInitial);
			FillToothChart(true);
		}

		private void butShiftOminus_Click(object sender,EventArgs e) {
			if(_toothChartRelay.SelectedTeeth.Count==0) {
				MsgBox.Show(this,"Please select teeth first.");
				return;
			}
			SaveToothMarks(() => {
				for(int i=0;i<_toothChartRelay.SelectedTeeth.Count;i++) {
					ToothInitials.AddMovement(Pd.ListToothInitials,Pd.PatNum,_toothChartRelay.SelectedTeeth[i],ToothInitialType.ShiftO,-2);
				}
			});
			RefreshMarks(EnumPdTable.ToothInitial);
			FillToothChart(true);
		}

		private void butShiftOplus_Click(object sender,EventArgs e) {
			if(_toothChartRelay.SelectedTeeth.Count==0) {
				MsgBox.Show(this,"Please select teeth first.");
				return;
			}
			SaveToothMarks(() => {
				for(int i=0;i<_toothChartRelay.SelectedTeeth.Count;i++) {
					ToothInitials.AddMovement(Pd.ListToothInitials,Pd.PatNum,_toothChartRelay.SelectedTeeth[i],ToothInitialType.ShiftO,2);
				}
			});
			RefreshMarks(EnumPdTable.ToothInitial);
			FillToothChart(true);
		}

		private void butTipBminus_Click(object sender,EventArgs e) {
			if(_toothChartRelay.SelectedTeeth.Count==0) {
				MsgBox.Show(this,"Please select teeth first.");
				return;
			}
			SaveToothMarks(() => {
				for(int i=0;i<_toothChartRelay.SelectedTeeth.Count;i++) {
					ToothInitials.AddMovement(Pd.ListToothInitials,Pd.PatNum,_toothChartRelay.SelectedTeeth[i],ToothInitialType.TipB,-10);
				}
			});
			RefreshMarks(EnumPdTable.ToothInitial);
			FillToothChart(true);
		}

		private void butTipBplus_Click(object sender,EventArgs e) {
			if(_toothChartRelay.SelectedTeeth.Count==0) {
				MsgBox.Show(this,"Please select teeth first.");
				return;
			}
			SaveToothMarks(() => {
				for(int i=0;i<_toothChartRelay.SelectedTeeth.Count;i++) {
					ToothInitials.AddMovement(Pd.ListToothInitials,Pd.PatNum,_toothChartRelay.SelectedTeeth[i],ToothInitialType.TipB,10);
				}
			});
			RefreshMarks(EnumPdTable.ToothInitial);
			FillToothChart(true);
		}

		private void butTipMminus_Click(object sender,EventArgs e) {
			if(_toothChartRelay.SelectedTeeth.Count==0) {
				MsgBox.Show(this,"Please select teeth first.");
				return;
			}
			SaveToothMarks(() => {
				for(int i=0;i<_toothChartRelay.SelectedTeeth.Count;i++) {
					ToothInitials.AddMovement(Pd.ListToothInitials,Pd.PatNum,_toothChartRelay.SelectedTeeth[i],ToothInitialType.TipM,-10);
				}
			});
			RefreshMarks(EnumPdTable.ToothInitial);
			FillToothChart(true);
		}

		private void butTipMplus_Click(object sender,EventArgs e) {
			if(_toothChartRelay.SelectedTeeth.Count==0) {
				MsgBox.Show(this,"Please select teeth first.");
				return;
			}
			SaveToothMarks(() => {
				for(int i=0;i<_toothChartRelay.SelectedTeeth.Count;i++) {
					ToothInitials.AddMovement(Pd.ListToothInitials,Pd.PatNum,_toothChartRelay.SelectedTeeth[i],ToothInitialType.TipM,10);
				}
			});
			RefreshMarks(EnumPdTable.ToothInitial);
			FillToothChart(true);
		}
		#endregion Methods - Event Handlers - Tab Movements

		#region Methods - Event Handlers - Tab Primary
		private void butAllPerm_Click(object sender,EventArgs e) {
			SaveToothMarks(() => {
				ToothInitials.ClearAllValuesForType(Pd.PatNum,ToothInitialType.Primary);
			});
			RefreshMarks(EnumPdTable.ToothInitial);
			FillToothChart(false);
		}

		private void butAllPrimary_Click(object sender,EventArgs e) {
			SaveToothMarks(() => {
				ToothInitials.ClearAllValuesForType(Pd.PatNum,ToothInitialType.Primary);
				for(int i=1;i<=32;i++){
					ToothInitials.SetValueQuick(Pd.PatNum,i.ToString(),ToothInitialType.Primary,0);
				}
			});
			RefreshMarks(EnumPdTable.ToothInitial);
			FillToothChart(false);
		}

		private void butMixed_Click(object sender,EventArgs e) {
			SaveToothMarks(() => {
				ToothInitials.ClearAllValuesForType(Pd.PatNum,ToothInitialType.Primary);
				string[] stringArrayPriTeeth=new string[] 
					{"1","2","4","5","6","11","12","13","15","16","17","18","20","21","22","27","28","29","31","32"};
				for(int i=0;i<stringArrayPriTeeth.Length;i++) {
					ToothInitials.SetValueQuick(Pd.PatNum,stringArrayPriTeeth[i],ToothInitialType.Primary,0);
				}
			});
			RefreshMarks(EnumPdTable.ToothInitial);
			FillToothChart(false);
		}

		private void butPerm_Click(object sender,EventArgs e) {
			if(_toothChartRelay.SelectedTeeth.Count==0) {
				MsgBox.Show(this,"Please select teeth first.");
				return;
			}
			SaveToothMarks(() => {
				for(int i=0;i<_toothChartRelay.SelectedTeeth.Count;i++) {
					if(Tooth.IsPrimary(_toothChartRelay.SelectedTeeth[i])){
						ToothInitials.ClearValue(Pd.PatNum,Tooth.PriToPerm(_toothChartRelay.SelectedTeeth[i])
							,ToothInitialType.Primary);
						continue;
					}
					ToothInitials.ClearValue(Pd.PatNum,_toothChartRelay.SelectedTeeth[i]
						,ToothInitialType.Primary);
				}
			});
			RefreshMarks(EnumPdTable.ToothInitial);
			FillToothChart(false);
		}

		private void butPrimary_Click(object sender,EventArgs e) {
			if(_toothChartRelay.SelectedTeeth.Count==0) {
				MsgBox.Show(this,"Please select teeth first.");
				return;
			}
			SaveToothMarks(() => {
				for(int i=0;i<_toothChartRelay.SelectedTeeth.Count;i++) {
					ToothInitials.SetValue(Pd.PatNum,_toothChartRelay.SelectedTeeth[i],ToothInitialType.Primary);
				}
			});
			RefreshMarks(EnumPdTable.ToothInitial);
			FillToothChart(false);
		}
		#endregion Methods - Event Handlers - Tab Primary

		#region Methods - Event Handlers - Tab Planned Appts
		///<summary>This is the listener for the Delete button.</summary>
		private void butClear_Click(object sender,EventArgs e) {
			using ApiSaveScope apiSaveScope=SavesOfChart();//READS-CHART
			if(gridPlanned.SelectedIndices.Length==0) {
				MsgBox.Show(this,"Please select an item first");
				return;
			}
			if(!Security.IsAuthorized(EnumPermType.AppointmentDelete)) {
				return;
			}
			if(!MsgBox.Show(this,MsgBoxButtons.OKCancel,"Delete planned appointment(s)?")) {
				return;
			}
			AppointmentL.TrySave(this,() =>
				Appointments.DeletePlanned(gridPlanned.SelectedIndices.Select(x => PIn.Long(_listDataRowsPlannedAppts[x]["AptNum"].ToString())).ToList()));
			ModuleSelected(Pd.PatNum);
		}

		private void butDown_Click(object sender,EventArgs e) {
			using ApiSaveScope apiSaveScope=SavesOfChart();//READS-CHART
			if(gridPlanned.SelectedIndices.Length==0) {
				MsgBox.Show(this,"Please select an item first.");
				return;
			}
			if(gridPlanned.SelectedIndices.Length>1) {
				MsgBox.Show(this,"Please only select one item first.");
				return;
			}
			int idx=gridPlanned.SelectedIndices[0];
			if(idx==_listDataRowsPlannedAppts.Count-1) {
				return;
			}
			DataRow dataRowSelectedAppt=_listDataRowsPlannedAppts[idx];//Get selected data row
			DataRow dataRowBelowSelectedAppt=_listDataRowsPlannedAppts[idx+1];//Get data row below the selected, since we are moving down we are going to need it to adjust its item order
			moveItemOrderHelper(dataRowSelectedAppt,PIn.Int(dataRowBelowSelectedAppt["ItemOrder"].ToString()));//Sets the selected rows item order = the above rows and adjust everything inbetween
			bool isSaved=saveChangesToDBHelper();//Loops through list, gets PlannedAppt, sets the new ItemOrder and then updates if needed
			if(IsReadThroughApi) {
				OrderPlannedRows(isSaved);//READS-CHART
			}
			else {
				Pd.TablePlannedAppts=ChartModules.GetPlannedApt(Pd.PatNum);
			}
			_listAptNumsSelected.Clear();
			FillPlanned();
			gridPlanned.SetSelected(idx+1,true);
		}

		private void butNew_Click(object sender,EventArgs e) {
			using ApiSaveScope apiSaveScope=SavesOfChart();//READS-CHART
			if(IsPatientNull()) {
				MsgBox.Show(this,"Please select a Patient.");
				return;
			}
			List<long> listProcNums=null;
			if(checkTreatPlans.Checked && gridTpProcs.SelectedGridRows.Count>0) {//Showing TPs and user has proc selections.
				if( _listTreatPlans[gridTreatPlans.GetSelectedIndex()].TPStatus!=TreatPlanStatus.Active) {//Only allow pre selecting procs on active TP.
					string msgText=Lans.g(this,"Planned appointments can only be created using an Active treatment plan when selecting Procedures.")+"\r\n"
						+Lans.g(this,"Continue without selections?");
					if(MessageBox.Show(msgText,"",MessageBoxButtons.YesNo)!=DialogResult.Yes) {
						return;	
					}
				}
				else {
					listProcNums=gridTpProcs.SelectedGridRows
						.FindAll(x => x.Tag!=null && x.Tag.GetType()==typeof(ProcTP))//ProcTP's only
						.Select(x => ((ProcTP)(x.Tag)).ProcNumOrig).ToList();//get ProcNums
				}
			}
			int itemOrder=Pd.TablePlannedAppts.Rows.Count+1;
			if(AppointmentL.CreatePlannedAppt(GetPatientWhole(),itemOrder,listProcNums)==PlannedApptStatus.FillGridNeeded) {
				FillPlanned();
				ChartLook();
			}
		}

		///<summary></summary>
		private void butPin_Click(object sender,EventArgs e) {
			if(gridPlanned.SelectedIndices.Length==0) {
				MsgBox.Show(this,"Please select an item first");
				return;
			}
			if(Pd.Patient.PatStatus.In(PatientStatus.Archived,PatientStatus.Deceased)) {
				MsgBox.Show(this,"Appointments cannot be scheduled for "+Pd.Patient.PatStatus.ToString().ToLower()+" patients.");
				return;
			}
			//25.3: pinning a planned appointment copies it and needs no Appointment Move; a row whose scheduled appointment would be moved does.
			if(gridPlanned.SelectedIndices.Any(x => ApptPermissionRules.IsPlannedRowPinAMove((ApptStatus)PIn.Long(_listDataRowsPlannedAppts[x]["AptStatus"].ToString())))
				&& !Security.IsAuthorized(EnumPermType.AppointmentMove))
			{
				return;
			}
			List<long> listAptNums=new List<long>();
			for(int i=0;i<gridPlanned.SelectedIndices.Length;i++) {
				long aptNum=PIn.Long(_listDataRowsPlannedAppts[gridPlanned.SelectedIndices[i]]["AptNum"].ToString());
				if(GetProceduresOfAppointment(aptNum,isPlanned:true).Exists(x => x.ProcStatus==ProcStat.C)) {
					MsgBox.Show(this,"Not allowed to send a planned appointment to the pinboard if completed procedures are attached. Edit the planned "
						+"appointment first.");
					return;
				}
				ApptStatus apptStatus=(ApptStatus)(PIn.Long(_listDataRowsPlannedAppts[gridPlanned.SelectedIndices[i]]["AptStatus"].ToString()));
				if(apptStatus==ApptStatus.Complete) {
					//Warn the user they are moving a completed appointment.
					if(!MsgBox.Show(this,MsgBoxButtons.OKCancel,"You are about to move an already completed appointment.  Continue?")) {
						return;
					}
					listAptNums.Add(PIn.Long(_listDataRowsPlannedAppts[gridPlanned.SelectedIndices[i]]["SchedAptNum"].ToString()));
				}
				else if(apptStatus==ApptStatus.Scheduled) {
					//Warn the user they are moving an already scheduled appointment.
					if(!MsgBox.Show(this,MsgBoxButtons.OKCancel,"You are about to move an appointment already on the schedule.  Continue?")) {
						return;
					}
					listAptNums.Add(PIn.Long(_listDataRowsPlannedAppts[gridPlanned.SelectedIndices[i]]["SchedAptNum"].ToString()));
				}
				else if(apptStatus==ApptStatus.UnschedList || apptStatus==ApptStatus.Broken) {
					//Dont need to warn user, just put onto the pinboard.
					listAptNums.Add(PIn.Long(_listDataRowsPlannedAppts[gridPlanned.SelectedIndices[i]]["SchedAptNum"].ToString())); 
				}
				else { //No appointment
					listAptNums.Add(aptNum);
				}
			}
			GlobalFormOpenDental.GoToModule(EnumModuleType.Appointments, listPinApptNums:listAptNums, dateSelected:DateTime.Today);
		}

		private void butUp_Click(object sender,EventArgs e) {
			using ApiSaveScope apiSaveScope=SavesOfChart();//READS-CHART
			if(gridPlanned.SelectedIndices.Length==0) {
				MsgBox.Show(this,"Please select an item first.");
				return;
			}
			if(gridPlanned.SelectedIndices.Length>1) {
				MsgBox.Show(this,"Please only select one item first.");
				return;
			}
			int idx=gridPlanned.SelectedIndices[0];
			if(idx==0) {
				return;
			}
			DataRow dataRowSelectedAppt=_listDataRowsPlannedAppts[idx];//Get selected data row
			//Get data row above the selected, since we are moving up we are going to need it to adjust its item order
			DataRow rowAboveSelectedAppt=_listDataRowsPlannedAppts[idx-1];//idx guaranteed to be >0
			moveItemOrderHelper(dataRowSelectedAppt,PIn.Int(rowAboveSelectedAppt["ItemOrder"].ToString()));//Sets the selected rows item order = the above rows and adjust everything inbetween
			bool isSaved=saveChangesToDBHelper();//Loops through list, gets PlannedAppt, sets the new ItemOrder and then updates if needed
			if(IsReadThroughApi) {
				OrderPlannedRows(isSaved);//READS-CHART
			}
			else {
				Pd.TablePlannedAppts=ChartModules.GetPlannedApt(Pd.PatNum);
			}
			_listAptNumsSelected.Clear();
			FillPlanned();
			gridPlanned.SetSelected(idx-1,true);
		}

		private void checkDone_Click(object sender,EventArgs e) {
			using ApiSaveScope apiSaveScope=SavesOfChart();//READS-CHART
			Patient patientOld=Pd.Patient.Copy();
			if(checkDone.Checked) {
				if(_tablePlannedAll.Rows.Count>0) {
					if(!Security.IsAuthorized(EnumPermType.AppointmentDelete)) {
						checkDone.Checked=false;
						return;
					}
					if(!MsgBox.Show(this,MsgBoxButtons.OKCancel,"ALL planned appointment(s) will be deleted. Continue?")) {
						checkDone.Checked=false;
						return; 
					}
					if(!AppointmentCalls.IsOn()) {
						Appointments.DeletePlanned(_tablePlannedAll.Select().Select(x => PIn.Long(x["AptNum"].ToString())).ToList());
					}
				}
				if(AppointmentCalls.IsOn()) {//MA-ROUTE-APPT: deleted and marked in one save
					SetPlannedDoneRouted(true);
					return;
				}
				Pd.Patient.PlannedIsDone=true;
				SetupListsL.TrySave(() => Patients.Update(Pd.Patient,patientOld),Pd.Patient,patientOld);
				ModuleSelected(Pd.PatNum);
				return;
			}
			if(AppointmentCalls.IsOn()) {
				SetPlannedDoneRouted(false);
				return;
			}
			Pd.Patient.PlannedIsDone=false;
			SetupListsL.TrySave(() => Patients.Update(Pd.Patient,patientOld),Pd.Patient,patientOld);
			ModuleSelected(Pd.PatNum);
		}

		private void checkShowCompleted_CheckedChanged(object sender,EventArgs e) {
			_listAptNumsSelected.Clear();
			for(int i=0;i<gridPlanned.SelectedIndices.Count();i++) {
				_listAptNumsSelected.Add(PIn.Long(_listDataRowsPlannedAppts[gridPlanned.SelectedIndices[i]]["AptNum"].ToString()));
			}
			FillPlanned();
		}

		private void gridPlanned_CellDoubleClick(object sender,ODGridClickEventArgs e) {
			using ApiSaveScope apiSaveScope=SavesOfChart();//READS-CHART
			long aptNum=(long)gridPlanned.ListGridRows[e.Row].Tag;
			if(PatientWindowsOpen!=null) {//FB-2d-3: beside the program; the module refreshes when it closes
				long patNumShown=Pd.PatNum;
				BesideProgramWindows.ShowApptEdit(PatientWindowsOpen,FindForm(),aptNum,isSaved => RefreshIfShowing(patNumShown,isSaved),patNum:patNumShown);
				return;
			}
			using FormApptEdit formApptEdit=new FormApptEdit(aptNum);
			formApptEdit.ShowDialog();
			if(_isModuleSelected) {
				ModuleSelected(Pd.PatNum);//if procs were added in appt, then this will display them
			}
			gridPlanned.SetAll(false);
			for(int i=0;i<gridPlanned.ListGridRows.Count;i++) {
				if((long)gridPlanned.ListGridRows[i].Tag!=aptNum) {
					continue;
				}
				gridPlanned.SetSelected(i,true);
			}
		}
		#endregion Methods - Event Handlers - Tab Planned Appts

		#region Methods - Event Handlers - Tab Show
		private void button1_Click(object sender, System.EventArgs e) {
			//sometimes used for testing purposes
		}

		private void butShowAll_Click(object sender,System.EventArgs e) {
			if(gridChartViews.ListGridRows.Count>0) {
				labelCustView.Visible=true;
			}
			chartCustViewChanged=true;
			checkShowTP.Checked=true;
			checkShowC.Checked=true;
			checkShowE.Checked=true;
			checkShowR.Checked=true;
			checkShowCn.Checked=true;
			checkNotes.Checked=true;
			checkAppt.Checked=true;
			checkComm.Checked=true;
			checkCommFamily.Checked=true;
			if(PrefC.GetBool(PrefName.ShowFeatureSuperfamilies)) {
				checkCommSuperFamily.Checked=true;
			}
			checkLabCase.Checked=true;
			checkRx.Checked=true;
			checkShowTeeth.Checked=false;
			checkTasks.Checked=true;
			checkEmail.Checked=true;
			checkSheets.Checked=true;
			FillProgNotes();
		}

		private void butShowNone_Click(object sender,System.EventArgs e) {
			if(gridChartViews.ListGridRows.Count>0) {
				labelCustView.Visible=true;
			}
			chartCustViewChanged=true;
			checkShowTP.Checked=false;
			checkShowC.Checked=false;
			checkShowE.Checked=false;
			checkShowR.Checked=false;
			checkShowCn.Checked=false;
			checkNotes.Checked=false;
			checkAppt.Checked=false;
			checkComm.Checked=false;
			checkCommFamily.Checked=false;
			checkCommSuperFamily.Checked=false;
			checkLabCase.Checked=false;
			checkRx.Checked=false;
			checkShowTeeth.Checked=false;
			checkTasks.Checked=false;
			checkEmail.Checked=false;
			checkSheets.Checked=false;
			FillProgNotes();
		}

		private void checkAppt_Click(object sender,EventArgs e) {
			if(gridChartViews.ListGridRows.Count>0) {
				labelCustView.Visible=true;
			}
			chartCustViewChanged=true;
			FillProgNotes();
		}

		private void checkAudit_Click(object sender,EventArgs e) {
			if(gridChartViews.ListGridRows.Count>0) {
				labelCustView.Visible=true;
			}
			chartCustViewChanged=true;
			FillProgNotes();
		}

		private void checkComm_Click(object sender,EventArgs e) {
			if(gridChartViews.ListGridRows.Count>0) {
				labelCustView.Visible=true;
			}
			if(!checkComm.Checked) {
				checkCommFamily.Checked=false;//uncheck family when comm is unchecked
				checkCommSuperFamily.Checked=false;//uncheck super family when comm is unchecked
			}
			chartCustViewChanged=true;
			FillProgNotes();
		}

		private void checkCommFamily_Click(object sender,EventArgs e) {
			if(gridChartViews.ListGridRows.Count>0) {
				labelCustView.Visible=true;
			}
			if(checkCommFamily.Checked) {
				checkComm.Checked=true;//check comm when family is checked
			}
			else {
				checkCommSuperFamily.Checked=false;//uncheck super family when family is unchecked
			}
			chartCustViewChanged=true;
			FillProgNotes();
		}

		private void checkCommSuperFamily_Click(object sender,EventArgs e) {
			if(gridChartViews.ListGridRows.Count>0) {
				labelCustView.Visible=true;
			}
			if(checkCommSuperFamily.Checked) {
				checkCommFamily.Checked=true;//check family when super family is checked
				checkComm.Checked=true;//check comm when super family is checked
			}
			chartCustViewChanged=true;
			FillProgNotes();
		}

		private void checkEmail_Click(object sender,EventArgs e) {
			if(gridChartViews.ListGridRows.Count>0) {
				labelCustView.Visible=true;
			}
			chartCustViewChanged=true;
			FillProgNotes();
		}

		private void checkLabCase_Click(object sender,EventArgs e) {
			if(gridChartViews.ListGridRows.Count>0) {
				labelCustView.Visible=true;
			}
			chartCustViewChanged=true;
			FillProgNotes();
		}

		private void checkNotes_Click(object sender,EventArgs e) {
			if(gridChartViews.ListGridRows.Count>0) {
				labelCustView.Visible=true;
			}
			chartCustViewChanged=true;
			FillProgNotes();
		}

		private void checkRx_Click(object sender,EventArgs e) {
			if(gridChartViews.ListGridRows.Count>0) {
				labelCustView.Visible=true;
			}
			chartCustViewChanged=true;
			FillProgNotes();
		}

		private void checkSheets_Click(object sender,EventArgs e) {
			if(gridChartViews.ListGridRows.Count>0) {
				labelCustView.Visible=true;
			}
			chartCustViewChanged=true;
			FillProgNotes();
		}

		private void checkShowC_Click(object sender,EventArgs e) {
			if(gridChartViews.ListGridRows.Count>0) {
				labelCustView.Visible=true;
			}
			chartCustViewChanged=true;
			FillProgNotes();
		}

		private void checkShowCn_Click(object sender,EventArgs e) {
			if(gridChartViews.ListGridRows.Count>0) {
				labelCustView.Visible=true;
			}
			chartCustViewChanged=true;
			FillProgNotes();
		}

		private void checkShowE_Click(object sender,EventArgs e) {
			if(gridChartViews.ListGridRows.Count>0) {
				labelCustView.Visible=true;
			}
			chartCustViewChanged=true;
			FillProgNotes();
		}

		private void checkShowR_Click(object sender,EventArgs e) {
			if(gridChartViews.ListGridRows.Count>0) {
				labelCustView.Visible=true;
			}
			chartCustViewChanged=true;
			FillProgNotes();
		}

		private void checkShowTP_Click(object sender,EventArgs e) {
			if(gridChartViews.ListGridRows.Count>0) {
				labelCustView.Visible=true;
			}
			chartCustViewChanged=true;
			FillProgNotes();
		}

		private void checkShowTeeth_Click(object sender,EventArgs e) {
			if(gridChartViews.ListGridRows.Count>0) {
				labelCustView.Visible=true;
			}
			chartCustViewChanged=true;
			if(checkShowTeeth.Checked) {
				checkShowTP.Checked=true;
				checkShowC.Checked=true;
				checkShowE.Checked=true;
				checkShowR.Checked=true;
				checkShowCn.Checked=true;
				checkNotes.Checked=true;
				checkAppt.Checked=false;
				checkComm.Checked=false;
				checkCommFamily.Checked=false;
				checkCommSuperFamily.Checked=false;
				checkLabCase.Checked=false;
				checkRx.Checked=false;
				checkEmail.Checked=false;
				checkTasks.Checked=false;
				checkSheets.Checked=false;
				FillProgNotes(true);
				return;
			}
			checkShowTP.Checked=true;
			checkShowC.Checked=true;
			checkShowE.Checked=true;
			checkShowR.Checked=true;
			checkShowCn.Checked=true;
			checkNotes.Checked=true;
			checkAppt.Checked=true;
			checkComm.Checked=true;
			checkCommFamily.Checked=true;
			if(PrefC.GetBool(PrefName.ShowFeatureSuperfamilies)) {
				checkCommSuperFamily.Checked=true;
			}
			checkLabCase.Checked=true;
			checkRx.Checked=true;
			checkEmail.Checked=true;
			checkTasks.Checked=true;
			checkSheets.Checked=true;
			FillProgNotes(true);
		}

		private void checkTasks_Click(object sender,EventArgs e) {
			if(gridChartViews.ListGridRows.Count>0) {
				labelCustView.Visible=true;
			}
			chartCustViewChanged=true;
			FillProgNotes();
		}

		private void labelSearchClear_Click(object sender,EventArgs e) {
			textSearch.Text="";
		}

		private void textSearch_TextChanged(object sender,EventArgs e) {
			labelSearchClear.Visible=(textSearch.Text!="");
			_isSearchPending=true;
			//search will happen when the timer ticks
		}

		private void _timerSearch_Tick(object sender, EventArgs e){
			//jordan 2020-08-05-All threading for this search has been removed. Timers always work better in UI.
			if(!_isSearchPending){
				return;
			}
			_isSearchPending=false;
			if(textSearch.Text=="") {
				_dateTimeLastSearch=DateTime.Now;//This is so that if a previous search is running, it won't fill the grid when it finishes.
				_searchTextPrevious="";
				_listDataRowsSearchResults?.Clear();
				_listDataRowsSearchResults=null;
				if(!_isFillingProgNotes) {//if we are currently filling the progress notes, we do not want to do so again
					FillProgNotes();
				}
				return;
			}
			if(IsPatientNull()) {//somebody typed and has left the patient or the module since: there are no notes to search
				return;
			}
			SearchProgNotes();
		}
		#endregion Methods - Event Handlers - Tab Show

		#region Methods - Event Handlers - Tab Draw
		private void butAddText_Click(object sender,EventArgs e) {
			using ApiSaveScope apiSaveScope=SavesOfChart();//READS-CHART
			InputBox inputBox=new InputBox("Text");
			inputBox.ShowDialog();
			if(inputBox.IsDialogCancel){
				return;
			}
			ToothInitial toothInitial=new ToothInitial();
			toothInitial.SetText(new PointF(),inputBox.StringResult);
			toothInitial.InitialType=ToothInitialType.Text;
			toothInitial.PatNum=Pd.PatNum;
			toothInitial.ColorDraw=panelDrawColor.BackColor;
			if(!ClinicalL.TrySave(() => ToothInitials.Insert(toothInitial))) {//MA-ROUTE-CHART
				RefreshMarks(EnumPdTable.ToothInitial);//it is there when only the answer was lost
				FillToothChart(true);
				return;
			}
			radioMoveText.Checked=true;
			_toothChartRelay.CursorTool=CursorTool.MoveText;
			RefreshMarks(EnumPdTable.ToothInitial);
			FillToothChart(true);
		}

		private void butColorOther_Click(object sender,EventArgs e) {
			ColorDialog colorDialog=new ColorDialog();
			colorDialog.Color=butColorOther.BackColor;
			if(colorDialog.ShowDialog()!=DialogResult.OK) {
				return;
			}
			panelDrawColor.BackColor=colorDialog.Color;
			_toothChartRelay.ColorDrawing=panelDrawColor.BackColor;
		}

		private void butDeleteText_Click(object sender,EventArgs e) {
			using ApiSaveScope apiSaveScope=SavesOfChart();//READS-CHART
			if(listBoxText.SelectedIndex==-1){
				MsgBox.Show(this,"Please select an item above, first.");
				return;
			}
			ClinicalL.TrySave(() => ToothInitials.Delete(listBoxText.GetSelected<ToothInitial>()));//refused, the chart shows what is stored
			RefreshMarks(EnumPdTable.ToothInitial);
			FillToothChart(true);
		}

		private void listBoxText_DoubleClick(object sender,EventArgs e) {
			using ApiSaveScope apiSaveScope=SavesOfChart();//READS-CHART
			if(listBoxText.SelectedIndex==-1){
				return;
			}
			ToothInitial toothInitial=listBoxText.GetSelected<ToothInitial>();
			InputBox inputBox=new InputBox("Text",toothInitial.GetTextString());
			inputBox.ShowDialog();
			if(inputBox.IsDialogCancel){
				return;
			}
			ToothInitial toothInitialOld=toothInitial.Copy();
			toothInitial.SetText(toothInitial.GetTextPoint(),inputBox.StringResult);
			ClinicalL.TrySave(() => ToothInitials.Update(toothInitial,toothInitialOld),toothInitial,toothInitialOld);
			RefreshMarks(EnumPdTable.ToothInitial);
			FillToothChart(true);
		}

		private void panelBlack_Click(object sender,EventArgs e) {
			panelDrawColor.BackColor=Color.Black;
			_toothChartRelay.ColorDrawing=Color.Black;
		}

		private void panelCdark_Click(object sender,EventArgs e) {
			panelDrawColor.BackColor=panelCdark.BackColor;
			_toothChartRelay.ColorDrawing=panelDrawColor.BackColor;
			_toothChartRelay.ColorDrawing=panelDrawColor.BackColor;
		}

		private void panelClight_Click(object sender,EventArgs e) {
			panelDrawColor.BackColor=panelClight.BackColor;
		}		
		
		private void panelDrawColor_DoubleClick(object sender,EventArgs e) {
			//do nothing
		}

		private void panelECdark_Click(object sender,EventArgs e) {
			panelDrawColor.BackColor=panelECdark.BackColor;
			_toothChartRelay.ColorDrawing=panelDrawColor.BackColor;
		}

		private void panelEClight_Click(object sender,EventArgs e) {
			panelDrawColor.BackColor=panelEClight.BackColor;
			_toothChartRelay.ColorDrawing=panelDrawColor.BackColor;
		}

		private void panelEOdark_Click(object sender,EventArgs e) {
			panelDrawColor.BackColor=panelEOdark.BackColor;
			_toothChartRelay.ColorDrawing=panelDrawColor.BackColor;
		}

		private void panelEOlight_Click(object sender,EventArgs e) {
			panelDrawColor.BackColor=panelEOlight.BackColor;
			_toothChartRelay.ColorDrawing=panelDrawColor.BackColor;
		}

		private void panelRdark_Click(object sender,EventArgs e) {
			panelDrawColor.BackColor=panelRdark.BackColor;
			_toothChartRelay.ColorDrawing=panelDrawColor.BackColor;
		}

		private void panelRlight_Click(object sender,EventArgs e) {
			panelDrawColor.BackColor=panelRlight.BackColor;
			_toothChartRelay.ColorDrawing=panelDrawColor.BackColor;
		}

		private void panelTPdark_Click(object sender,EventArgs e) {
			panelDrawColor.BackColor=panelTPdark.BackColor;
			_toothChartRelay.ColorDrawing=panelDrawColor.BackColor;
		}

		private void panelTPlight_Click(object sender,EventArgs e) {
			panelDrawColor.BackColor=panelTPlight.BackColor;
			_toothChartRelay.ColorDrawing=panelDrawColor.BackColor;
		}

		private void radioColorChanger_Click(object sender,EventArgs e) {
			_toothChartRelay.CursorTool=CursorTool.ColorChanger;
		}

		private void radioEraser_Click(object sender,EventArgs e) {
			_toothChartRelay.CursorTool=CursorTool.Eraser;
		}

		private void radioMoveText_Click(object sender,EventArgs e) {
			_toothChartRelay.CursorTool=CursorTool.MoveText;
		}

		private void radioPen_Click(object sender,EventArgs e) {
			_toothChartRelay.CursorTool=CursorTool.Pen;
		}

		private void radioPointer_Click(object sender,EventArgs e) {
			_toothChartRelay.CursorTool=CursorTool.Pointer;
		}
		#endregion Methods - Event Handlers - Tab Draw

		#region Methods - Event Handlers - Text Fields
		private void textTreatmentNotes_TextChanged(object sender,EventArgs e) {
			IsTreatmentNoteChanged=true;
		}

		private void textTreatmentNotes_Leave(object sender,EventArgs e) {
			using ApiSaveScope apiSaveScope=SavesOfChart();//READS-CHART
			UpdateTreatmentNote();
		}

		private void textTreatmentNotes_MouseLeave(object sender,EventArgs e) {
			UpdateTreatmentNote(EnumNoteSave.Unasked);
		}
		#endregion Methods - Event Handlers - Text Fields

		#region Methods - Event Handlers - Toolbars
		private void ToolBarMain_ButtonClick(object sender,ODToolBarButtonClickEventArgs e) {
			using ApiSaveScope apiSaveScope=SavesOfChart();//READS-CHART
			if(e.Button.Tag.GetType()!=typeof(string)) {
				if(e.Button.Tag.GetType()==typeof(Program)) {
					WpfControls.ProgramL.Execute(((Program)e.Button.Tag).ProgramNum,Pd.Patient?.PatNum??0,GetPatientWhole,
						ProgramLinkSelectedProcs.FromProgNotesRows(gridProg.SelectedIndices.Select(x => gridProg.ListGridRows[x].Tag as DataRow)));
				}
				return;
			}
			if(e.Button.Tag.ToString()=="CrmCommunication") {
				if(Pd.Patient!=null) {
					ActionOpenCrmCommunication?.Invoke(Pd.Patient.PatNum);
				}
				return;
			}
			//standard predefined button
			switch(e.Button.Tag.ToString()) {
				case "Print":
					Tool_Print_Click();
					break;
				case "Rx":
					Tool_Rx_Click();
					break;
				case "eRx":
					Tool_eRx_Click();
					break;
				case "LabCase":
					Tool_LabCase_Click();
					break;
				case "Perio":
					Tool_Perio_Click();
					break;
				case "Ortho":
					Tool_Ortho_Click();
					break;
				case "Anesthesia":
					Tool_Anesthesia_Click();
					break;
				case "CCD":
					Tool_CCD_Click();
					break;
				case "Consent":
					Tool_Consent_Click(e.Button);
					break;
				case "Commlog"://only for eCW
					Tool_Commlog_Click();
					break;
				case "ToothChart":
					Tool_ToothChart_Click(e.Button);
					break;
				case "ExamSheet":
					Tool_ExamSheet_Click();
					break;
				case "EHR":
					Tool_EHR_Click(false);
					break;
				case "HL7":
					Tool_HL7_Click();
					break;
				case "MedLab":
					Tool_MedLab_Click();
					break;
				case "Layout":
					Tool_Layout_Click();
					break;
			}
		}
		#endregion Methods - Event Handlers - Toolbars

		#region Methods - Event Handlers - toothChart
		private void toothChart_SegmentDrawn(object sender,ToothChartDrawEventArgs e) {
			using ApiSaveScope apiSaveScope=SavesOfChart();//READS-CHART
			string stringSegment=e.DrawingSegement;
			if(radioPen.Checked) {
				ToothInitial toothInitial=new ToothInitial();
				toothInitial.DrawingSegment=stringSegment;
				toothInitial.InitialType=ToothInitialType.Drawing;
				toothInitial.PatNum=Pd.PatNum;
				toothInitial.ColorDraw=panelDrawColor.BackColor;
				ClinicalL.TrySave(() => ToothInitials.Insert(toothInitial));//refused, the chart shows what is stored
				RefreshMarks(EnumPdTable.ToothInitial);
				FillToothChart(true);
				return;
			}
			if(radioMoveText.Checked){
				//shouldn't happen
				return;
			}
			if(radioEraser.Checked) {
				//for(int i=0;i<ToothInitialList.Count;i++) {
				for(int i=Pd.ListToothInitials.Count-1;i>=0;i--) {//go backwards
					if(Pd.ListToothInitials[i].InitialType!=ToothInitialType.Drawing) {
						continue;
					}
					if(Pd.ListToothInitials[i].DrawingSegment!=stringSegment) {
						continue;
					}
					if(!ClinicalL.TrySave(() => ToothInitials.Delete(Pd.ListToothInitials[i]))) {
						FillToothChart(true);//it is still there
						return;
					}
					Pd.ListToothInitials.RemoveAt(i);
					//no need to refresh since that's handled by the toothchart.
				}
				return;
			}
			if(!radioColorChanger.Checked) {
				return;
			}
			for(int i=0;i<Pd.ListToothInitials.Count;i++) {
				if(Pd.ListToothInitials[i].InitialType!=ToothInitialType.Drawing) {
					continue;
				}
				if(Pd.ListToothInitials[i].DrawingSegment!=stringSegment) {
					continue;
				}
				ToothInitial toothInitialOld=Pd.ListToothInitials[i].Copy();
				Pd.ListToothInitials[i].ColorDraw=panelDrawColor.BackColor;
				ClinicalL.TrySave(() => ToothInitials.Update(Pd.ListToothInitials[i],toothInitialOld),Pd.ListToothInitials[i],toothInitialOld);
				FillToothChart(true);//this annoyingly changes the cursor to pointer, but there is not a simple solution because the cursors are embedded in the chart.
			}
		}

		private void toothChart_ToothSelectionsChanged(object sender) {
			if(checkShowTeeth.Checked) {
				FillProgNotes(true,false);
			}
			FillMovementsAndHidden();
			Observations_ToothClicked();//SCRIBE-2b
		}

		///<summary>A free-text label was dragged to a new place (CursorTool.MoveText; the WPF chart raises it from TC-5): the label gets the new
		///point, clamped and rounded by the relay, and is saved; then the chart is refilled.</summary>
		private void toothChartRelay_TextMoved(object sender,ToothChartTextMovedEventArgs e) {
			using ApiSaveScope apiSaveScope=SavesOfChart();//READS-CHART
			if(IsPatientNull()) {
				return;
			}
			ToothInitial toothInitial=Pd.ListToothInitials.Find(x => x.ToothInitialNum==e.ToothInitialNum && x.InitialType==ToothInitialType.Text);
			if(toothInitial==null) {
				return;
			}
			ToothInitial toothInitialOld=toothInitial.Copy();
			ToothChartRelay.MoveTextLabel(toothInitial,e.Location);
			ClinicalL.TrySave(() => ToothInitials.Update(toothInitial,toothInitialOld),toothInitial,toothInitialOld);
			FillToothChart(retainSelection:true);
		}

		///<summary>Change Color was pressed on a free-text label (CursorTool.ColorChanger; the WPF chart raises it from TC-5, as Open Dental's Change
		///Color recolours "an existing drawing or text"): the label gets the Draw tab's colour and is saved; then the chart is refilled.</summary>
		private void toothChartRelay_TextColorChanged(object sender,ToothChartTextColorChangedEventArgs e) {
			using ApiSaveScope apiSaveScope=SavesOfChart();//READS-CHART
			if(IsPatientNull()) {
				return;
			}
			ToothInitial toothInitial=Pd.ListToothInitials.Find(x => x.ToothInitialNum==e.ToothInitialNum && x.InitialType==ToothInitialType.Text);
			if(toothInitial==null) {
				return;
			}
			ToothInitial toothInitialOld=toothInitial.Copy();
			toothInitial.ColorDraw=panelDrawColor.BackColor;
			ClinicalL.TrySave(() => ToothInitials.Update(toothInitial,toothInitialOld),toothInitial,toothInitialOld);
			FillToothChart(retainSelection:true);
		}

		private void trackToothProcDates_ValueChanged(object sender,EventArgs e) {
			if(!_isPlayMoving) {
				Play_Stop();//a hand on the slider
			}
			textToothProcDate.Text=_listDateTimesProcedures[trackToothProcDates.Value].ToShortDateString();
			FillToothChart(true,_listDateTimesProcedures[trackToothProcDates.Value]);
		}
		#endregion Methods - Event Handlers - toothChart

		#region Methods - Public
		public void FillProgNotes(bool retainToothSelection=false,bool isRefreshData=true,bool isSearch=false,bool isForceFirstPage=false,
			bool hasPageNav=true)
		{
			//FB-4g: the open note closed, the list filled and the note opened again, drawn once
			Drawing_Pause();
			try {
				NoteRow_BeforeFill();//FB-2a: an open note closes with its draft kept
				_isFillingProgNotes=true;
				FillProgNotesInternal(retainToothSelection || _isRedrawLight,isRefreshData && !_isDrawingAnswer,isSearch,isForceFirstPage,hasPageNav);
				_isFillingProgNotes=false;
				NoteRow_AfterFill();//FB-2a: and opens again on its row
			}
			finally {
				Drawing_Resume();
			}
			if(isRefreshData) {
				ChartLook();//READS-CHART: another box or view can be another question; from the database it was read
			}
		}

		///<summary>The boxes as the chart view has them, or as they are without any view, unless the user changed one since.</summary>
		private void SetBoxesOfChartView(bool hasChartViews) {
			if(chartCustViewChanged) {
				return;
			}
			if(!hasChartViews) {
				checkSheets.Checked=true;
				checkTasks.Checked=true;
				checkEmail.Checked=true;
				checkCommFamily.Checked=true;
				if(PrefC.GetBool(PrefName.ShowFeatureSuperfamilies)) {
					checkCommSuperFamily.Checked=true;
				}
				checkAppt.Checked=true;
				checkLabCase.Checked=true;
				checkRx.Checked=true;
				checkComm.Checked=true;
				checkShowTP.Checked=true;
				checkShowC.Checked=true;
				checkShowE.Checked=true;
				checkShowR.Checked=true;
				checkShowCn.Checked=true;
				checkNotes.Checked=true;
				checkShowTeeth.Checked=false;
				checkAudit.Checked=false;
				textShowDateRange.Text=Lan.g(this,"All Dates");
				return;
			}
			_chartViewDisplay??=ChartViews.GetFirst();
			checkSheets.Checked=(_chartViewDisplay.ObjectTypes & ChartViewObjs.Sheets)==ChartViewObjs.Sheets;
			checkTasks.Checked=(_chartViewDisplay.ObjectTypes & ChartViewObjs.Tasks)==ChartViewObjs.Tasks;
			checkEmail.Checked=(_chartViewDisplay.ObjectTypes & ChartViewObjs.Email)==ChartViewObjs.Email;
			checkCommFamily.Checked=(_chartViewDisplay.ObjectTypes & ChartViewObjs.CommLogFamily)==ChartViewObjs.CommLogFamily;
			if(PrefC.GetBool(PrefName.ShowFeatureSuperfamilies)) {
				checkCommSuperFamily.Checked=(_chartViewDisplay.ObjectTypes & ChartViewObjs.CommLogSuperFamily)==ChartViewObjs.CommLogSuperFamily;
			}
			checkAppt.Checked=(_chartViewDisplay.ObjectTypes & ChartViewObjs.Appointments)==ChartViewObjs.Appointments;
			checkLabCase.Checked=(_chartViewDisplay.ObjectTypes & ChartViewObjs.LabCases)==ChartViewObjs.LabCases;
			checkRx.Checked=(_chartViewDisplay.ObjectTypes & ChartViewObjs.Rx)==ChartViewObjs.Rx;
			checkComm.Checked=(_chartViewDisplay.ObjectTypes & ChartViewObjs.CommLog)==ChartViewObjs.CommLog;
			checkShowTP.Checked=(_chartViewDisplay.ProcStatuses & ChartViewProcStat.TP)==ChartViewProcStat.TP;
			checkShowC.Checked=(_chartViewDisplay.ProcStatuses & ChartViewProcStat.C)==ChartViewProcStat.C;
			checkShowE.Checked=(_chartViewDisplay.ProcStatuses & ChartViewProcStat.EC)==ChartViewProcStat.EC;
			checkShowR.Checked=(_chartViewDisplay.ProcStatuses & ChartViewProcStat.R)==ChartViewProcStat.R;
			checkShowCn.Checked=(_chartViewDisplay.ProcStatuses & ChartViewProcStat.Cn)==ChartViewProcStat.Cn;
			checkShowTeeth.Checked=_chartViewDisplay.SelectedTeethOnly;
			checkNotes.Checked=_chartViewDisplay.ShowProcNotes;
			checkAudit.Checked=_chartViewDisplay.IsAudit;
			checkTPChart.Checked=_chartViewDisplay.IsTpCharting;
			SetDateRange();
			FillDateRange();
		}

		///<summary>Do not call this method. Call FillProgNotes instead.</summary>
		public void FillProgNotesInternal(bool retainToothSelection=false,bool isRefreshData=true,bool isSearch=false,bool isForceFirstPage=false,
			bool hasPageNav=true)
		{
			Plugins.HookAddCode(this,"ContrChart.FillProgNotes_begin");
			//Make a reference to all of the tags (custom DataRow) that are currently selected within gridProg for reselecting.
			List<DataRow> listDataRowsSelected=gridProg.SelectedTags<DataRow>();
			gridProg.BeginUpdate();
			gridProg.Columns.Clear();
			GridColumn col;
			List<DisplayField> listDisplayFields;
			//DisplayFields.RefreshCache();
			if(gridChartViews.ListGridRows.Count==0) {//No chart views, Use default values.
				listDisplayFields=DisplayFields.GetDefaultList(DisplayFieldCategory.None);
			}
			else {
				if(_chartViewDisplay==null) {
					_chartViewDisplay=ChartViews.GetFirst();
				}
				listDisplayFields=DisplayFields.GetForChartView(_chartViewDisplay.ChartViewNum);
				if(!chartCustViewChanged) {
					gridChartViews.SetSelected(_chartViewDisplay.ItemOrder,true);
				}
				else {
					gridChartViews.SetAll(false);
				}
			}
			SetBoxesOfChartView(gridChartViews.ListGridRows.Count>0);
			gridProg.Title=GetProgNotesTitle();
			bool showSelectedTeeth=checkShowTeeth.Checked;
			if(Clinics.IsMedicalPracticeOrClinic(Clinics.ClinicNum)) {
				checkShowTeeth.Checked=false;
			}
			if(IsReadThroughApi) {
				if(isRefreshData) {
					ChartMakeRows();//READS-CHART: of the rows that are here
				}
			}
			else if(_isModuleSelected && isRefreshData) {
				Pd.TableProgNotes=ChartModules.GetProgNotes(Pd.PatNum,checkAudit.Checked,GetChartModuleComponents());
				Pd.TablePlannedAppts=ChartModules.GetPlannedApt(Pd.PatNum);
			}
			if(checkTreatPlans.Checked) {
				checkShowTP.Enabled=false;
				checkShowC.Enabled=false;
				checkShowE.Enabled=false;
				checkShowR.Enabled=false;
				checkShowCn.Enabled=false;
				checkNotes.Enabled=false;
			}
			else {
				checkShowTP.Enabled=true;
				checkShowC.Enabled=true;
				checkShowE.Enabled=true;
				checkShowR.Enabled=true;
				checkShowCn.Enabled=true;
				checkNotes.Enabled=true;
			}
			for(int i=0;i<listDisplayFields.Count;i++) {
				if(listDisplayFields[i].Description=="") {
					col=new GridColumn(listDisplayFields[i].InternalName,listDisplayFields[i].ColumnWidth);
				}
				else {
					col=new GridColumn(listDisplayFields[i].Description,listDisplayFields[i].ColumnWidth);
				}
				if(listDisplayFields[i].InternalName=="Signed") {
					col.ColWidth=NoteRow_GetSignedColumnWidth(col.ColWidth);//FB-2a: "Unsigned" is never cut
				}
				if(listDisplayFields[i].InternalName=="Th") {
					col.SortingStrategy=GridSortingStrategy.ToothNumberParse;
				}
				if(listDisplayFields[i].InternalName=="Date") {
					col.SortingStrategy=GridSortingStrategy.DateParse;
				}
				if(listDisplayFields[i].InternalName=="Amount") {
					col.SortingStrategy=GridSortingStrategy.AmountParse;
					col.TextAlign=HorizontalAlignment.Right;
				}
				if(listDisplayFields[i].InternalName=="Proc Code"
					|| listDisplayFields[i].InternalName=="User"
					|| listDisplayFields[i].InternalName=="Signed"
					|| listDisplayFields[i].InternalName=="Locked"
					|| listDisplayFields[i].InternalName=="HL7 Sent")
				{
					col.TextAlign=HorizontalAlignment.Center;
				}
				gridProg.Columns.Add(col);
			}
			if(gridProg.Columns.Count<3) {//0 wouldn't be possible.
				gridProg.NoteSpanStart=0;
			}
			else {
				gridProg.NoteSpanStart=2;
			}
			//FB-4k: a note runs to the list's last column (Open Dental stopped it at the eighth, Amount, leaving the rest of the row empty)
			gridProg.NoteSpanStop=gridProg.Columns.Count-1;
			gridProg.ListGridRows.Clear();//Needed even when paging handles rows for us due to the change in columns and EndUpdate() logic.
			gridProg.EndUpdate();
			//Type type;
			if(IsPatientNull()) {
				FillToothChart(false);//?
				if(GetIsTPChartingAvailable()) {
					FillListPriorities();//Mimics old ChartLayoutHelper logic
				}
				ToggleCheckTreatPlans();//Mimics old ChartLayoutHelper logic
				FillTreatPlans();
				FillTpProcs();
				return;
			}
			FillOrthoDateIfNeeded(forceRefresh:true);
			DataTable table=new DataTable();
			if(isSearch && _listDataRowsSearchResults != null) {
				table=Pd.TableProgNotes.Clone();
				for(int i=0;i<_listDataRowsSearchResults.Count;i++) {
					table.Rows.Add(_listDataRowsSearchResults[i].ItemArray);
				}
			}
			else {
				table=Pd.TableProgNotes;
				if(textSearch.Text!="") {
					textSearch.Text="";
				}
			}
			if((isRefreshData && !IsReadThroughApi) || Pd.ListProcGroupItems==null) {
				if(_isModuleSelected) {
					Pd.ListProcGroupItems=ProcGroupItems.GetPatientData(Pd.PatNum);
				}
				else {
					Pd.ListProcGroupItems=new List<ProcGroupItem>();
				}
			}
			_listDataRowsProcsForGraphical=new List<DataRow>();
			List<long> listProcNums=new List<long>();//a list of all procNums of procs that will be visible
			if(checkShowTeeth.Checked) {
				//we will want to see groupnotes that are attached to any procs that should be visible.
				for(int i=0;i<table.Rows.Count;i++) {
					string procNumStr=table.Rows[i]["ProcNum"].ToString();
					if(procNumStr=="0") {//if this is not a procedure
						continue;
					}
					if(table.Rows[i]["ProcCode"].ToString()==ProcedureCodes.GroupProcCode) {
						continue;//skip procgroups
					}
					if(ShouldDisplayProc(table.Rows[i])) {
						listProcNums.Add(PIn.Long(procNumStr));//remember that procnum
					}
				}
			}
			bool isSamePat=false;
			if(_isModuleSelected) {
				if(gridProg.Tag!=null && ((long)gridProg.Tag)==Pd.PatNum) {
					isSamePat=true;
				}
				gridProg.Tag=Pd.PatNum;
			}
			List<int> listSelectedIndicies;
			//Filter out any DataRows that should not be displayed to the user.
			List<DataRow> listDataRows=table.Select()
				.Where(x => DoesGridProgRowPassFilter(x,Pd.ListProcGroupItems,listProcNums))
				.ToList();
			//FB-4a 2.4 (docs/specs/fb4-revisions.md): each group note's procedures right above it
			listDataRows=ProgNotesGroupOrder.PutProceduresAboveGroupNotes(listDataRows,
				x => ChartModules.GetRowType(x,out long procNum)==ProgNotesRowType.Proc ? procNum : 0,
				x => x["ProcCode"].ToString()==ProcedureCodes.GroupProcCode && ChartModules.GetRowType(x,out long _)==ProgNotesRowType.Proc,
				Pd.ListProcGroupItems??new List<ProcGroupItem>());
			if(isSamePat && listDataRowsSelected.Count==0 && !isForceFirstPage) {//Same patient without previously selected rows.
				listSelectedIndicies=new List<int>();//By passing in an empty list gridProg paging system will attempt to select the current page.
			}
			else if(isSamePat && listDataRowsSelected.Count>0 && !isForceFirstPage) {
				ODDataRowComparer comparer=new ODDataRowComparer();
				//Compare the current tag of every row in our grid to the previously selected rows.
				listSelectedIndicies=listDataRowsSelected.Select(x =>
					listDataRows.FindIndex(y => comparer.Equals(y,x))
				).ToList();
				//Remove any rows that were not found so that we either select a known row or try our best to preserve the current page.
				listSelectedIndicies.RemoveAll(x => x<0);
			}
			else {//New patient selected or same patient and forcing to go to first page, do not maintain page or selection.
				listSelectedIndicies=null;//null list will result in gridProd paging to go to first page.
			}
			Func<object,GridRow> funcConstructGridRow= dataRow => GridProgRowConstruction(dataRow as DataRow,listDisplayFields);
			gridProg.FuncConstructGridRow=funcConstructGridRow;
			//gridProg.FuncConstructGridRow=((t) => GridProgRowConstruction((t as DataRow),listDisplayFields));
			gridProgPageNav.Enabled=hasPageNav;//If disabled fill the entire grid with all gridRows and sort by the column header.
			if(hasPageNav) {
				gridProg.MaxPageRows=_maxPageRowsDefaultGridProg;
			}
			else {
				gridProg.MaxPageRows=listDataRows.Count;
			}
			gridProg.SetPagingData(listDataRows,listSelectedIndicies);
			if(GetIsTPChartingAvailable()) {
				FillListPriorities();//Mimics old ChartLayoutHelper logic
			}
			ToggleCheckTreatPlans();//Mimics old ChartLayoutHelper logic
			List<long> listTreatPlanNums=new List<long>();
			if(_isModuleSelected && gridTreatPlans.SelectedIndices.Length>0) {
				listTreatPlanNums=gridTreatPlans.SelectedIndices
					.Where(x => _listTreatPlans[x].PatNum==Pd.PatNum)//must check PatNum because _listTreatPlans might be from previous patient
					.Select(x => _listTreatPlans[x].TreatPlanNum).ToList();
			}
			FillTreatPlans();
			for(int i=0;i<gridTreatPlans.ListGridRows.Count && listTreatPlanNums.Count>0;i++) {
				gridTreatPlans.SetSelected(i,listTreatPlanNums.Contains(_listTreatPlans[i].TreatPlanNum));
			}
			if(gridTreatPlans.GetSelectedIndex()>-1) {
				gridTreatPlans.ScrollToIndex(gridTreatPlans.GetSelectedIndex());
			}
			FillTpProcs();
			//create a copy of the original _procList for filling the tooth chart with all procs. Deep copy of filtered list required.
			List<string> listProcNumStrs=_listDataRowsProcsForGraphical.Select(x => x["ProcNum"].ToString()).ToList();
			_listDataRowsProcsOrig=Pd.TableProgNotes.Copy().Select().Where(x => listProcNumStrs.Contains(x["ProcNum"].ToString())).ToList();
			FillTrackSlider();
			FillToothChart(retainToothSelection);
			checkShowTeeth.Checked=showSelectedTeeth;
		}

		public void FillPtInfo(bool isRefreshData=true) {
			if(Plugins.HookMethod(this,"ContrChart.FillPtInfo",Pd.Patient)) {
				return;
			}
			if(IsReadThroughApi && isRefreshData) {//READS-CHART: drawn from what is here; what changed comes by itself
				isRefreshData=false;
				ChartLook();
			}
			bool isTreatmentNoteKept=TreatmentNote_IsKept();
			if((!_isRedrawLight && !isTreatmentNoteKept) || IsPatientNull()) {
				textTreatmentNotes.Text="";
			}
			if(IsPatientNull()) {
				_treatmentNoteShown=null;
				gridPtInfo.BeginUpdate();
				gridPtInfo.ListGridRows.Clear();
				gridPtInfo.Columns.Clear();
				Plugins.HookAddCode(this, "ContrChart.FillPtInfo_BeforeEndUpdate", Pd.Patient);
				gridPtInfo.EndUpdate();
				IsTreatmentNoteChanged=false;
				return;
			}
			else if(isTreatmentNoteKept) {
				textTreatmentNotes.Enabled=true;
				if(!IsTreatmentNoteChanged) {//its save is under way, and what is drawn can be from before it
					Pd.PatientNote.Treatment=textTreatmentNotes.Text;
				}
			}
			else if(_isRedrawLight) {
				ChartKeepTreatmentNote();
			}
			else {
				_treatmentNoteShown=new TreatmentNoteShown(Pd.PatientNote);
				textTreatmentNotes.Text=Pd.PatientNote.Treatment;
				textTreatmentNotes.Enabled=true;
				textTreatmentNotes.Select(textTreatmentNotes.Text.Length+2,1);
				textTreatmentNotes.ScrollToCaret();
				IsTreatmentNoteChanged=false;
			}
			gridPtInfo.BeginUpdate();
			gridPtInfo.Columns.Clear();
			GridColumn col=new GridColumn("",100);//Lan.g("TableChartPtInfo",""),);
			gridPtInfo.Columns.Add(col);
			col=new GridColumn("",50){ IsWidthDynamic=true };//HScrollVisible is false, dynamic col width.
			gridPtInfo.Columns.Add(col);
			gridPtInfo.ListGridRows.Clear();
			GridCell cell;
			GridRow row;
			List<Def> listDefsMiscColors=Defs.GetDefsForCategory(DefCat.MiscColors);
			List<Def> listDefsMiscColorsShort=Defs.GetDefsForCategory(DefCat.MiscColors,true);//Preserving old behavior.
			List<DisplayField> listDisplayFields=DisplayFields.GetForCategory(DisplayFieldCategory.ChartPatientInformation);
			DisplayField displayField;
			for(int f=0;f<listDisplayFields.Count;f++) {
				displayField=listDisplayFields[f];
				row=new GridRow();
				//within a case statement, the row may be re-instantiated if needed, effectively removing the first cell added here:
				if(displayField.Description=="") {
					row.Cells.Add(displayField.InternalName);
				}
				else {
					row.Cells.Add(displayField.Description);
				}
				int ordinal=0;
				switch(displayField.InternalName) {
					#region ABC0
					case "ABC0":
						row.Cells.Add(Pd.Patient.CreditType);
						break;
					#endregion ABC0
					#region Admit Date
					case "Admit Date":
						if(PrefC.GetBool(PrefName.EasyHideHospitals)) { //true is hidden
							continue;
						}
						if(Pd.Patient.AdmitDate.Year<1880) {
							row.Cells.Add("");
							row.Tag=null;
							break;
						}
						row.Cells.Add(Pd.Patient.AdmitDate.ToShortDateString());
						row.Tag=null;
						break;
					#endregion Admit Date
					#region Age
					case "Age":
						row.Cells.Add(IsReadThroughApi ? _chartModuleData.GetAgeText() : PatientLogic.DateToAgeString(Pd.Patient.Birthdate,Pd.Patient.DateTimeDeceased));
						break;
					#endregion Age
					#region Allergies
					case "Allergies":
						if(isRefreshData || Pd.ListAllergies==null) {
							Pd.ClearAndFill(EnumPdTable.Allergy);
						}
						List<Allergy> listAllergies=Pd.ListAllergies.FindAll(x=>x.StatusIsActive);
						row=new GridRow();
						cell=new GridCell();
						if(displayField.Description=="") {
							cell.Text=displayField.InternalName;
						}
						else {
							cell.Text=displayField.Description;
						}
						cell.Bold=YN.Yes;
						row.Cells.Add(cell);
						row.ColorBackG=listDefsMiscColors[(int)DefCatMiscColors.ChartModuleMedical].ItemColor;
						row.Tag="tabAllergies";
						if(listAllergies.Count>0) {
							row.Cells.Add("");
							gridPtInfo.ListGridRows.Add(row);
						}
						else {
							row.Cells.Add(Lan.g("TableChartPtInfo","none"));
						}
						for(int i=0;listAllergies.Count>i;i++) {
							row=new GridRow();
							//In the instance that an AllergyDef is somehow deleted/removed from the DB, create an AllergyDef - display only - based upon the selected 
							//number. Populate it with a description that tells the user that the Allergy is missing. 
							//The user can click on the allergy in FormMedical and remedy the issue on their own.
							cell=new GridCell((IsReadThroughApi ? _chartModuleData.GetAllergyName(listAllergies[i]) : AllergyDefs.GetOne(listAllergies[i].AllergyDefNum)?.Description)??"MISSING ALLERGY");
							cell.Bold=YN.Yes;
							cell.ColorText=Color.Red;
							row.Cells.Add(cell);
							row.Cells.Add(listAllergies[i].Reaction);
							row.ColorBackG=listDefsMiscColors[(int)DefCatMiscColors.ChartModuleMedical].ItemColor;
							row.Tag="tabAllergies";
							if(i==listAllergies.Count-1) {
								break;
							}
							gridPtInfo.ListGridRows.Add(row);
						}
						row=AddHealthWaiting(row,HealthWaitingKind.Allergies,"tabAllergies",listDefsMiscColors[(int)DefCatMiscColors.ChartModuleMedical].ItemColor);
						break;
					#endregion Allergies
					#region AskToArriveEarly
					case "AskToArriveEarly":
						if(Pd.Patient.AskToArriveEarly==0) {
							row.Cells.Add("");
							break;
						}
						row.Cells.Add(Pd.Patient.AskToArriveEarly.ToString()+" minute(s)");
						break;
					#endregion AskToArriveEarly
					#region Billing Type
					case "Billing Type":
						row.Cells.Add(Defs.GetName(DefCat.BillingTypes,Pd.Patient.BillingType));
						break;
					#endregion Billing Type
					#region Birthdate
					case "Birthdate":
						if(PrefC.GetBool(PrefName.PatientDOBMasked) || !Security.IsAuthorized(EnumPermType.PatientDOBView,true)) {
							row.Cells.Add(Pd.Patient.IsBirthdateTold ? Patients.DOBFormatHelper(Pd.Patient.Birthdate,true) : Patients.GetBirthdateMask());
							row.Tag="DOB";//Used later to tell if we're right clicking on the DOB row
							break;
						}
						row.Cells.Add(Patients.DOBFormatHelper(Pd.Patient.Birthdate,false));
						break;
					#endregion Birthdate
					#region Broken Appts
					case "Broken Appts":
						row.Tag="Broken Appts";
						if(IsReadThroughApi) {
							row.Cells.Add(_chartModuleData.CountBroken.ToString());
							break;
						}
						int count=0;
						if(ProcedureCodes.IsValidCode("D9986")) {
							Pd.FillIfNeeded(EnumPdTable.Procedure);//without deleted ones, and whatever the progress notes show
							count=Pd.ListProcedures.Count(x => ProcedureCodes.GetStringProcCode(x.CodeNum,doThrowIfMissing:false)=="D9986");//the code of an old procedure can be gone
							row.Cells.Add(count.ToString());
							break;
						}
						count=Adjustments.GetAdjustForPatByType(Pd.PatNum,PrefC.GetLong(PrefName.BrokenAppointmentAdjustmentType)).Count;
						row.Cells.Add(count.ToString());
						break;
					#endregion Broken Appts
					#region City
					case "City":
						row.Cells.Add(Pd.Patient.City);
						break;
					#endregion City
					#region Date First Visit
					case "Date First Visit":
						if(Pd.Patient.DateFirstVisit.Year<1880) {
							row.Cells.Add("??");
							row.Tag=null;
							break;
						}
						if(Pd.Patient.DateFirstVisit==DateTime.Today) {
							row.Cells.Add(Lan.g("TableChartPtInfo","NEW PAT"));
							row.Tag=null;
							break;
						}
						row.Cells.Add(Pd.Patient.DateFirstVisit.ToShortDateString());
						row.Tag=null;
						break;
					#endregion Date First Visit
					#region Discharge Date
					case "Discharge Date":
						if(PrefC.GetBool(PrefName.EasyHideHospitals)) { //true is hidden
							continue;
						}
						DateTime dateDischarge=IsReadThroughApi ? _chartModuleData.DateDischarge : (EhrPatients.GetOne(Pd.PatNum)??EhrPatients.Refresh(Pd.PatNum)).DischargeDate;
						if(dateDischarge.Year<1880) {
							row.Cells.Add("");
							row.Tag=null;
							break;
						}
						row.Cells.Add(dateDischarge.ToShortDateString());
						row.Tag=null;
						break;
					#endregion Discharge Date
					#region Gender
					case DisplayFields26_1.ChartPatientInfoGender://26.1. Tag stays null, so a double click opens Edit Patient Information.
						row.Cells.Add(PatientGenderDisplay.GetText(Pd.Patient.Gender));
						break;
					#endregion Gender
					#region Med Urgent
					case "Med Urgent":
						row.Cells[0].Bold=YN.Yes;//25.2: bold label, like the Medications, Allergies and Problems rows.
						cell=new GridCell();
						cell.Text=Pd.Patient.MedUrgNote;
						cell.ColorText=Color.Red;
						cell.Bold=YN.Yes;
						row.Cells.Add(cell);
						row.ColorBackG=listDefsMiscColors[(int)DefCatMiscColors.ChartModuleMedical].ItemColor;
						row.Tag="tabMedical";
						break;
					#endregion Med Urgent
					#region Medical Summary
					case "Medical Summary":
						row.Cells[0].Bold=YN.Yes;//25.2: bold label.
						row.Cells.Add(Pd.PatientNote.Medical);
						row.ColorBackG=listDefsMiscColors[(int)DefCatMiscColors.ChartModuleMedical].ItemColor;
						row.Tag="tabMedical";
						break;
					#endregion Medical Summary
					#region Medications
					case "Medications":
						if(isRefreshData || Pd.ListMedicationPats==null) {
							Pd.ClearAndFill(EnumPdTable.MedicationPat);
						}
						List<MedicationPat> listMedicationPats=Pd.ListMedicationPats.FindAll(x=>x.DateStop.Year<1880 || x.DateStop.Date>=DateTime.Today);;
						row=new GridRow();
						cell=new GridCell();
						if(displayField.Description=="") {
							cell.Text=displayField.InternalName;
						}
						else {
							cell.Text=displayField.Description;
						}
						cell.Bold=YN.Yes;
						row.Cells.Add(cell);
						row.ColorBackG=listDefsMiscColors[(int)DefCatMiscColors.ChartModuleMedical].ItemColor;
						row.Tag="tabMedications";
						if(listMedicationPats.Count>0) {
							row.Cells.Add("");
							gridPtInfo.ListGridRows.Add(row);
						}
						else {
							row.Cells.Add(Lan.g("TableChartPtInfo","none"));
						}
						string text;
						Medication medication;
						for(int i=0;i<listMedicationPats.Count;i++) {
							row=new GridRow();
							if(listMedicationPats[i].MedicationNum==0) {//NewCrop medication order.
								row.Cells.Add(listMedicationPats[i].MedDescript);
							}
							else {
								medication=Medications.GetMedication(listMedicationPats[i].MedicationNum);
								if(medication==null) {
									text="UNKNOWN";
								}
								else {
									text=medication.MedName;
								}
								if(medication!=null && medication.MedicationNum!=medication.GenericNum) {
									medication=Medications.GetMedication(medication.GenericNum);
									if(medication!=null) {
										text+="("+medication.MedName+")";
									}
								}
								row.Cells.Add(text);
							}
							text=listMedicationPats[i].PatNote;
							string noteMedGeneric="";
							if(listMedicationPats[i].MedicationNum!=0) {
								medication=Medications.GetGeneric(listMedicationPats[i].MedicationNum);
								if(medication!=null) {
									noteMedGeneric=medication.Notes;
								}
							}
							if(noteMedGeneric!="") {
								text+="("+noteMedGeneric+")";
							}
							row.Cells.Add(text);
							row.ColorBackG=listDefsMiscColors[(int)DefCatMiscColors.ChartModuleMedical].ItemColor;
							row.Tag="tabMedications";
							if(i==listMedicationPats.Count-1) {
								break;
							}
							gridPtInfo.ListGridRows.Add(row);
						}
						row=AddHealthWaiting(row,HealthWaitingKind.Medications,"tabMedications",listDefsMiscColors[(int)DefCatMiscColors.ChartModuleMedical].ItemColor);
						break;
					#endregion Medications
					#region PatFields
					case "PatFields":
						if(isRefreshData){
							Pd.ClearAndFill(EnumPdTable.PatField);
						}
						PatFieldL.AddPatFieldsToGrid(gridPtInfo,Pd.ListPatFields,FieldLocations.Chart);
						break;
					#endregion PatFields
					#region Pat Restrictions
					case "Pat Restrictions":
						if(isRefreshData || Pd.ListPatRestrictions==null) {
							Pd.ClearAndFill(EnumPdTable.PatRestriction);
						}
						if(Pd.ListPatRestrictions.Count==0) {
							row.Cells.Add(Lan.g(this,"None"));//row added outside of switch statement
						}
						for(int i=0;i<Pd.ListPatRestrictions.Count;i++) {
							row=new GridRow();
							if(string.IsNullOrWhiteSpace(displayField.Description)) {
								row.Cells.Add(displayField.InternalName);
							}
							else {
								row.Cells.Add(displayField.Description);
							}
							row.Cells.Add(PatRestrictions.GetPatRestrictDesc(Pd.ListPatRestrictions[i].PatRestrictType));
							row.ColorBackG=listDefsMiscColorsShort[(int)DefCatMiscColors.FamilyModPatRestrict].ItemColor;//Patient Restrictions (hard coded in convertdatabase4)
							if(i==Pd.ListPatRestrictions.Count-1) {//last row added outside of switch statement
								break;
							}
							gridPtInfo.ListGridRows.Add(row);
						}
						break;
					#endregion Pat Restrictions
					#region Patient Portal
					case "Patient Portal":
						//Open Dental's hosted patient portal was removed. A display field left in the database is not shown.
						continue;
					#endregion Patient Portal
					#region Payor Types
					case "Payor Types":
						row.Tag="Payor Types";
						if(isRefreshData || Pd.ListPayorTypes==null) {
							Pd.ClearAndFill(EnumPdTable.PayorType);
						}
						List<PayorType> listPayorTypes=Pd.ListPayorTypes;
						string strPayorType="";
						if(listPayorTypes.Count>0){
							PayorType payorTypeRecent=listPayorTypes[listPayorTypes.Count-1];
							strPayorType=payorTypeRecent.SopCode+" - "+Sops.GetDescriptionFromCode(payorTypeRecent.SopCode);
						}
						row.Cells.Add(strPayorType);
						break;
					#endregion Payor Types
					#region Premedicate
					case "Premedicate":
						if(!Pd.Patient.Premed) {
							break;
						}
						row=new GridRow();
						row.Cells.Add("");
						cell=new GridCell();
						if(displayField.Description=="") {
							cell.Text=displayField.InternalName;
						}
						else {
							cell.Text=displayField.Description;
						}
						cell.ColorText=Color.Red;
						cell.Bold=YN.Yes;
						row.Cells.Add(cell);
						row.ColorBackG=listDefsMiscColors[(int)DefCatMiscColors.ChartModuleMedical].ItemColor;
						row.Tag="tabMedical";
						gridPtInfo.ListGridRows.Add(row);
						break;
					#endregion Premedicate
					#region Preferred Pronoun
					case "Preferred Pronoun":
						row.Cells.Add(Pd.PatientNote.Pronoun.ToString());
						break;
					#endregion Preferred Pronoun
					#region Pri Ins
					case "Pri Ins":
						string name;
						ordinal=PatPlans.GetOrdinal(PriSecMed.Primary,Pd.ListPatPlans,Pd.ListInsPlans,Pd.ListInsSubs);
						if(ordinal>0) {
							InsSub insSub=InsSubs.GetSub(PatPlans.GetInsSubNum(Pd.ListPatPlans,ordinal),Pd.ListInsSubs);
							name=GetCarrierNameShown(insSub.PlanNum);
							if(PatPlans.IsPending(Pd.ListPatPlans,ordinal)) {
								name+=Lan.g("TableChartPtInfo"," (pending)");
							}
							row.Cells.Add(name);
							row.Tag=null;
							break;
						}
						row.Cells.Add("");
						row.Tag=null;
						break;
					#endregion Pri Ins
					#region Problems
					case "Problems":
						if(isRefreshData || Pd.ListDiseases==null) {
							Pd.ClearAndFill(EnumPdTable.Disease);
						}
						List<Disease> listDiseases=Pd.ListDiseases.FindAll(x=>x.ProbStatus==ProblemStatus.Active);
						row=new GridRow();
						cell=new GridCell();
						if(displayField.Description=="") {
							cell.Text=displayField.InternalName;
						}
						else {
							cell.Text=displayField.Description;
						}
						cell.Bold=YN.Yes;
						row.Cells.Add(cell);
						row.ColorBackG=listDefsMiscColors[(int)DefCatMiscColors.ChartModuleMedical].ItemColor;
						row.Tag="tabProblems";
						if(listDiseases.Count>0) {
							row.Cells.Add("");
							gridPtInfo.ListGridRows.Add(row);
						}
						else {
							row.Cells.Add(Lan.g("TableChartPtInfo","none"));
						}
						//Add a new row for each med.
						for(int i=0;i<listDiseases.Count;i++) {
							row=new GridRow(); 
							if(listDiseases[i].DiseaseDefNum!=0) {
								cell=new GridCell(DiseaseDefs.GetName(listDiseases[i].DiseaseDefNum));
								cell.ColorText=Color.Red;
								cell.Bold=YN.Yes;
								row.Cells.Add(cell);
								row.Cells.Add(listDiseases[i].PatNote);
							}
							else {
								row.Cells.Add("");
								cell=new GridCell(DiseaseDefs.GetItem(listDiseases[i].DiseaseDefNum)?.DiseaseName??Lan.g(this,"INVALID PROBLEM"));
								cell.ColorText=Color.Red;
								cell.Bold=YN.Yes;
								row.Cells.Add(cell);
								//row.Cells.Add(DiseaseList[i].PatNote);//no place to show a pat note
							}
							row.ColorBackG=listDefsMiscColors[(int)DefCatMiscColors.ChartModuleMedical].ItemColor;
							row.Tag="tabProblems";
							if(i==listDiseases.Count-1) {
								break;
							}
							gridPtInfo.ListGridRows.Add(row);
						}
						row=AddHealthWaiting(row,HealthWaitingKind.Problems,"tabProblems",listDefsMiscColors[(int)DefCatMiscColors.ChartModuleMedical].ItemColor);
						break;
					#endregion Problems
					#region Prov. (Pri, Sec)
					case "Prov. (Pri, Sec)":
						string provText="";
						if(Pd.Patient.PriProv!=0) {
							provText+=Providers.GetAbbr(Pd.Patient.PriProv)+", ";
						}
						else {
							provText+=Lan.g("TableChartPtInfo","None")+", ";
						}
						if(Pd.Patient.SecProv != 0) {
							provText+=Providers.GetAbbr(Pd.Patient.SecProv);
						}
						else {
							provText+=Lan.g("TableChartPtInfo","None");
						}
						row.Cells.Add(provText);
						row.Tag = null;
						break;
					#endregion Prov. (Pri, Sec)
					#region Referred From
					case "Referred From":
						if(isRefreshData || Pd.ListRefAttaches==null) {
							Pd.ClearAndFill(EnumPdTable.RefAttach);
						}
						List<RefAttach> listRefAttaches=Pd.ListRefAttaches.DistinctBy(x => x.ReferralNum).ToList();
						string referral="";
						for(int i=0;i<listRefAttaches.Count;i++) {
							if(listRefAttaches[i].RefType==ReferralType.RefFrom) {
								referral=Referrals.GetNameLF(listRefAttaches[i].ReferralNum);
								break;
							}
						}
						if(referral=="") {
							referral="??";
						}
						row.Cells.Add(referral);
						row.Tag="Referral";
						break;
					#endregion Referred From
					#region Sec Ins
					case "Sec Ins":
						ordinal=PatPlans.GetOrdinal(PriSecMed.Secondary,Pd.ListPatPlans,Pd.ListInsPlans,Pd.ListInsSubs);
						if(ordinal>0) {
							InsSub insSub=InsSubs.GetSub(PatPlans.GetInsSubNum(Pd.ListPatPlans,ordinal),Pd.ListInsSubs);
							name=GetCarrierNameShown(insSub.PlanNum);
							if(PatPlans.IsPending(Pd.ListPatPlans,ordinal)) {
								name+=Lan.g("TableChartPtInfo"," (pending)");
							}
							row.Cells.Add(name);
							row.Tag=null;
							break;
						}
						row.Cells.Add("");
						row.Tag=null;
						break;
					#endregion Sec Ins
					#region Service Notes
					case "Service Notes":
						row.Cells.Add(Pd.PatientNote.Service);
						row.ColorBackG=listDefsMiscColors[(int)DefCatMiscColors.ChartModuleMedical].ItemColor;
						row.Tag="tabMedical";
						break;
					#endregion Service Notes
					#region Specialty
					case "Specialty":
						row.Cells.Add(IsReadThroughApi ? _chartModuleData.Specialty : Patients.GetPatientSpecialtyDef(Pd.PatNum)?.ItemName??"");
						row.Tag=null;
						break;
					#endregion Specialty
					#region Super Head
					case "Super Head":
						if(Pd.Patient.SuperFamily==0) {
							continue;//don't add empty row
						}
						Patient patientSuperHead=Pd.PatientSuperFamHead;
						if(!IsReadThroughApi && (patientSuperHead==null || patientSuperHead.PatNum!=Pd.Patient.SuperFamily)) {//Loaded by the guarantor's super family, which can differ.
							patientSuperHead=Patients.GetPat(Pd.Patient.SuperFamily);
						}
						row.Cells.Add((patientSuperHead==null ? Lan.g("TableChartPtInfo","Not found") : patientSuperHead.GetNameLF())+" ("+Pd.Patient.SuperFamily+")");
						break;
					#endregion Super Head
					#region Tobacco Use (Patient Smoking Status)
					case "Tobacco Use":
						if(!PrefC.GetBool(PrefName.ShowFeatureEhr)) {
							continue;
						}
						if(isRefreshData || Pd.ListEhrMeasureEvents==null) {
							Pd.ClearAndFill(EnumPdTable.EhrMeasureEvent);
							//LoadData.ListTobaccoStatuses=EhrMeasureEvents.RefreshByType(Pd.PatNum,EhrMeasureEventType.TobaccoUseAssessed);
						}
						List<EhrMeasureEvent> listEhrMeaureEventsTobaccoStatuses=Pd.ListEhrMeasureEvents
							.OrderByDescending(x => x.DateTEvent).Take(3).ToList();//only display the last three assessments at most
						row=new GridRow() { ColorBackG=listDefsMiscColors[(int)DefCatMiscColors.ChartModuleMedical].ItemColor,Tag="tabTobaccoUse" };
						row.Cells.Add(new GridCell(Text=displayField.Description==""?displayField.InternalName:displayField.Description) { Bold=YN.Yes });
						row.Cells.Add(listEhrMeaureEventsTobaccoStatuses.Count>0?"":Lan.g("TableChartPtInfo","none"));
						if(listEhrMeaureEventsTobaccoStatuses.Count>0) {
							gridPtInfo.ListGridRows.Add(row);
						}
						for(int i=0;i<listEhrMeaureEventsTobaccoStatuses.Count;i++) {//show the last three tobacco use assessments at most
							EhrMeasureEvent ehrMeasureEvent=listEhrMeaureEventsTobaccoStatuses[i];
							row=new GridRow() { ColorBackG=listDefsMiscColors[(int)DefCatMiscColors.ChartModuleMedical].ItemColor,Tag="tabTobaccoUse" };
							row.Cells.Add(IsReadThroughApi ? _chartModuleData.GetTobaccoName(ehrMeasureEvent) : Snomeds.GetByCode(ehrMeasureEvent.CodeValueResult)?.Description??"");
							row.Cells.Add(ehrMeasureEvent.DateTEvent.ToShortDateString()+(ehrMeasureEvent.MoreInfo==""?"":(" - "+ehrMeasureEvent.MoreInfo)));
							if(i==listEhrMeaureEventsTobaccoStatuses.Count-1) {
								break;//don't add last row here, handled outside of switch statement
							}
							gridPtInfo.ListGridRows.Add(row);
						}
						break;
						#endregion Tobacco Use (Patient Smoking Status)
				}
				if(new[] { "PatFields","Premedicate","Registration Keys" }.Contains(displayField.InternalName)) {
					//For fields that might have zero rows, we can't add the row here.  Adding rows is instead done in the case clause.
					//But some fields that are based on lists will always have one row, even if there are no items in the list.
					//Do not add those kinds here.
					continue;
				}
				gridPtInfo.ListGridRows.Add(row);
			}
			Plugins.HookAddCode(this, "ContrChart.FillPtInfo_BeforeEndUpdate", Pd.Patient);
			gridPtInfo.EndUpdate();
		}

		public void FunctionKeyPressContrChart(Keys keys) {
			if(IsPatientNull()) {
				return;
			}
			List<ChartView> listChartViews=ChartViews.GetDeepCopy();
			switch(keys) {
				case Keys.F1: 
					if(gridChartViews.ListGridRows.Count>0) {
						gridChartViews.SetSelected(0,true);
						SetChartView(listChartViews[0]);
					}
					break;
				case Keys.F2:
					if(gridProg.Focused && NoteRow_IsOpenedByKey()) {
						break;//the list opens the marked group note with it (FB-3a), and only that
					}
					if(gridChartViews.ListGridRows.Count>1) {
						gridChartViews.SetSelected(1,true);
						SetChartView(listChartViews[1]);
					}
					break;
				case Keys.F3:
					if(gridChartViews.ListGridRows.Count>2) {
						gridChartViews.SetSelected(2,true);
						SetChartView(listChartViews[2]);
					}
					break;
				case Keys.F4:
					if(gridChartViews.ListGridRows.Count>3) {
						gridChartViews.SetSelected(3,true);
						SetChartView(listChartViews[3]);
					}
					break;
				case Keys.F5:
					if(gridChartViews.ListGridRows.Count>4) {
						gridChartViews.SetSelected(4,true);
						SetChartView(listChartViews[4]);
					}
					break;
				case Keys.F6:
					if(gridChartViews.ListGridRows.Count>5) {
						gridChartViews.SetSelected(5,true);
						SetChartView(listChartViews[5]);
					}
					break;
				case Keys.F7:
					if(gridChartViews.ListGridRows.Count>6) {
						gridChartViews.SetSelected(6,true);
						SetChartView(listChartViews[6]);
					}
					break;
				case Keys.F8:
					if(gridChartViews.ListGridRows.Count>7) {
						gridChartViews.SetSelected(7,true);
						SetChartView(listChartViews[7]);
					}
					break;
				case Keys.F9:
					if(gridChartViews.ListGridRows.Count>8) {
						gridChartViews.SetSelected(8,true);
						SetChartView(listChartViews[8]);
					}
					break;
				case Keys.F10:
					if(gridChartViews.ListGridRows.Count>9) {
						gridChartViews.SetSelected(9,true);
						SetChartView(listChartViews[9]);
					}
					break;
				case Keys.F11:
					if(gridChartViews.ListGridRows.Count>10) {
						gridChartViews.SetSelected(10,true);
						SetChartView(listChartViews[10]);
					}
					break;
				case Keys.F12:
					if(gridChartViews.ListGridRows.Count>11) {
						gridChartViews.SetSelected(11,true);
						SetChartView(listChartViews[11]);
					}
					break;
			}
		}

		///<summary>Called every time prefs are changed from any workstation.</summary>
		public void InitializeLocalData() {
			if(!PrefC.GetBool(PrefName.OrthoShowInChart)){
				if(tabControlProc.Contains(tabOrtho)){
					tabControlProc.TabPages.Remove(tabOrtho);
				}
			}
			else{
				if(!tabControlProc.Contains(tabOrtho)){
					LayoutManager.Add(tabOrtho,tabControlProc);
				}
			}
			//The computer's chart settings (the 3D tooth chart settings and "Draw in software"): this restarts the chart's engine and saves nothing.
			ToothChartRelay.ApplyComputerSettings(toothChartWrapper);
			if(_isModuleSelected) {
				FillToothChart(retainSelection:true);
			}
			//if(PrefC.GetBoolSilent(PrefName.ChartQuickAddHideAmalgam,true)){ //Preference is Deprecated.
			//	panelQuickPasteAmalgam.Visible=false;
			//}
			//else{
			//	panelQuickPasteAmalgam.Visible=true;
			//}
			if(ToolButItems.GetCacheIsNull()) {
				return;
			}
			LayoutToolBar();
			if(_isModuleSelected) {
				return;
			}
			ToolBarMain.Buttons["Print"].Enabled=false;
			if(HasHideRxButtonsEcw()) {
				//Don't show the Rx and eRx buttons.
			}
			else {
				if(UsingEcwTightOrFull()) {
					if(!Environment.Is64BitOperatingSystem) {
						ToolBarMain.Buttons["Rx"].Enabled=false;
					}
					//eRx already disabled because it is never enabled for eCW Tight or Full
				}
				else {
					ToolBarMain.Buttons["Rx"].Enabled=false;
					if(ToolBarMain.Buttons["eRx"]!=null) {//Only present once the eRx program link is enabled.
						ToolBarMain.Buttons["eRx"].Enabled=false;
					}
				}
			}
			ToolBarMain.Buttons["LabCase"].Enabled=false;
			if(ToolBarMain.Buttons["Perio"]!=null) {
				ToolBarMain.Buttons["Perio"].Enabled=false;
			}
			if(ToolBarMain.Buttons["Ortho"]!=null) {
				ToolBarMain.Buttons["Ortho"].Enabled=false;
			}
			ToolBarMain.Buttons["Consent"].Enabled=false;
			if(ToolBarMain.Buttons["ToothChart"]!=null) {
				ToolBarMain.Buttons["ToothChart"].Enabled=false;
			}
			ToolBarMain.Buttons["ExamSheet"].Enabled=false;
			if(UsingEcwTight()) {
				ToolBarMain.Buttons["Commlog"].Enabled=false;
				ClearEcwPanel();
			}
			if(PrefC.GetBool(PrefName.ShowFeatureEhr)) {
				ToolBarMain.Buttons["EHR"].Enabled=false;
			}
			if(ToolBarMain.Buttons["HL7"]!=null) {
				ToolBarMain.Buttons["HL7"].Enabled=false;
			}
		}

		///<summary></summary>
		public void InitializeOnStartup() {
			if(_isInitializedOnStartup) {
				return;
			}
			_isInitializedOnStartup=true;
			//SparksToothChart is the only tooth chart. Open Dental's closed DirectX 11 chart (Sparks3D.dll) was removed on 2026-11-01; its global and
			//per-computer settings now choose the WPF 3D chart in its place, through the relay (TC-8b).
			_toothChartRelay= new ToothChartRelay();
			_toothChartRelay.SetToothChartWrapper(toothChartWrapper);
			_toothChartRelay.TextMoved+=toothChartRelay_TextMoved;
			_toothChartRelay.TextColorChanged+=toothChartRelay_TextColorChanged;
			toothChartWrapper.Visible=true;
			//Triggers ResetControls. The WPF chart falls back to Simple 2D on its own when it cannot start.
			ToothChartRelay.ApplyComputerSettings(toothChartWrapper);
			_procStatNew=ProcStat.TP;
			if(GetIsTPChartingAvailable()) {
				FillListPriorities();//Mimics old ChartLayoutHelper logic
			}
			ToggleCheckTreatPlans();//Mimics old ChartLayoutHelper logic
			//can't use Lan.F
			//Use the recursive overload of Lan.C to dynamically translate controls within tabs and other grouping controls.
			//Be careful not to add controls that will automatically get translated otherwise the translated text will show up within the Translation window.
			Lan.C(this,new Control[] {
				//textProcCode is handled in ClearButtons()
				tabEnterTx,
				tabMissing,
				tabMovements,
				tabPlanned,
				tabShow,
				tabDraw,
				gridChartViews,
				gridPlanned,
				gridProg,
				gridPtInfo,
				gridTpProcs,
				gridTreatPlans,
			},true);
			Lan.C(this,menuProgRight,menuErx,menuToothChart);
			ChartLetters_InitializeOnStartup();
			NoteRow_InitializeOnStartup();//FB-2a
			LayoutToolBar();
			//Passed-in controls will maintain their location and be shown but are not part of the dynamic layout fields.
			_sheetLayoutController=new SheetLayoutController(LayoutManager,this,ToolBarMain,tabControlImages,panelImages);
			LayoutControls();//First time loading.
			if(UsingEcwTightOrFull()) {
				tabControlProc.TabPages.Remove(tabPlanned);
			}
			Plugins.HookAddCode(this,"ContrChart.InitializeOnStartup_end",Pd.Patient);
			_maxPageRowsDefaultGridProg=gridProg.MaxPageRows;
		}

		///<summary>Causes the toolbars to be laid out again.</summary>
		public void LayoutToolBar() {
			ToolBarMain.Buttons.Clear();
			ODToolBarButton button;
			button=new ODToolBarButton(Lan.g(this,"Print"),EnumIcons.Print,"","Print");
			button.ToolTipText=Lan.g(this,"Print Progress Notes");
			AddVisitSummary(button);//SCRIBE-7: Visit Summary... on the button's menu
			ToolBarMain.Buttons.Add(button);
			if(HasHideRxButtonsEcw()) {
				//Don't show the Rx and eRx buttons.
			}
			else {
				if(UsingEcwTightOrFull()) {
					if(!Environment.Is64BitOperatingSystem) {
						//ToolBarMain.Buttons.Add(new ODToolBarButton(Lan.g(this,"New Rx"),EnumIcons.Rx,"","Rx"));
						button=new ODToolBarButton(Lan.g(this,"New Rx"),EnumIcons.Rx,"","Rx");
						button.Style=ODToolBarButtonStyle.DropDownButton;
						button.ContextMenuStripDropDown=_contextMenuRxManage;
						ToolBarMain.Buttons.Add(button);
					}
					//don't add eRx
				}
				else {
					//ToolBarMain.Buttons.Add(new ODToolBarButton(Lan.g(this,"New Rx"),EnumIcons.Rx,"","Rx"));
					button=new ODToolBarButton(Lan.g(this,"New Rx"),EnumIcons.Rx,"","Rx");
					button.Style=ODToolBarButtonStyle.DropDownButton;
					button.ContextMenuStripDropDown=_contextMenuRxManage;
					ToolBarMain.Buttons.Add(button);
					if(Programs.IsEnabled(ProgramName.eRx)) {//The eRx button only shows once the office has enabled the eRx program link.
						if(toolBarButtonErx==null) {
							toolBarButtonErx=new ODToolBarButton(Lan.g(this,"eRx"),EnumIcons.Rx,"","eRx");
							toolBarButtonErx.Style=ODToolBarButtonStyle.DropDownButton;
							toolBarButtonErx.ContextMenuStripDropDown=menuErx;
						}
						ToolBarMain.Buttons.Add(toolBarButtonErx);
					}
				}
			}
			ToolBarMain.Buttons.Add(new ODToolBarButton(Lan.g(this,"LabCase"),-1,"","LabCase"));
			if(!Clinics.IsMedicalPracticeOrClinic(Clinics.ClinicNum)) {
				ToolBarMain.Buttons.Add(new ODToolBarButton(Lan.g(this,"Perio Chart"),EnumIcons.PerioChart,"","Perio"));
			}
			if(PrefC.GetBool(PrefName.OrthoShowInChart)){
				button=new ODToolBarButton(OrthoChartTabs.GetFirst(true).TabName,-1,"","Ortho");
				if(OrthoChartTabs.GetCount(true)>1) {
					button.Style=ODToolBarButtonStyle.DropDownButton;
					button.ContextMenuStripDropDown=menuOrthoChart;
				}
				ToolBarMain.Buttons.Add(button);
			}
			button=new ODToolBarButton(Lan.g(this,"Consent"),-1,"","Consent");
			if(SheetDefs.GetCustomForType(SheetTypeEnum.Consent).Count>0) {
				button.Style=ODToolBarButtonStyle.DropDownButton;
				button.ContextMenuStripDropDown=menuConsent;
			}
			ToolBarMain.Buttons.Add(button);
			//if(PrefC.GetBool(PrefName.ToothChartMoveMenuToRight)) {
			//	ToolBarMain.Buttons.Add(new ODToolBarButton(".",-1,"",""));
			//}
			if(!Clinics.IsMedicalPracticeOrClinic(Clinics.ClinicNum)) {
				button=new ODToolBarButton(Lan.g(this,"Tooth Chart"),-1,"","ToothChart");
				button.Style=ODToolBarButtonStyle.DropDownButton;
				button.ContextMenuStripDropDown=menuToothChart;
				ToolBarMain.Buttons.Add(button);
			}
			button=new ODToolBarButton(Lan.g(this,"Exam Sheet"),-1,"","ExamSheet");
			button.Style=ODToolBarButtonStyle.NormalButton;
			ToolBarMain.Buttons.Add(button);
			if(UsingEcwTight()) {//button will show in this toolbar instead of the usual one.
				ToolBarMain.Buttons.Add(new ODToolBarButton(Lan.g(this,"Commlog"),EnumIcons.CommLog,Lan.g(this,"New Commlog Entry"),"Commlog"));
			}
			if(CultureInfo.CurrentCulture.Name=="en-US") {
				button=new ODToolBarButton(Lan.g(this,"CCD"),-1,"","CCD");
				button.Style=ODToolBarButtonStyle.NormalButton;
				ToolBarMain.Buttons.Add(button);
			}
			if(PrefC.GetBool(PrefName.ShowFeatureEhr)) {
				ToolBarMain.Buttons.Add(new ODToolBarButton("EHR",-1,"","EHR"));
			}
			HL7Def hl7Def=HL7Defs.GetOneDeepEnabled();
			if(hl7Def!=null && !UsingEcwTightOrFull()) {
				ToolBarMain.Buttons.Add(new ODToolBarButton(hl7Def.Description,-1,"","HL7"));
			}
			HL7Def hl7DefMedLab=HL7Defs.GetOneDeepEnabled(true);
			if(hl7DefMedLab!=null) {
				ToolBarMain.Buttons.Add(new ODToolBarButton(hl7DefMedLab.Description,-1,"","MedLab"));
			}
			if(_sheetLayoutController!=null && _sheetLayoutController.ListSheetDefsLayout!=null && _sheetLayoutController.ListSheetDefsLayout.Count>0) {
				button=new ODToolBarButton("Layout",-1,"","Layout");
				button.Style=ODToolBarButtonStyle.DropDownButton;
				List<ToolStripItem> listMenuItems=new List<ToolStripItem>(new ToolStripItem[] { new ToolStripMenuItem(Lan.g(this,"Add/Edit Layouts"),null,LayoutMenuItem_Click),new ToolStripSeparator() });
				long sheetDefNumSelectedLayout=_sheetLayoutController.GetLayoutForUser().SheetDefNum;
				listMenuItems.AddRange(
					_sheetLayoutController.ListSheetDefsLayout.FindAll(x => x.SheetDefNum>0)//add all custom SheetDefs
						.Select(x => new ToolStripMenuItem(x.Description,null,LayoutMenuItem_Click) { Tag=x,Checked=(sheetDefNumSelectedLayout==x.SheetDefNum) })
				);
				if(_sheetLayoutController.ListSheetDefsLayout.Any(x => x.SheetDefNum>0)) {//Menu has at least one custom layout def
					listMenuItems.Add(new ToolStripSeparator());//add separator between custom and internal
				}
				SheetDef sheetDefInternalLayout=_sheetLayoutController.ListSheetDefsLayout.FirstOrDefault(x => x.SheetDefNum==0);
				if(sheetDefInternalLayout!=null) {//Not sure how this could be null, but we've had bug submissions for it.
					listMenuItems.Add(
						new ToolStripMenuItem(sheetDefInternalLayout.Description,null,LayoutMenuItem_Click) { Tag=sheetDefInternalLayout,Checked=(sheetDefNumSelectedLayout==0) }
					);
				}
				//One menu, filled again each time (the toolbar is laid out again from a click on one of its items, so it is not disposed here).
				if(_contextMenuStripLayout==null) {
					_contextMenuStripLayout=new ContextMenuStrip();
				}
				_contextMenuStripLayout.Items.Clear();
				_contextMenuStripLayout.Items.AddRange(listMenuItems.ToArray());
				button.ContextMenuStripDropDown=_contextMenuStripLayout;
				ToolBarMain.Buttons.Add(button);
			}
			if(CrmCommunicationAvailable) {
				//CRM-1 (docs/specs/crm.md, 11.2): the patient's calls, texts and notes from the OpenPMS API, beside the commlog.
				ODToolBarButton toolBarButtonCrm=new ODToolBarButton(Lan.g(this,"Communication"),EnumIcons.Call,
					Lan.g(this,"The patient's calls, texts and notes in the CRM"),"CrmCommunication");
				toolBarButtonCrm.Enabled=Pd.Patient!=null;
				ToolBarMain.Buttons.Add(toolBarButtonCrm);
			}
			ProgramL.LoadToolBar(ToolBarMain,EnumToolBar.ChartModule);
			ToolBarMain.Invalidate();
			Plugins.HookAddCode(this,"ContrChart.LayoutToolBar_end",Pd.Patient);
		}

		///<summary>CRM-1: whether the Communication button is there: always, but for a practice of basic modules only (the main window sets it).</summary>
		public bool CrmCommunicationAvailable { get; set; }

		///<summary>CRM-1: opens the patient's Communication window (the main window sets it).</summary>
		public Action<long> ActionOpenCrmCommunication { get; set; }

		///<summary>FB-2c (docs/specs/fb2-modules-side-by-side.md, 5.6): raised at the end of every refresh of the module, with the patient it now shows,
		///so the main window can refresh the other modules on screen after this one changed data.</summary>
		public event EventHandler<long> ModuleRefreshed;

		/// <summary></summary>
		public void ModuleSelected(long patNum) {
			ModuleSelected(patNum,true,false);
		}

		/// <summary>Only use this overload when isClinicRefresh is set to true.  This is only used when calling ModuleSelected from FromOpenDental. When isClinicRefresh is true the tab control tabProc is redrawn and only needs to be done when the clinic is changed or the module is selected for the first time.</summary>
		public void ModuleSelected(long patNum,bool isClinicRefresh) {
			ModuleSelected(patNum,true,isClinicRefresh);
		}

		///<summary>Only use this overload when isFullRefresh is set to false.  This is ONLY in a few places and only for eCW at this point.  Speeds things up by refreshing less data.</summary>
		public void ModuleSelected(long patNum,bool isFullRefresh,bool isClinicRefresh) {
			NoteRow_BeforePatientOrModuleChange(patNum);//FB-2a: another patient saves the open note first
			long patNumPrevious=_patNumPrevious;
			_isModuleSelected=true;
			EasyHideClinicalData();
			UserOdPref userOdPrefShowAutoCommlog=UserOdPrefs.GetByUserAndFkeyType(Security.CurUser.UserNum,UserOdFkeyType.ShowAutomatedCommlog).FirstOrDefault();
			if(userOdPrefShowAutoCommlog==null) {
				checkShowCommAuto.Checked=true;
			}
			else {
				checkShowCommAuto.Checked=PIn.Bool(userOdPrefShowAutoCommlog.ValueString);
			}
			checkCommSuperFamily.Visible=PrefC.GetBool(PrefName.ShowFeatureSuperfamilies);
			if(IsReadThroughApi && isFullRefresh) {//READS-CHART: the rest follows when the answer is here
				ChartAsk(patNum,isClinicRefresh);
				return;
			}
			if(isFullRefresh && patNum!=0) {
				SetBoxesOfChartView(ChartViews.GetDeepCopy().Count>0);//before anything is read: the first patient too has what the chart view shows
			}
			Logger.LogAction("RefreshModuleData",LogPath.ChartModule,() => RefreshModuleData(patNum,isFullRefresh));
			if(!IsPatientNull() && Pd.Patient.PatStatus==PatientStatus.Deleted) {
				MsgBox.Show("Selected patient has been deleted by another workstation.");
				PatientL.RemoveFromMenu(Pd.PatNum);
				GlobalFormOpenDental.PatientSelected(new Patient(),false);
				RefreshModuleData(0,isFullRefresh);
			}
			if(Pd.Patient!=null && Pd.Patient.PatStatus==PatientStatus.Archived && !Security.IsAuthorized(EnumPermType.ArchivedPatientSelect,suppressMessage:true)) {
				GlobalFormOpenDental.PatientSelected(new Patient(),false);
				RefreshModuleData(0,isFullRefresh);
			}
			if(checkTreatPlans.Checked) {
				TreatPlanType treatPlanType=GetTreatPlanType(patNum);
				AuditTreatPlans(patNum,treatPlanType);
			}
			//FB-4g: the refresh and the layout drawn once, at the end, instead of each passing state (the tooth chart at its usual size and back)
			Drawing_Pause();
			try {
				Logger.LogAction("RefreshModuleScreen",LogPath.ChartModule,() => RefreshModuleScreen(isClinicRefresh));//Update UI to reflect any changed dynamic SheetDefs.
				LayoutControls();
				if(patNumPrevious!=patNum && gridProg.VScrollVisible) {
					gridProg.ScrollToEnd();
				}
			}
			finally {
				Drawing_Resume();
			}
			ChartAfterDraw(patNum);
		}

		///<summary>This function does not follow our usual pattern. This function is just like ModuleSelected() but also syncs any eRx data which needs to be checked frequently.  Only called from FormOpenDental when the Chart module button is clicked or a new patient is selected while inside the Chart.</summary>
		public void ModuleSelectedErx(long patNum) {
			ModuleSelected(patNum,true);
			if(IsReadThroughApi) {
				_isErxDue=patNum!=0;//once the patient is here
				return;
			}
			RefreshDoseSpotNotifications();
		}

		///<summary></summary>
		public void ModuleUnselected(bool isLoggingOff=false) {
			NoteRow_BeforePatientOrModuleChange(0);//FB-2a: leaving the module, log off or closing saves the open note first
			Observations_ModuleUnselected();//SCRIBE-2b: the microphone closes
			Play_Stop();//PARITY-WEB
			//toothChart.Dispose();?
			UpdateTreatmentNote(EnumNoteSave.BoxReplaced);//READS-ASOF: refused, the text is shown to be copied, as the Account's
			if(!isLoggingOff && !PatientNoteL.IsLogOffForced) {//a Chart in its own window is put back first, as when it is left: its question would stand there, and the user would stay signed in
				PlannedApptPromptHelper();
			}
			_isModuleSelected=false;
			toothChartWrapper.ResetView();
			if(IsReadThroughApi && _apiScreenChart!=null) {//READS-CHART: the next time is an opening again, and nobody who signs in later sees this patient
				if(isLoggingOff) {
					ChartClear();
				}
				else {
					ChartLeave();
				}
			}
			Pd.Clear();
			_listSubstitutionLinks=null;
			_patNumLast=0;//Clear out the last pat num so that a security log gets entered that the module was "visited" or "refreshed".
			//This module is never really disposed. Get rid of any menu options we added, to avoid duplicates.
			ContextMenuStrip contextMenuStripOld=gridPtInfo.ContextMenuStrip;
			gridPtInfo.ContextMenuStrip=new ContextMenuStrip();
			gridPtInfo.DoAddGridItemsToContextMenuStrip=true;//ODGrid will automatically attach the default Popups
			DisposeContextMenuStripLater(contextMenuStripOld);
			Plugins.HookAddCode(this,"ContrChart.ModuleUnselected_end");
		}

		public void RefreshModuleScreen(bool isClinicRefresh=false) {
			//ParentForm.Text=Patients.GetMainTitle(PatCur);
			LayoutToolBar();
			if(IsPatientNull()) {
				textTreatmentNotes.Enabled=false;
				//groupShow.Enabled=false;
				gridPtInfo.Enabled=false;
				//tabPlanned.Enabled=false;
				_toothChartRelay.Enabled=false;
				_toothChartRelay.ResetTeeth();//if user logged out, then logged back in, pt will be null, but tooth still selected.
				_toothChartRelay.EndUpdate();
				gridProg.Enabled=false;
				ToolBarMain.Buttons["Print"].Enabled=false;
				if(HasHideRxButtonsEcw()) {
					//Don't show the Rx and eRx buttons.
				}
				else {
					//if(UsingEcwTight()) {
					if(UsingEcwTightOrFull()) {
						if(!Environment.Is64BitOperatingSystem) {
							ToolBarMain.Buttons["Rx"].Enabled=false;
						}
						//eRx already disabled because it is never enabled for eCW Tight or Full
					}
					else {
						ToolBarMain.Buttons["Rx"].Enabled=false;
						if(ToolBarMain.Buttons["eRx"]!=null) {//Only present once the eRx program link is enabled.
							ToolBarMain.Buttons["eRx"].Enabled=false;
						}
					}
				}
				ToolBarMain.Buttons["LabCase"].Enabled=false;
				if(ToolBarMain.Buttons["Perio"]!=null) {
					ToolBarMain.Buttons["Perio"].Enabled=false;
				}
				if(ToolBarMain.Buttons["Ortho"]!=null) {
					ToolBarMain.Buttons["Ortho"].Enabled=false;
				}
				ToolBarMain.Buttons["Consent"].Enabled=false;
				if(ToolBarMain.Buttons["ToothChart"]!=null) {
					ToolBarMain.Buttons["ToothChart"].Enabled=false;
				}
				ToolBarMain.Buttons["ExamSheet"].Enabled=false;
				if(UsingEcwTight()) {
					ToolBarMain.Buttons["Commlog"].Enabled=false;
					ClearEcwPanel();
				}
				if(ToolBarMain.Buttons["CCD"]!=null) {
					ToolBarMain.Buttons["CCD"].Enabled=false;
				}
				//if(FormOpenDental.ObjSomeEhrSuperClass!=null) {//didn't work
				if(ToolBarMain.Buttons["EHR"]!=null) {
					ToolBarMain.Buttons["EHR"].Enabled=false;
				}
				if(ToolBarMain.Buttons["HL7"]!=null) {
					ToolBarMain.Buttons["HL7"].Enabled=false;
				}
				tabControlProc.Enabled=false;
				trackToothProcDates.Enabled=false;
				textToothProcDate.Enabled=false;
				Play_Stop();
				Play_Enable();
				if(textSearch.Text!="") {
					textSearch.Text="";
				}
			}
			else {
				textTreatmentNotes.Enabled=true;
				trackToothProcDates.Enabled=true;
				textToothProcDate.Enabled=true;
				Play_Enable();
				//groupShow.Enabled=true;
				gridPtInfo.Enabled=true;
				//groupPlanned.Enabled=true;
				_toothChartRelay.Enabled=true;
				gridProg.Enabled=true;
				ToolBarMain.Buttons["Print"].Enabled=true;
				if(HasHideRxButtonsEcw()) {
					//Don't show the Rx and eRx buttons.
				}
				else {
					//if(UsingEcwTight()) {
					if(UsingEcwTightOrFull()) {
						if(!Environment.Is64BitOperatingSystem) {
							ToolBarMain.Buttons["Rx"].Enabled=true;
						}
						//don't enable eRx
					}
					else {
						ToolBarMain.Buttons["Rx"].Enabled=true;
						if(ToolBarMain.Buttons["eRx"]!=null) {//Only present once the eRx program link is enabled.
							ToolBarMain.Buttons["eRx"].Enabled=true;
						}
					}
				}
				ToolBarMain.Buttons["LabCase"].Enabled=true;
				if(ToolBarMain.Buttons["Perio"]!=null) {
					ToolBarMain.Buttons["Perio"].Enabled=true;
				}
				if(ToolBarMain.Buttons["Ortho"]!=null) {
					ToolBarMain.Buttons["Ortho"].Enabled=true;
				}
				ToolBarMain.Buttons["Consent"].Enabled=true;
				if(ToolBarMain.Buttons["ToothChart"]!=null) {
					ToolBarMain.Buttons["ToothChart"].Enabled=true;
				}
				ToolBarMain.Buttons["ExamSheet"].Enabled=true;
				if(UsingEcwTightOrFull()) {
					if(UsingEcwTight()) {
						ToolBarMain.Buttons["Commlog"].Enabled=true;
					}
					//the following sequence also gets repeated after exiting the Rx window to refresh.
					String strAppServer="";
					if(Bridges.ECW.UserId==0 || String.IsNullOrEmpty(Bridges.ECW.EcwConfigPath)) {
						ClearEcwPanel();
						labelECWerror.Text="This panel does not display unless\r\nOpen PMS - Dental is launched from inside eCW";
						labelECWerror.Visible=true;
					}
					else {
						//this property will not exist if using Oracle, eCW will never use Oracle
						string uriString=ProgramProperties.GetPropVal(Programs.GetProgramNum(ProgramName.eClinicalWorks),"MedicalPanelUrl");
						string path="";
						string cookieUrl="";
						if(uriString=="") {
							XmlTextReader xmlTextReader=new XmlTextReader(Bridges.ECW.EcwConfigPath);
							while(xmlTextReader.Read()) {
								if(xmlTextReader.Name.ToString()=="server") {
										strAppServer=xmlTextReader.ReadString().Trim();
								}
							}
							path="http://"+strAppServer+"/mobiledoc/jsp/dashboard/Overview.jsp"
								+"?ptId="+Pd.PatNum.ToString()+"&panelName=overview&pnencid="
								+Bridges.ECW.AptNum.ToString()+"&context=progressnotes&TrUserId="+Bridges.ECW.UserId.ToString();
							cookieUrl="http://"+strAppServer;
						}
						else {
							path=uriString
								+"?ptId="+Pd.PatNum.ToString()+"&panelName=overview&pnencid="
								+Bridges.ECW.AptNum.ToString()+"&context=progressnotes&TrUserId="+Bridges.ECW.UserId.ToString();
							//parse out with regex: uristring
							Match match=Regex.Match(uriString,@"\b([^:]+://[^/]+)/");//http://servername
							if(!match.Success || match.Groups.Count<2) {//if no match, or match but no group 1 to grab
								ClearEcwPanel();
								labelECWerror.Text="Error: "+"Invalid URL saved in the Medical Panel URL field of the eClinicalWorks program link.";
								labelECWerror.Visible=true;
								path="";
							}
							else {
								cookieUrl=match.Groups[1].Value;
							}
						}
						if(path!="") {
							//The session cookies eCW handed over at launch, for eCW's server only.
							List<string> listCookies=new List<string>();
							if(!String.IsNullOrEmpty(Bridges.ECW.JSessionId)) {
								listCookies.Add("JSESSIONID = "+Bridges.ECW.JSessionId);
							}
							if(!String.IsNullOrEmpty(Bridges.ECW.JSessionIdSSO)) {
								listCookies.Add("JSESSIONIDSSO = "+Bridges.ECW.JSessionIdSSO);
							}
							if(!String.IsNullOrEmpty(Bridges.ECW.LBSessionId)) {
								if(ProgramProperties.GetPropVal(Programs.GetProgramNum(ProgramName.eClinicalWorks),"IsLBSessionIdExcluded")=="0") {
									listCookies.Add("LBSESSIONID = "+Bridges.ECW.LBSessionId);
								}
								else {
									listCookies.Add(Bridges.ECW.LBSessionId);
								}
							}
							ShowEcwPanel(path,cookieUrl,listCookies);
						}
					}
				}
				if(ToolBarMain.Buttons["CCD"]!=null) {
					ToolBarMain.Buttons["CCD"].Enabled=true;
				}
				if(PrefC.GetBool(PrefName.ShowFeatureEhr)) { //didn't work either
				//if(ToolBarMain.Buttons["EHR"]!=null) {
					ToolBarMain.Buttons["EHR"].Enabled=true;
				}
				if(ToolBarMain.Buttons["HL7"]!=null) {
					ToolBarMain.Buttons["HL7"].Enabled=true;
				}
				tabControlProc.Enabled=true;
				if(_patNumPrevious!=Pd.PatNum) {//reset to TP status on every new patient selected
					if(PrefC.GetBool(PrefName.AutoResetTPEntryStatus)) {
						radioEntryTP.Select();
					}
					if(textSearch.Text!="") {
						textSearch.Text="";
					}
					_patNumPrevious=Pd.PatNum;
				}
				if(PrefC.GetBool(PrefName.PatientDOBMasked)) {
					//Add "View DOB" right click option, MenuItemPopupUnmaskDOB will show and hide it as needed.
					GridMenuL.AddItemOnce(gridPtInfo,"ViewDOB","View DOB",MenuItemUnmaskDOB_Click,MenuItemPopupUnmaskDOB);
				}
			}
			if(!UsingEcwTightOrFull() && isClinicRefresh) {
				if(Clinics.IsMedicalPracticeOrClinic(Clinics.ClinicNum)) {
					if(tabControlProc.SelectedTab==tabMissing || tabControlProc.SelectedTab==tabMovements) {
						tabControlProc.SelectedTab=tabEnterTx;
					}
					tabControlProc.TabPages.Remove(tabMissing);
					tabControlProc.TabPages.Remove(tabMovements);
					textSurf.Visible=false;
					butBF.Visible=false;
					butOI.Visible=false;
					butV.Visible=false;
					butM.Visible=false;
					butD.Visible=false;
					butL.Visible=false;
					butL5.Visible=false;
					checkShowTeeth.Visible=false;
				}
				else {
					/*This looks dumb, unless there's a good note as to why
					UI.TabPage tabPageSelected=tabControlProc.SelectedTab;
					tabProc.TabPages.Remove(tabMissing);
					tabProc.TabPages.Remove(tabMovements);
					tabProc.TabPages.Remove(tabPlanned);
					tabProc.TabPages.Remove(tabShow);
					tabProc.TabPages.Remove(tabDraw);
					tabProc.TabPages.Add(tabMissing);
					tabProc.TabPages.Add(tabMovements);
					tabProc.TabPages.Add(tabPlanned);
					tabProc.TabPages.Add(tabShow);
					tabProc.TabPages.Add(tabDraw);
					tabControlProc.SelectedTab=tabPageSelected;*/
					textSurf.Visible=true;
					butBF.Visible=true;
					butOI.Visible=true;
					butV.Visible=true;
					butM.Visible=true;
					butD.Visible=true;
					butL.Visible=true;
					butL5.Visible=true;
					checkShowTeeth.Visible=true;
					if(!tabControlProc.TabPages.Contains(tabMissing)) {
						LayoutManager.AddAt(tabMissing,tabControlProc,1);
					}
					if(!tabControlProc.TabPages.Contains(tabMovements)) {
						LayoutManager.AddAt(tabMovements,tabControlProc,2);
					}
				}
			}
			ToolBarMain.Invalidate();
			ClearButtons();
			FillMovementsAndHidden();
			Logger.LogAction("FillChartViewsGrid",LogPath.ChartModule,() => FillChartViewsGrid(false));
			ChartView chartViewDisplayOld=null;
			if(_chartViewDisplay!=null) {
				chartViewDisplayOld=_chartViewDisplay.Copy();
			}
			if(textSearch.Text!="") {
				_listDataRowsSearchResults?.Clear();
				_listDataRowsSearchResults=null;
				SearchProgNotes();
			}
			else {
				Logger.LogAction("FillProgNotes",LogPath.ChartModule,() => FillProgNotes(isRefreshData: false));
			}
			int selectedIndex=-1;
			if(chartViewDisplayOld!=null && _listChartViews!=null) {//null until the first patient is drawn: "Loading..." draws the module before that
				selectedIndex=_listChartViews.FindIndex(x=> x.ChartViewNum==chartViewDisplayOld.ChartViewNum);
			}
			gridChartViews.SetSelected(selectedIndex,true);
			Logger.LogAction("FillPlanned",LogPath.ChartModule,() => FillPlanned());
			Logger.LogAction("FillPtInfo",LogPath.ChartModule,() => FillPtInfo(false));
			Logger.LogAction("FillDxProcImage",LogPath.ChartModule,() => FillDxProcImage(false));
			Logger.LogAction("FillImages",LogPath.ChartModule,() => FillImages());
			if(checkShowOrtho.Checked){
				Logger.LogAction("FillOrtho",LogPath.ChartModule,() => FillGridOrtho());
			}
		}

		///<summary>Shows eCW's medical panel for the patient in webViewEcw (WebView2). listCookies are the session cookies eCW handed over at
		///launch ("name=value"), set for cookieUrl's host only, in the browser's own cookie store (the old browser control used Internet Explorer's).
		///The panel stays on http and https pages; a page that asks for a new window gets the default browser. Without the WebView2 Runtime the
		///panel says so instead (no message box, since this runs at every refresh).</summary>
		private async void ShowEcwPanel(string path,string cookieUrl,List<string> listCookies) {
			int countLoad=++_countEcwPanelLoads;
			if(!CodeBase.Controls.ODWebView2.IsRuntimeAvailable()) {
				_isEcwPanelShown=false;
				labelECWerror.Text=Lan.g(this,"This panel needs the Microsoft Edge WebView2 Runtime, which is not installed on this computer.");
				labelECWerror.Visible=true;
				return;
			}
			labelECWerror.Visible=false;
			_isEcwPanelShown=true;
			try {
				if(webViewEcw.CoreWebView2==null) {
					if(_taskEcwPanelInit==null) {
						_taskEcwPanelInit=InitEcwPanel();
					}
					await _taskEcwPanelInit;
				}
				if(countLoad!=_countEcwPanelLoads || IsDisposed) {
					return;//A newer load or a clear came while the browser was starting.
				}
				for(int i=0;i<listCookies.Count;i++) {
					webViewEcw.SetCookie(cookieUrl,listCookies[i]);
				}
				webViewEcw.CoreWebView2.Navigate(path);
			}
			catch(Exception ex) {
				_isEcwPanelShown=false;
				labelECWerror.Text="Error: "+ex.Message;
				labelECWerror.Visible=true;
			}
		}

		///<summary>Starts the eCW panel's browser once, with its navigation rules.</summary>
		private async System.Threading.Tasks.Task InitEcwPanel() {
			await webViewEcw.Init();
			webViewEcw.CoreWebView2.NavigationStarting+=webViewEcw_NavigationStarting;
			webViewEcw.CoreWebView2.NewWindowRequested+=webViewEcw_NewWindowRequested;
		}

		///<summary>Blanks the eCW panel.</summary>
		private void ClearEcwPanel() {
			_countEcwPanelLoads++;
			if(!_isEcwPanelShown) {
				return;
			}
			_isEcwPanelShown=false;
			if(webViewEcw.CoreWebView2!=null) {
				webViewEcw.CoreWebView2.Navigate("about:blank");
			}
		}

		///<summary>The eCW panel loads only http and https pages (and about:blank to clear it), never a file or another program's protocol.</summary>
		private void webViewEcw_NavigationStarting(object sender,Microsoft.Web.WebView2.Core.CoreWebView2NavigationStartingEventArgs e) {
			if(e.Uri=="about:blank") {
				return;
			}
			Uri uri;
			if(!Uri.TryCreate(e.Uri??"",UriKind.Absolute,out uri) || (uri.Scheme!=Uri.UriSchemeHttp && uri.Scheme!=Uri.UriSchemeHttps)) {
				e.Cancel=true;
			}
		}

		///<summary>Never a second WebView2 window from the eCW panel: an http or https address opens in the default browser.</summary>
		private void webViewEcw_NewWindowRequested(object sender,Microsoft.Web.WebView2.Core.CoreWebView2NewWindowRequestedEventArgs e) {
			e.Handled=true;
			if(!e.IsUserInitiated) {
				return;
			}
			string uri=e.Uri;
			BeginInvoke((Action)(() => CodeBase.Controls.WebView2Policy.OpenInSystemBrowser(uri)));
		}

		public void UpdateTreatmentNote(EnumNoteSave noteSave=EnumNoteSave.BoxLeft) {
			//revisit and test this. Since Pd will not necessarily be cleared when ModuleUnselected,
			//this test is probably not valid. This gets called from
			if(!_isModuleSelected || IsHoldingCommands) {
				return;
			}
			if(IsTreatmentNoteChanged) {
				TreatmentNote_Save(noteSave);
			}
			if(noteSave==EnumNoteSave.BoxReplaced) {
				_treatmentNoteShown=null;
			}
		}
		#endregion Methods - Public

		#region Methods - Private - General
		///<summary>Updates estimates for given parent procedure.</summary
		private void CanadianLabFeeHelper(long procNumParent) {
			if(procNumParent==0){
				return;//Should not happen.
			}
			_listProcedures??=Procedures.Refresh(Pd.PatNum);
			Procedure procedureParent=Procedures.GetProcFromList(_listProcedures,procNumParent);
			if(procedureParent==null) {//A null parent proc could happen in rare cases for older databases.
				return;
			}
			if(procedureParent.ProcNum==0) {//Should never happen.
				return;
			}
			if(Procedures.IsAttachedToClaim(procedureParent.ProcNum)) {//If attached to a claim, then user should recreate claim because estimates will be inaccurate not matter what.
				return;
			}
			Procedures.ComputeEstimates(procedureParent,Pd.PatNum,ClaimProcs.RefreshForProc(procedureParent.ProcNum),false,Pd.ListInsPlans,Pd.ListPatPlans,Pd.ListBenefits,Pd.Patient.Age,Pd.ListInsSubs);
		}

		///<summary>Returns true if a group note can be made for the selected rows, and fills listProcedures with their procedures. 25.1: the procedures
		///no longer have to share a date, clinic or provider, and with nothing selected an empty group note is made.</summary>
		private bool CanAddGroupNote(bool doGetProcNote,bool isSilent,List<Procedure> listProcedures,bool isCheckDb) {
			DataRow dataRow;
			if(IsPatientNull()) {
				return false;
			}
			List<Procedure> listProceduresWithNote=!doGetProcNote ? null
				: Procedures.GetManyProc(gridProg.SelectedTags<DataRow>().Select(x => PIn.Long(x["ProcNum"].ToString())).Where(x => x!=0).Distinct().ToList(),includeNote:true);
			for(int i=0;i<gridProg.SelectedIndices.Length;i++) {
				dataRow=(DataRow)gridProg.ListGridRows[gridProg.SelectedIndices[i]].Tag;
				if(!CanGroupRow(dataRow,isSilent,listProcedures,isCheckDb,listProceduresWithNote)) {
					return false;
				}
			}
			return true;
		}

		///<summary>Returns true if the 'Attach Lab Fee' menu item is applicable. Adds selected regular procedures to procNumsReg. Adds selected lab procedures to procNumsLab.</summary>
		private bool CanAttachLabFee(bool isSilent,List<long> listProcNumsReg,List<long> listProcNumsLab) {
			if(!CultureInfo.CurrentCulture.Name.EndsWith("CA")) {//Canadian. en-CA or fr-CA
				return false;
			}
			if(gridProg.SelectedIndices.Length<2 || gridProg.SelectedIndices.Length>3) {
				if(!isSilent) {
					MsgBox.Show(this,"Please select two or three procedures, one regular and the other one or two lab.");
				}
				return false;
			}
			//One check that is not made is whether a lab proc is already attached to a different proc.
			DataRow dataRow1=(DataRow)gridProg.ListGridRows[gridProg.SelectedIndices[0]].Tag;
			DataRow dataRow2=(DataRow)gridProg.ListGridRows[gridProg.SelectedIndices[1]].Tag;
			DataRow dataRow3=null;
			if(gridProg.SelectedIndices.Length==3) {
				dataRow3=(DataRow)gridProg.ListGridRows[gridProg.SelectedIndices[2]].Tag;
			}
			if(dataRow1["ProcNum"].ToString()=="0" || dataRow2["ProcNum"].ToString()=="0" || (dataRow3!=null && dataRow3["ProcNum"].ToString()=="0")) {
				if(!isSilent) {
					MsgBox.Show(this,"All selected items must be procedures.");
				}
				return false;
			}
			if(ProcedureCodes.GetProcCode(dataRow1["ProcCode"].ToString()).IsCanadianLab) {
				listProcNumsLab.Add(PIn.Long(dataRow1["ProcNum"].ToString()));
			}
			else {
				listProcNumsReg.Add(PIn.Long(dataRow1["ProcNum"].ToString()));
			}
			if(ProcedureCodes.GetProcCode(dataRow2["ProcCode"].ToString()).IsCanadianLab) {
				listProcNumsLab.Add(PIn.Long(dataRow2["ProcNum"].ToString()));
			}
			else {
				listProcNumsReg.Add(PIn.Long(dataRow2["ProcNum"].ToString()));
			}
			if(dataRow3!=null) {
				if(ProcedureCodes.GetProcCode(dataRow3["ProcCode"].ToString()).IsCanadianLab) {
					listProcNumsLab.Add(PIn.Long(dataRow3["ProcNum"].ToString()));
				}
				else {
					listProcNumsReg.Add(PIn.Long(dataRow3["ProcNum"].ToString()));
				}
			}
			if(listProcNumsReg.Count==0) {
				if(!isSilent) {
					MsgBox.Show(this,"One of the selected procedures must be a regular non-lab procedure as defined in Procedure Codes.");
				}
				return false;
			}
			if(listProcNumsReg.Count>1) {
				if(!isSilent) {
					MsgBox.Show(this,"Only one of the selected procedures may be a regular non-lab procedure as defined in Procedure Codes.");
				}
				return false;
			}
			List<long> listProcNumsLabAttached=GetLabProcNums(listProcNumsReg[0],isSilent);
			listProcNumsLabAttached=listProcNumsLabAttached.Union(listProcNumsLab).ToList();
			if(listProcNumsLabAttached.Count>2) {
				if(!isSilent) {
					MsgBox.Show(this,"Only two lab procedures can be attached to a procedure at a time.");
				}
				return false;
			}
			return true;
		}

		///<summary>Checks if the procedure can be changed to newProcStatus.  If doCheckDb, it will get fresh data from the database when checking, otherwise, it will use data from LoadData.  If isSilent, a message box will popup if the status cannot be changed</summary>
		private bool CanChangeProcsStatus(ProcStat procStatNew,DataRow dataRow,bool isCheckDb,bool isSilent) {
			if(!IsAuditMode(isSilent)) {
				return false;
			}
			//SCRIBE-4: the checks are in ProcStatusChange, unchanged; a dictated treatment is set complete the same way.
			return ProcStatusChange.CanChange(GetPdForMenu(isCheckDb,isSilent),procStatNew,PIn.Long(dataRow["ProcNum"].ToString()),dataRow["ProcCode"].ToString(),PIn.Long(dataRow["CodeNum"].ToString()),
				PIn.Date(textDate.Text),isCheckDb,isSilent,new ChartProcStatusUi(this));
		}

		///<summary>Returns true if the row is an appointment and can be set complete.</summary>
		private bool CanCompleteAppointment(bool isCheckDb,bool isSilent) {
			PatientData pd=GetPdForMenu(isCheckDb,isSilent);
			List<DataRow> listDataRowsSelected=gridProg.SelectedIndices.Where(x => x>-1 && x<gridProg.ListGridRows.Count)
				.Select(x => (DataRow)gridProg.ListGridRows[x].Tag).ToList();
			if(!CanDisplayAppointment() || listDataRowsSelected.Count!=1) {
				if(!isSilent) {
					MsgBox.Show(this,"Only procedures, single appointments, or single tasks may be set complete.");
				}
				//Row selected is not an appoitment or the rows selected != 1
				return false;
			}
			//Only one appointment row selected at this point.
			DataRow dataRowApt=listDataRowsSelected.First();
			if(!Security.IsAuthorized(EnumPermType.AppointmentEdit,isSilent)) {
				return false;
			}
			long aptNum=PIn.Long(dataRowApt["AptNum"].ToString());
			if(isCheckDb){
				pd.Clear(EnumPdTable.Appointment,EnumPdTable.Procedure);
			}
			pd.FillIfNeeded(EnumPdTable.Appointment);
			Appointment appointment=pd.ListAppointments.Find(x => x.AptNum==aptNum);
			if(appointment==null) {
				if(!isSilent) {
					MsgBox.Show(this,"Appointment does not exist.");
				}
				return false;
			}
			if(appointment.AptStatus==ApptStatus.Complete) {
				if(!isSilent) {
					MsgBox.Show(this,"Already complete.");
				}
				return false;
			}
			if(appointment.AptStatus==ApptStatus.PtNote
				|| appointment.AptStatus==ApptStatus.PtNoteCompleted
				|| appointment.AptStatus==ApptStatus.Planned
				|| appointment.AptStatus==ApptStatus.UnschedList) 
			{
				if(!isSilent) {
					MsgBox.Show(this,"Not allowed for that status.");
				}
				return false;
			}
			pd.FillIfNeeded(EnumPdTable.Procedure);
			List<Procedure> listProcedures=pd.ListProcedures.FindAll(x => x.AptNum==appointment.AptNum || x.PlannedAptNum==appointment.AptNum);
			List<string> listHiddenProcCodes=ProcedureCodes.GetProcCodesInHiddenCats(listProcedures.Select(x => x.CodeNum).ToArray());
			if(listHiddenProcCodes.Count > 0) {
				if(!isSilent) {
					MsgBox.Show(Lan.g(this,"Cannot complete appointment because the following procedures are in a hidden category:")+" "+string.Join(", ",listHiddenProcCodes));
				}
				return false;
			}
			if(ProcedureCodes.DoAnyBypassLockDate()) {
				for(int i=0;i<listProcedures.Count();i++) {
					if(!Security.IsAuthorized(EnumPermType.ProcComplCreate,appointment.AptDateTime,listProcedures[i].CodeNum,listProcedures[i].ProcFee,isSilent)) {
						return false;
					}
				}
			}
			else if(!Security.IsAuthorized(EnumPermType.ProcComplCreate,appointment.AptDateTime,isSilent)) {
				return false;
			}
			if(appointment.AptDateTime.Date>DateTime.Today.Date) {
				if(!PrefC.GetBool(PrefName.ApptAllowFutureComplete)) {
					if(!isSilent) {
						MsgBox.Show(this,"Not allowed to set future appointments complete."); 
					}
					return false;
				}
				if(!PrefC.GetBool(PrefName.FutureTransDatesAllowed)) {
					if(!isSilent) {
						MsgBox.Show(this,"Not allowed to set procedures complete with future dates."); 
					}
					return false;
				}
			}
			pd.FillIfNeeded(EnumPdTable.Procedure);
			bool hasProcsAttached=pd.ListProcedures.Any(x => x.AptNum==appointment.AptNum);
			if(!appointment.AptStatus.In(ApptStatus.PtNote,ApptStatus.PtNoteCompleted)  //PtNote blocked above, added here in case we ever enhance
				&& !PrefC.GetBool(PrefName.ApptAllowEmptyComplete)
				&& !hasProcsAttached)
			{
				if(!isSilent) {
					MsgBox.Show(this,"Appointments without procedures attached cannot be set complete."); 
				}
				return false;
			}
			#region Provider Term Date Check
			string message=Providers.CheckApptProvidersTermDates(appointment);
			if(message!="") {
				if(!isSilent) {
					MessageBox.Show(this,message);//translated in Providers S class method 
				}
				return false;
			}
			#endregion Provider Term Date Check
			return true;//Appointment row can be completed
		}

		///<summary>Returns true if the selected task row can be set complete.</summary>
		private bool CanCompleteTask(bool isCheckDb,bool isSilent) {
			List<DataRow> listDataRowsSelected=gridProg.SelectedIndices.Where(x => x>-1 && x<gridProg.ListGridRows.Count)
				.Select(x => (DataRow)gridProg.ListGridRows[x].Tag).ToList();
			if(!CanDisplayTask() || listDataRowsSelected.Count!=1) {
				if(!isSilent) {
					MsgBox.Show(this,"Only procedures, single appointments, or single tasks may be set complete.");
				}
				return false;
			}
			if(listDataRowsSelected.Count!=gridProg.SelectedIndices.Length) {
				return false;
			}
			if(isCheckDb) {
				long taskNum=PIn.Long(listDataRowsSelected[0]["TaskNum"].ToString());
				Task task=Tasks.GetOne(taskNum);
				if(task==null) {
					if(!isSilent) {
						MsgBox.Show(this,"The task has been deleted or moved.  Try again.");
					}
					return false;
				} 
			}
			return true;
		}

		///<summary>Returns true if the row can be deleted.</summary>
		private EnumSkippedRow CanDeleteRow(DataRow dataRow,bool isCheckDb=true,OrthoProcLink orthoProcLink=null,bool isSilent=false,PatientData pdKnown=null) {
			PatientData pd=pdKnown??GetPdForMenu(isCheckDb,isSilent);
			long procNum=PIn.Long(dataRow["ProcNum"].ToString(),false);
			long sheetNum=PIn.Long(dataRow["SheetNum"].ToString(),false);
			Sheet sheet=null;
			if(sheetNum!=0) {
				sheet=GetSheetForMenu(sheetNum,isCheckDb || !isSilent);
			}
			if(procNum!=0) {
				ProcStat procStat=PIn.Enum<ProcStat>(PIn.Int(dataRow["ProcStatus"].ToString()));
				if(procStat.In(ProcStat.C,ProcStat.EC,ProcStat.EO)
					|| PIn.Bool(dataRow["IsLocked"].ToString()))//takes care of locked group notes and invalidated (deleted and locked) procs
				{
					return EnumSkippedRow.Complete;
				}
				if(orthoProcLink!=null) {
					return EnumSkippedRow.LinkedToOrthoCase;
				}
				if(isCheckDb) {
					pd.Clear(EnumPdTable.ClaimProc,EnumPdTable.PaySplit,EnumPdTable.Procedure,EnumPdTable.ProcGroupItem);
				}
				DateTime dateProc=PIn.DateT(dataRow["ProcDate"].ToString());
				if(procStat.In(ProcStat.TP,ProcStat.TPi)) {
					dateProc=PIn.DateT(dataRow["DateEntryC"].ToString());
				}
				long codeNum=PIn.Long(dataRow["CodeNum"].ToString());
				//If a group note
				if(ProcedureCodes.GetStringProcCode(codeNum)==ProcedureCodes.GroupProcCode) {
					//2023-12-11-Jordan/Jason We don't think it's possible to hit this code
					//because GroupNotes have status of EC or "IsLocked", both of which kick out above.
					//But leaving it in place during refactor, just in case.
					pd.FillIfNeeded(EnumPdTable.Procedure,EnumPdTable.ProcGroupItem);
					//Block the user from deleting this group note if it is associated with completed procedures.
					List<long> listProcNums=pd.ListProcGroupItems.FindAll(x => x.GroupNum==procNum).Select(x => x.ProcNum).ToList();
					if(pd.ListProcedures.Any(x => x.ProcStatus.In(ProcStat.C,ProcStat.EO,ProcStat.EC) && listProcNums.Contains(x.ProcNum))) {
						return EnumSkippedRow.Complete;
					}
				}
				//Block the user from deleting this procedure if they don't have the ProcDelete permission.
				if(!Security.IsAuthorized(EnumPermType.ProcDelete,dateProc,isSilent)) {
					return EnumSkippedRow.Security;
				}
				//Check if there is an allocated payment to the TP proc or if the proc is attached to a preauth.
				if(procStat.In(ProcStat.TP,ProcStat.TPi)) {
					//Block the user from deleting this procedure if it is associated with a preauth claim and the user is trying to delete all procedures on the claim.
					pd.FillIfNeeded(EnumPdTable.ClaimProc);
					//Get the ProcNums for all of the selected rows in the grid.
					List<long> listProcNumsSelected=gridProg.SelectedTags<DataRow>().Select(x => PIn.Long(x["ProcNum"].ToString())).Where(x => x!=0).Distinct().ToList();
					//Get all ClaimNums that have a preauth claimproc for the procedure in question.
					List<long> listClaimNums=pd.ListClaimProcs.FindAll(x => x.ProcNum==procNum && x.ClaimNum!=0 && x.Status==ClaimProcStatus.Preauth).Select(x => x.ClaimNum).Distinct().ToList();
					//Loop through each preauth claim associated with the procedure in question.
					for(int i=0;i<listClaimNums.Count;i++) {
						//Get a list of all ProcNums that are associated with the claim in question.
						List<long> listProcNumsForClaim=pd.ListClaimProcs.FindAll(x => x.ClaimNum==listClaimNums[i] && x.ProcNum!=0).Select(x => x.ProcNum).Distinct().ToList();
						//Block the user if they are trying to delete all of the procedures associated with this claim.
						if(listProcNumsForClaim.Except(listProcNumsSelected).Count()==0) {
							return EnumSkippedRow.AttachedToPreauth;
						}
					}
				}
				//Block the user from deleting this procedure if it is associated with a paysplit.
				pd.FillIfNeeded(EnumPdTable.PaySplit);
				if(pd.ListPaySplits.Any(x => x.ProcNum==procNum)) {
					return EnumSkippedRow.Attached;
				}
				return EnumSkippedRow.None;
			}
			if(dataRow["RxNum"].ToString()!="0") {
				if(PIn.Enum<RxTypes>(dataRow["RxType"].ToString(),isEnumAsString:true)!=RxTypes.Rx) {
					//Users cannot delete rxpat where RxType is not an pdmp access log.
					return EnumSkippedRow.NoneButCannotDelete;
				}
				if(!Security.IsAuthorized(EnumPermType.RxEdit,isSilent)) {
					return EnumSkippedRow.RxSecurity;
				}
				return EnumSkippedRow.None;
			}
			if(sheet!=null && sheet.SheetType==SheetTypeEnum.ReferralLetter && sheet.DocNum!=0) {
				//As FormSheetFillEdit asks for its Delete. Its PDF goes with it, without a permission of its own.
				if(!Security.IsAuthorized(EnumPermType.SheetDelete,sheet.DateTimeSheet,suppressMsgBox:isSilent,suppressLockDateMessage:isSilent,0,-1,sheet.SheetDefNum,0)) {
					return EnumSkippedRow.SheetSecurity;
				}
				return EnumSkippedRow.None;
			}
			//Not a proc or a prescription
			return EnumSkippedRow.NoneButCannotDelete;
		}

		///<summary>Returns true if the 'Detach Lab Fee' menu item is applicable.</summary>
		private bool CanDetachLabFee(DataRow dataRow,bool isSilent) {
			if(!CultureInfo.CurrentCulture.Name.EndsWith("CA")) {//Canadian. en-CA or fr-CA
				return false;
			}
			if(dataRow["ProcNum"].ToString()=="0") {
				if(!isSilent) {
					MsgBox.Show(this,"Please select a lab procedure first.");
				}
				return false;
			}
			if(dataRow["ProcNumLab"].ToString()=="0") {
				if(!isSilent) {
					MsgBox.Show(this,"The selected procedure is not attached as a lab procedure.");
				}
				return false;
			}
			return true;
		}

		///<summary>Returns true if at least one appointment row is selected.</summary>
		private bool CanDisplayAppointment() {
			List<DataRow> listDataRowsSelected=gridProg.SelectedIndices.Where(x => x>-1 && x<gridProg.ListGridRows.Count)
				.Select(x => (DataRow)gridProg.ListGridRows[x].Tag).ToList();
			if(listDataRowsSelected.Any(x => x["AptNum"].ToString()!="0")) {
				return true;
			}
			return false;
		}

		///<summary>Returns true if the 'Print Routing Slip' menu item should be displayed.</summary>
		private bool CanDisplayRoutingSlip() {
			if(checkAudit.Checked) {
				return false;
			}
			return gridProg.SelectedIndices.Any(x => ((DataRow)gridProg.ListGridRows[x].Tag)["AptNum"].ToString()!="0");
		}

		///<summary>Returns true if at least one task is selected.</summary>
		private bool CanDisplayTask() {
			List<DataRow> listDataRowsSelected=gridProg.SelectedIndices.Where(x => x>-1 && x<gridProg.ListGridRows.Count)
				.Select(x => (DataRow)gridProg.ListGridRows[x].Tag).ToList();
			if(listDataRowsSelected.Any(x => x["TaskNum"].ToString()=="0")) {
				//Row selected is not a task.
				return false;
			}
			return true;
		}

		///<summary>Returns true if the 'Edit All' menu item is applicable to this row. For the procedures that can be edited, adds them to listProcsToEdit.</summary>
		private bool CanEditRow(DataRow dataRow,bool isCheckDb,bool isSilent,List<Procedure> listProcsToEdit) {
			PatientData pd=GetPdForMenu(isCheckDb,isSilent);
			if(checkAudit.Checked) {
				if(!isSilent) {
					MsgBox.Show(this,"Not allowed to edit procedures when in audit mode.");
				}
				return false;
			}
			long procNum=PIn.Long(dataRow["ProcNum"].ToString());
			if(procNum==0) {
				if(!isSilent) {
					MsgBox.Show(this,"Only procedures may be edited.");
				}
				return false;
			}
			if(isCheckDb){
				pd.Clear(EnumPdTable.Procedure);
			}
			pd.FillIfNeeded(EnumPdTable.Procedure);
			Procedure procedure=pd.ListProcedures.Find(x => x.ProcNum==procNum);
			if(procedure==null) {
				if(!isSilent) {
					MsgBox.Show(this,"Procedure does not exist.");
				}
				return false;
			}
			if(procedure.IsLocked) {
				if(!isSilent) {
					MsgBox.Show(this,"Locked procedures cannot be edited.");
				}
				return false;
			}
			listProcsToEdit.Add(procedure);
			return true;
		}

		///<summary>Returns true if the 'Group for Multi Visit' menu item is applicable.</summary>
		private bool CanGroupMultiVisit(DataRow dataRow,bool isCheckDb,bool isSilent) {
			PatientData pd=GetPdForMenu(isCheckDb,isSilent);
			long procNum=PIn.Long(dataRow["ProcNum"].ToString());
			if(procNum==0) {
				if(!isSilent) {
					MsgBox.Show(this,"Some of the selected items are not procedures.\r\n"
					+"Select only procedures and try again.");
				}
				return false;
			}
			long codeNum=PIn.Long(dataRow["CodeNum"].ToString());
			if(ProcedureCodes.GetStringProcCode(codeNum,doThrowIfMissing:false)==ProcedureCodes.GroupProcCode) {
				if(!isSilent) {
					MsgBox.Show(this,"Cannot create a multiple visit group with a group note.");
				}
				return false;
			}
			if(gridProg.SelectedTags<DataRow>().Count(x => x["ProcNum"].ToString()!="0")<2) {
				if(!isSilent) {
					MsgBox.Show(this,"At least two procedures must be selected to create a multiple visit group.");
				}
				return false;
			}
			if(isCheckDb){
				pd.Clear(EnumPdTable.ProcMultiVisit);
			}
			pd.FillIfNeeded(EnumPdTable.ProcMultiVisit);
			List<ProcMultiVisit> listProcMultiVisits=pd.ListProcMultiVisits.FindAll(x => x.ProcNum==procNum);
			if(listProcMultiVisits.Count>0) {
				if(!isSilent) {
					MsgBox.Show(this,"Some of the selected items belong to existing multiple visit groups.\r\n"
					+"Select only procedures which are not part of a multiple visit group and try again.\r\n"
					+"Consider ungrouping an existing group before adding new procedures to the group if needed.");
				}
				return false;
			}
			return true;
		}		
		
		///<summary>Returns true if the row can be put into a group note. Adds procedure to listProcsToGroup if it can be. listProceduresWithNote: the selected ones, when their notes are needed.</summary>
		private bool CanGroupRow(DataRow dataRow,bool isSilent,List<Procedure> listProceduresToGroup,bool isCheckDb,List<Procedure> listProceduresWithNote=null) {
			PatientData pd=GetPdForMenu(isCheckDb,isSilent);
			long procNum=PIn.Long(dataRow["ProcNum"].ToString());
			if(procNum==0) { //This is not a procedure.
				if(!isSilent) {
					MsgBox.Show(this,"You may only attach a group note to procedures.");
				}
				return false;
			}
			Procedure procedure=new Procedure();
			if(listProceduresWithNote!=null) {//The most recent procNote for the proc row is needed.  The main list pd.ListProcedures does not include procNotes.
				procedure=listProceduresWithNote.Find(x => x.ProcNum==procNum);
			}
			else {
				if(isCheckDb) {
					pd.Clear(EnumPdTable.Procedure);
				}
				pd.FillIfNeeded(EnumPdTable.Procedure);
				procedure=pd.ListProcedures.Find(x => x.ProcNum==procNum);
			}
			if(procedure==null) {
				return false;
			}
			//25.1: any status can be attached. Group notes, locked procedures and deleted or invalidated procedures still can't.
			string blockReason=GroupNotes.GetAttachBlockReason(procedure);
			if(blockReason!=null) {
				if(!isSilent) {
					MsgBox.Show(this,blockReason);
				}
				return false;
			}
			listProceduresToGroup.Add(procedure);
			return true;
		}

		///<summary>Returns true if the 'Print Day for Hospital' menu item is applicable. This method returns true if there is at least one completed procedure with the same date as the row.</summary>
		private bool CanPrintDay(DataRow dataRow,int rowIdx) {
			if(Plugins.HookMethod(this,"ControlChart.CanPrintDay_begin")) {
				return true;
			}
			if(PrefC.GetBool(PrefName.EasyHideHospitals)) {
				return false;
			}
			bool isCompletedProc(DataRow dataRowToCheck) {
				return PIn.Long(dataRowToCheck["ProcNum"].ToString())!=0 && PIn.Enum<ProcStat>(dataRowToCheck["ProcStatus"].ToString())==ProcStat.C;
			}
			if(isCompletedProc(dataRow)) {
				return true;
			}
			DateTime dateRow=PIn.Date(dataRow["ProcDate"].ToString()).Date;
			//Look at all the rows of the same date before this row.
			for(int i=rowIdx-1;i>=0;i--) {
				DataRow dataRowPrevious=(DataRow)gridProg.ListGridRows[i].Tag;
				DateTime datePreviousRow=PIn.Date(dataRowPrevious["ProcDate"].ToString());
				if(dateRow!=datePreviousRow) {
					break;
				}
				if(isCompletedProc(dataRowPrevious)) {
					return true;
				}
			}
			//Look at all the rows of the same date after this row.
			for(int i=rowIdx+1;i<gridProg.ListGridRows.Count;i++) {
				DataRow dataRowLater=(DataRow)gridProg.ListGridRows[i].Tag;
				DateTime dateLaterRow=PIn.Date(dataRowLater["ProcDate"].ToString()).Date;
				if(dateRow!=dateLaterRow) {
					break;
				}
				if(isCompletedProc(dataRowLater)) {
					return true;
				}
			}
			return false;//No completed procs found for this date.
		}

		///<summary>Returns true if the 'Print Routing Slip' menu item should be enabled.</summary>
		private bool CanPrintRoutingSlip(bool isSilent) {
			if(gridProg.SelectedIndices.Length==0) {
				if(!isSilent) {
					MsgBox.Show(this,"Please select an appointment first.");
				}
				return false;
			}
			if(checkAudit.Checked) {
				if(!isSilent) {
					MsgBox.Show(this,"Not allowed in audit mode.");
				}
				return false;
			}
			if(gridProg.SelectedIndices.Length!=1
				|| ((DataRow)gridProg.ListGridRows[gridProg.SelectedIndices[0]].Tag)["AptNum"].ToString()=="0") 
			{
				if(!isSilent) {
					MsgBox.Show(this,"Routing slips can only be printed for single appointments.");
				}
				return false;
			}
			return true;
		}

		///<summary>Returns true if the 'Ungroup for Multi Visit' menu item is applicable.</summary>
		private bool CanUngroupMultiVisit(DataRow dataRow,bool isCheckDb,bool isSilent) {
			PatientData pd=GetPdForMenu(isCheckDb,isSilent);
			long procNum=PIn.Long(dataRow["ProcNum"].ToString());
			if(procNum==0) {
				if(!isSilent) {
					MsgBox.Show(this,"Some of the selected items are not procedures.\r\n"
					+"Select only procedures and try again.");
				}
				return false;
			}
			if(isCheckDb) {
				pd.Clear(EnumPdTable.ProcMultiVisit);
			}
			pd.FillIfNeeded(EnumPdTable.ProcMultiVisit);
			List<ProcMultiVisit> listProcMultiVisits=pd.ListProcMultiVisits.FindAll(x => x.ProcNum==procNum);
			if(listProcMultiVisits.Count==0) {
				if(!isSilent) {
					MsgBox.Show(this,"Selected procedures are not part of multi visit group.");
				}
				return false;
			}
			return true;
		}

		/*
		///<summary>Displays all XVWeb images to the chart module for the patient selected and the thumbnails we have in our list.</summary>
		private void DisplayXVWebImages(long patNum) {
			if(InvokeRequired) {
				Invoke((Action)(() => DisplayXVWebImages(patNum)));
				return;
			}
			if(_listApteryxThumbnails==null || _patCur==null
				|| patNum!=_patCur.PatNum) //In case the patient was changed while we were downloading images
			{
				return;
			}
			long imageCatNum=PIn.Long(ProgramProperties.GetPropVal(Programs.GetProgramNum(ProgramName.XVWeb),XVWeb.ProgramProps.ImageCategory));
			if(tabControlImages.SelectedIndex>0 //any category except 'all'
				&& imageCatNum!=Defs.GetDefsForCategory(DefCat.ImageCats,true)[(int)_arrayListVisImageCats[tabControlImages.SelectedIndex-1]].DefNum) 
			{
				return;//if the currently selected tab is not for XVWeb
			}
			for(int i=listViewImages.Items.Count-1;i>=0;i--) {
				ApteryxImage imageTag=listViewImages.Items[i].Tag as ApteryxImage;
				if(imageTag!=null) {
					imageListThumbnails.Images.RemoveAt(i);
					listViewImages.Items.RemoveAt(i);
				}
			}
			lock(_apteryxLocker) {
				for(int i=0;i<_listApteryxThumbnails.Count;i++) {
					ApteryxImage imgCur=_listApteryxThumbnails[i].Image;
					imageListThumbnails.Images.Add(_listApteryxThumbnails[i].Thumbnail);
					ListViewItem item=new ListViewItem(imgCur.AcquisitionDate.ToShortDateString()+": "+imgCur.FormattedTeeth,imageListThumbnails.Images.Count-1);
					item.Tag=imgCur;
					listViewImages.Items.Add(item);
				}
			}
		}*/

		///<summary>Returns true if the row passed in should be displayed.  Otherwise; false.</summary>
		private bool DoesGridProgRowPassFilter(DataRow dataRow,List<ProcGroupItem> listProcGroupItems,List<long> listProcNums) {
			long procNum=PIn.Long(dataRow["ProcNum"].ToString());//increase code efficiency
			long patNum=PIn.Long(dataRow["PatNum"].ToString());//increase code efficiency
			if(procNum!=0) {//if this is a procedure 
				//if it's a group note and we are viewing by tooth number
				if(dataRow["ProcCode"].ToString()==ProcedureCodes.GroupProcCode && checkShowTeeth.Checked) {
					//A group note shows when one of its procedures is visible. 25.1: one with nothing attached shows whenever its date is in range.
					if(!GroupNotes.IsVisibleWithToothFilter(procNum,listProcGroupItems,listProcNums)) {
						return false;//don't show it in the grid
					}
				}
				else {//procedure or group note, not viewing by tooth number
					if(ShouldDisplayProc(dataRow)) {
						_listDataRowsProcsForGraphical.Add(dataRow);//show it in the graphical tooth chart
						//show it in the grid below
					}
					else {
						return false;//don't show it in the grid
					}
				}
			}
			else if(dataRow["CommlogNum"].ToString()!="0") {//if this is a commlog
				if(!checkComm.Checked) {
					return false;
				}
				if(!checkShowCommAuto.Checked
					&& Commlogs.IsAutomated(dataRow["commType"].ToString(),PIn.Enum<CommItemSource>(dataRow["CommSource"].ToString()))) //If this is an automated commlog.
				{
					return false;
				}
				if(!IsPatientNull() && patNum!=Pd.PatNum) {//if this is a different family member
					if(!checkCommFamily.Checked) {
						return false;
					}
					if(!checkCommSuperFamily.Checked && PrefC.GetBool(PrefName.ShowFeatureSuperfamilies)) {//Don't show super family members
						if(!Pd.ListPatients.Any(x => x.PatNum==patNum)) {//if this is a different super family member (outside family)
							return false;
						}
					}
				}
			}
			//ODHQ only - rows should only exist (have WebChatNums) if at HQ
			else if(dataRow["WebChatSessionNum"].ToString()!="0") {//if this is a web chat
				if(!checkComm.Checked) {
					return false;
				}
				if(patNum!=Pd.PatNum) {//if this is a different family member
					return false;
				}
			}
			else if(dataRow["RxNum"].ToString()!="0") {//if this is an Rx
				if(!checkRx.Checked) {
					return false;
				}
			}
			else if(dataRow["LabCaseNum"].ToString()!="0") {//if this is a LabCase
				if(!checkLabCase.Checked) {
					return false;
				}
			}
			else if(dataRow["TaskNum"].ToString()!="0") {//if this is a TaskItem
				if(!checkTasks.Checked) {
					return false;
				}
				if(!IsPatientNull() && patNum!=Pd.PatNum) {//if this is a different family member
					if(!checkCommFamily.Checked) { //uses same check box as commlog
						return false;
					}
				}
			}
			else if(dataRow["EmailMessageNum"].ToString()!="0") {//if this is an Email
				if(!checkEmail.Checked || ((HideInFlags)PIn.Int(dataRow["EmailMessageHideIn"].ToString())).HasFlag(HideInFlags.ChartProgNotes)) {
					return false;
				}
				EmailType type=(EmailType)PIn.Int(dataRow["EmailMessageHtmlType"].ToString());
				if(type==EmailType.Html) {
					//HTML emails can be massive.
					//GridOD controls will only display so many characters in the Note section so no need to waste time processing more than that limit.
					string noteLimited=dataRow["note"].ToString();
					if(!string.IsNullOrEmpty(noteLimited) && noteLimited.Length > GridOD.TEXT_LENGTH_LIMIT) {
						noteLimited=noteLimited.Substring(0,GridOD.TEXT_LENGTH_LIMIT);
					}
					dataRow["note"]=MarkupEdit.ConvertMarkupToPlainText(noteLimited);
				}
				else if(type==EmailType.RawHtml) {
					dataRow["note"]="Raw HTML Email";//user needs to double click to see contents. Currently no way to strip out all code.
				}
			}
			else if(dataRow["AptNum"].ToString()!="0") {//if this is an Appointment
				if(!checkAppt.Checked) {
					return false;
				}
			}
			else if(new[] { "SheetNum","EFormNum","FormPatNum","DocNum" }.Any(x => !dataRow[x].ToString().In("","0"))) {//a sheet, an eForm, a questionnaire or a chart letter: one box for all
				if(!checkSheets.Checked) {
					return false;
				}
			}
			if(_dateTimeShowStart.Year>1880 && PIn.Date(dataRow["ProcDate"].ToString()).Date<_dateTimeShowStart.Date) {
				return false;
			}
			if(_dateTimeShowEnd.Year>1880 && PIn.Date(dataRow["ProcDate"].ToString()).Date>_dateTimeShowEnd.Date) {
				return false;
			}
			return true;
		}		
		
		private void DrawProcGraphics(bool isPrinting=false) {
			ToothChartPainter.PaintProcedures(_toothChartRelay,ToothChartPaintProc.FromDataRows(_listDataRowsProcsForGraphical),_listToothInitialsCopy,
				ToothChartPaintOptions.ForChartModule(Pd.Patient,Pd.ListAppointments,isPrinting));
		}

		private void DrawOrthoHardware(){
			if(!checkOrthoGraphics.Checked){
				return;
			}
			FillOrthoDateIfNeeded();
			List<OrthoHardware> listOrthoHardwares=ToothChartPainter.GetChartModuleOrthoHardwares(Pd.ListOrthoHardwares,comboOrthoDate.GetSelected<DateTime>(),
				checkShowHidden.Checked);
			ToothChartPainter.PaintOrthoHardware(_toothChartRelay,listOrthoHardwares);
		}

		private void EasyHideClinicalData() {
			if(PrefC.GetBool(PrefName.EasyHideClinical)) {
				gridPtInfo.Visible=false;
				checkShowE.Visible=false;
				checkShowR.Visible=false;
				checkRx.Visible=false;
				checkComm.Visible=false;
				checkNotes.Visible=false;
				butShowNone.Visible=false;
				butShowAll.Visible=false;
				//panelEnterTx.Visible=false;//next line changes it, though
				radioEntryEC.Visible=false;
				radioEntryEO.Visible=false;
				radioEntryR.Visible=false;
				labelDx.Visible=false;
				listDx.Visible=false;
				labelPrognosis.Visible=false;
				comboPrognosis.Visible=false;
				return;
			}
			gridPtInfo.Visible=true;
			checkShowE.Visible=true;
			checkShowR.Visible=true;
			checkRx.Visible=true;
			checkComm.Visible=true;
			checkNotes.Visible=true;
			butShowNone.Visible=true;
			butShowAll.Visible=true;
			radioEntryEC.Visible=true;
			radioEntryEO.Visible=true;
			radioEntryR.Visible=true;
			labelDx.Visible=true;
			listDx.Visible=true;
			labelPrognosis.Visible=true;
			comboPrognosis.Visible=true;
		}

		private void FillChartViewsGrid(bool refreshViews=true) {
			if(IsPatientNull()) {
				butChartViewAdd.Enabled=false;
				butChartViewDown.Enabled=false;
				butChartViewUp.Enabled=false;
				gridChartViews.Enabled=false;
				return;
			}
			else {
				butChartViewAdd.Enabled=true;
				butChartViewDown.Enabled=true;
				butChartViewUp.Enabled=true;
				gridChartViews.Enabled=true;
			}
			gridChartViews.BeginUpdate();
			gridChartViews.Columns.Clear();
			GridColumn col=new GridColumn(Lan.g("TableChartViews","F#"),25);
			gridChartViews.Columns.Add(col);
			col=new GridColumn(Lan.g("TableChartViews","View"),50){ IsWidthDynamic=true };
			gridChartViews.Columns.Add(col);
			gridChartViews.ListGridRows.Clear();
			GridRow row;
			if(refreshViews) {
				DataValid.SetInvalid(InvalidType.DisplayFields);
			}
			_listChartViews=ChartViews.GetDeepCopy();
			for(int i=0;i<_listChartViews.Count;i++) {
				row=new GridRow();
				//assign hot keys F1-F12
				if(i<=11) {
					row.Cells.Add("F"+(i+1));
				}
				else {
					row.Cells.Add("");
				}
				row.Cells.Add(_listChartViews[i].Description);
				gridChartViews.ListGridRows.Add(row);
			}
			gridChartViews.EndUpdate();
		}

		///<summary>This method is used to set the Date Range filter start and stop dates based on either a custom date range or DatesShowing property of chart view.</summary>
		private void FillDateRange() {
			textShowDateRange.Text="";
			if(_dateTimeShowStart.Year>1880) {
				textShowDateRange.Text+=_dateTimeShowStart.ToShortDateString();
			}
			if(_dateTimeShowEnd.Year>1880 && _dateTimeShowStart!=_dateTimeShowEnd) {
				if(textShowDateRange.Text!="") {
					textShowDateRange.Text+="-";
				}
				textShowDateRange.Text+=_dateTimeShowEnd.ToShortDateString();
			}
			if(textShowDateRange.Text=="") {
				textShowDateRange.Text=Lan.g(this,"All Dates");
			}
		}

		///<summary>Gets run with each ModuleSelected.  Fills Dx, Prognosis, Priorities, ProcButtons, Date, and Image categories</summary>
		private void FillDxProcImage(bool refreshData=true) {
			//if(textDate.errorProvider1.GetError(textDate)==""){
			if(checkToday.Checked) {//textDate.Text=="" || 
				textDate.Text=DateTime.Today.ToShortDateString();
			}
			//}
			List<Def> listDefsChartGraphicColor=Defs.GetDefsForCategory(DefCat.ChartGraphicColors);
			List<Def> listDefsProcButtonCat=Defs.GetDefsForCategory(DefCat.ProcButtonCats,true);
			List<Def> listDefsDiagnosis=Defs.GetDefsForCategory(DefCat.Diagnosis,true);
			List<Def> listDefsPrognosis=Defs.GetDefsForCategory(DefCat.Prognosis,true);
			List<Def> listDefsTxPriorities=Defs.GetDefsForCategory(DefCat.TxPriorities,true);
			listDx.Items.Clear();
			for(int i=0;i<listDefsDiagnosis.Count();i++) {
				listDx.Items.Add(listDefsDiagnosis[i].ItemName,listDefsDiagnosis[i]);
			}
			int intSelectedPrognosis=comboPrognosis.SelectedIndex;//retain prognosis selection
			comboPrognosis.Items.Clear();
			comboPrognosis.Items.AddDefNone(Lan.g(this,"no prognosis"));
			comboPrognosis.Items.AddDefs(listDefsPrognosis);
			int intSelectedPriority=comboPriority.SelectedIndex;//retain current selection
			comboPriority.Items.Clear();
			comboPriority.Items.AddDefNone(Lan.g(this,"no priority"));//0
			comboPriority.Items.AddDefs(listDefsTxPriorities);
			if(intSelectedPrognosis>0 && intSelectedPrognosis<comboPrognosis.Items.Count) {
				comboPrognosis.SelectedIndex=intSelectedPrognosis;
			}
			else {
				comboPrognosis.SelectedIndex=0;
			}
			if(intSelectedPriority>0 && intSelectedPriority<comboPriority.Items.Count) {
				//set the selected to what it was before. Don't let the combo remember the old one, in case defs were just edited.
				comboPriority.SelectedIndex=intSelectedPriority;
			}
			else {
				comboPriority.SelectedIndex=0;
				//or just set to no priority
			}
			int intSelectedButtonCat=listButtonCats.SelectedIndex;
			listButtonCats.Items.Clear();
			listButtonCats.Items.Add(Lan.g(this,"Quick Buttons"));
			for(int i=0;i<listDefsProcButtonCat.Count();i++) {
				listButtonCats.Items.Add(listDefsProcButtonCat[i].ItemName,listDefsProcButtonCat[i]);
			}
			if(intSelectedButtonCat<listButtonCats.Items.Count) {
				listButtonCats.SelectedIndex=intSelectedButtonCat;
			}
			if(listButtonCats.SelectedIndex==-1	&& listButtonCats.Items.Count>0) {
				listButtonCats.SelectedIndex=0;
			}
			FillProcButtons(refreshData);
			int intSelectedImageTab=tabControlImages.SelectedIndex;//retains current selection
			//for(int i=tabControlImages.TabPages.Count-1;i>=0;i--){//backward to remove from end
			for(int i=0;i<tabControlImages.TabPages.Count;i++) {
				LayoutManager.Remove(tabControlImages.TabPages[i]);
			}
			tabControlImages.TabPages.Clear();
			//}
			UI.TabPage tabPage;
			tabPage=new UI.TabPage();
			tabPage.Text=Lan.g(this,"All");
			LayoutManager.Add(tabPage,tabControlImages);
			_listDefNumsVisImageCats=new List<long>();
			List<Def> listDefsImageCat=Defs.GetDefsForCategory(DefCat.ImageCats,true);
			for(int i=0;i<listDefsImageCat.Count;i++) {
				if(listDefsImageCat[i].ItemValue.Contains("X")) {//if tagged to show in Chart
					_listDefNumsVisImageCats.Add(listDefsImageCat[i].DefNum);
					tabPage=new UI.TabPage();
					tabPage.Text=listDefsImageCat[i].ItemName;
					LayoutManager.Add(tabPage,tabControlImages);
				}
			}
			if(intSelectedImageTab<tabControlImages.TabPages.Count) {
				tabControlImages.SelectedIndex=intSelectedImageTab;
			}
			panelTPdark.BackColor=listDefsChartGraphicColor[0].ItemColor;
			panelCdark.BackColor=listDefsChartGraphicColor[1].ItemColor;
			panelECdark.BackColor=listDefsChartGraphicColor[2].ItemColor;
			panelEOdark.BackColor=listDefsChartGraphicColor[3].ItemColor;
			panelRdark.BackColor=listDefsChartGraphicColor[4].ItemColor;
			panelTPlight.BackColor=listDefsChartGraphicColor[5].ItemColor;
			panelClight.BackColor=listDefsChartGraphicColor[6].ItemColor;
			panelEClight.BackColor=listDefsChartGraphicColor[7].ItemColor;
			panelEOlight.BackColor=listDefsChartGraphicColor[8].ItemColor;
			panelRlight.BackColor=listDefsChartGraphicColor[9].ItemColor;
	 }

		///<summary>Gets run on ModuleSelected and each time a different images tab is selected. The entries show at once; their small pictures come from the background (SPEED step 3), missing ones are made first.</summary>
		private void FillImages() {
			_pictureLoaderThumbnails??=new PictureLoader<Bitmap>(new WindowsFormsSynchronizationContext());
			_pictureLoaderThumbnails.Cancel();//those of the last patient or tab
			_listImageInfos=new List<ImageInfo>();
			_imagesShown=_chartModuleData?.ImagesKey??"";
			listViewImages.Items.Clear();
			for(int i=0;i<imageListThumbnails.Images.Count;i++){
				imageListThumbnails.Images[i].Dispose();
			}
			imageListThumbnails.Images.Clear();
			if(PrefC.AtoZfolderUsed==DataStorageType.InDatabase) {
				//Don't show any images if there is no document path.
				return;
			}
			if(IsPatientNull()) {
				return;
			}
			if(IsReadThroughApi ? !IsFolderUsed() : string.IsNullOrEmpty(_patFolder)) {
				return;
			}
			if(!panelImages.Visible) {
				return;
			}
			if(IsReadThroughApi && Pd.ListDocuments==null) {//READS-CHART: the tab was just opened; they are drawn when they are here
				_imagesShown="";
				ChartLook();
				return;
			}
			Pd.FillIfNeeded(EnumPdTable.Mount,EnumPdTable.Document);
			for(int i=0;i<Pd.ListMounts.Count;i++) {
				if(!_listDefNumsVisImageCats.Contains(Pd.ListMounts[i].DocCategory)){
					continue;//category doesn't show in chart
				}
				if(tabControlImages.SelectedIndex>0) {//any category except 'all'
					if(Pd.ListMounts[i].DocCategory!=_listDefNumsVisImageCats[tabControlImages.SelectedIndex-1]){
						continue;//not in current category
					}
				}
				ImageInfo imageInfo=new ImageInfo();
				imageInfo.MountNum=Pd.ListMounts[i].MountNum;
				imageInfo.DateCreated=Pd.ListMounts[i].DateCreated;
				_listImageInfos.Add(imageInfo);
			}
			for(int i=0;i<Pd.ListDocuments.Count;i++) {
				if(Pd.ListDocuments[i].MountItemNum>0){
					continue;//skip images attached to mounts
				}
				if(!_listDefNumsVisImageCats.Contains(Pd.ListDocuments[i].DocCategory)){
					continue;//category doesn't show in chart
				}
				if(tabControlImages.SelectedIndex>0) {//any category except 'all'
					if(Pd.ListDocuments[i].DocCategory!=_listDefNumsVisImageCats[tabControlImages.SelectedIndex-1]){
						continue;//not in current category
					}
				}
				ImageInfo imageInfo=new ImageInfo();
				imageInfo.DocNum=Pd.ListDocuments[i].DocNum;
				imageInfo.DateCreated=Pd.ListDocuments[i].DateCreated;
				_listImageInfos.Add(imageInfo);
			}
			_listImageInfos=_listImageInfos.OrderBy(x=>x.DateCreated).ToList();
			Lazy<string> lazyPatFolder=new Lazy<string>(_patFolder??"");
			if(IsReadThroughApi && _patFolder=="") {//READS-CHART: found in the background, with the first picture
				Patient patient=Pd.Patient.Copy();//its folder is made, and named, when it has none
				lazyPatFolder=new Lazy<string>(() => ImageStore.GetPatientFolder(patient,ImageStore.GetPreferredAtoZpath()));
			}
			List<Func<System.Threading.CancellationToken,Bitmap>> listLoads=new List<Func<System.Threading.CancellationToken,Bitmap>>();
			_=imageListThumbnails.Handle;//made now, so that the list copies each picture: the originals are disposed
			using Bitmap bitmapComing=new Bitmap(100,100);//empty until the small picture is there
			for(int i=0;i<_listImageInfos.Count;i++){
				string text;
				if(_listImageInfos[i].DocNum>0){
					Document document=Pd.ListDocuments.Find(x=>x.DocNum==_listImageInfos[i].DocNum).Copy();
					text=document.DateCreated.ToShortDateString()+": "+document.Description;
					listLoads.Add(x => Documents.GetThumbnail(document,lazyPatFolder.Value));
				}
				else{//mount
					Mount mount=Pd.ListMounts.Find(x=>x.MountNum==_listImageInfos[i].MountNum);
					text=mount.DateCreated.ToShortDateString()+": "+mount.Description;
					long mountNum=mount.MountNum;
					listLoads.Add(x => Mounts.GetThumbnail(mountNum,lazyPatFolder.Value));
				}
				imageListThumbnails.Images.Add(bitmapComing);
				listViewImages.Items.Add(new ListViewItem(text,i));
			}
			_pictureLoaderThumbnails.Start(listLoads,(i,bitmap,ex) => {
				if(ex!=null) {//the entry stays without its small picture
					Logger.LogToPath("A small picture could not be loaded: "+ex.GetType().Name,LogPath.Threads,LogPhase.Unspecified);
					return;
				}
				using(bitmap)
				using(Bitmap bitmapSized=new Bitmap(bitmap,imageListThumbnails.ImageSize)) {//the list takes only its own size here; a small picture is that size, unless its file came from elsewhere
					imageListThumbnails.Images[i]=bitmapSized;
				}
				listViewImages.Invalidate();
			});
			//DisplayXVWebImages(_patCur.PatNum);	
		}

		private void FillListPriorities() {
			listPriorities.Items.Clear();
			listPriorities.Items.Add(Lan.g("ContrChart","No Priority"));
			List<Def> listDefs=Defs.GetDefsForCategory(DefCat.TxPriorities,true);
			for(int i=0;i<listDefs.Count();i++) {
				listPriorities.Items.Add(listDefs[i].ItemName,listDefs[i]);
			}
		}

		private void fillPanelQuickButtons(bool refreshData=true) {
			panelQuickButtons.BeginUpdate();
			panelQuickButtons.ListODPanelItems.Clear();
			if(IsReadThroughApi) {
				_listProcButtonQuicks??=new List<ProcButtonQuick>();
				if(refreshData) {
					ChartLook();//READS-CHART: when somebody changed them, they come
				}
			}
			else if(refreshData || _listProcButtonQuicks==null) {
				_listProcButtonQuicks=ProcButtonQuicks.GetAll();
			}
			_listProcButtonQuicks.Sort(ProcButtonQuicks.sortYX);
			ODPanelItem panelItem;
			for(int i=0;i<_listProcButtonQuicks.Count;i++) {
				panelItem=new ODPanelItem();
				panelItem.Text=_listProcButtonQuicks[i].Description;
				panelItem.YPos=_listProcButtonQuicks[i].YPos;
				panelItem.ItemOrder=i;
				panelItem.ItemType=(_listProcButtonQuicks[i].IsLabel?ODPanelItemType.Label:ODPanelItemType.Button);
				panelItem.Tags.Add(_listProcButtonQuicks[i]);
				panelQuickButtons.ListODPanelItems.Add(panelItem);
			}
			panelQuickButtons.EndUpdate();
		}

		private void FillProcButtons(bool refreshData=true) {
			listViewButtons.Items.Clear();
			imageListProcButtons.Images.Clear();
			panelQuickButtons.Visible=false;
			if(listButtonCats.SelectedIndex==-1) {
				_procButtonArray=new ProcButton[0];
				return;
			}
			if(listButtonCats.SelectedIndex==0) {
				panelQuickButtons.Visible=true;
				LayoutManager.MoveLocation(panelQuickButtons,listViewButtons.Location);
				LayoutManager.MoveSize(panelQuickButtons,listViewButtons.Size);
				fillPanelQuickButtons(refreshData);
				_procButtonArray=new ProcButton[0];
				return;
			}
			if(refreshData) {
				ProcButtons.RefreshCache();
			}
			Def defButtonCatSelected=listButtonCats.GetSelected<Def>();//Will not be null if 'Quick Buttons' is selected due to above if statement
			List<long> listDefNumsProcButton=Defs.GetDefsForCategory(DefCat.ProcButtonCats,true).Select(x => x.DefNum).ToList();
			if(!listDefNumsProcButton.Contains(defButtonCatSelected.DefNum)) {
				MsgBox.Show(this,"The Procedue Button Category has been hidden.");
				ModuleSelected(Pd.PatNum);
				return;
			}
			_procButtonArray=ProcButtons.GetForCat(defButtonCatSelected.DefNum);
			ListViewItem listViewItems;
			for(int i=0;i<_procButtonArray.Length;i++) {
				if(_procButtonArray[i].ButtonImage!="") {
					//image keys are simply the ProcButtonNum
					imageListProcButtons.Images.Add(_procButtonArray[i].ProcButtonNum.ToString(),PIn.Bitmap(_procButtonArray[i].ButtonImage));
				}
				listViewItems=new ListViewItem(new string[] {_procButtonArray[i].Description},_procButtonArray[i].ProcButtonNum.ToString());
				listViewButtons.Items.Add(listViewItems);
			}
	 }

		private void FillToothChart(bool retainSelection) {
			if(IsPatientNull()) {
				FillToothChart(retainSelection,DateTime.Today);
				return;
			}
			FillToothChart(retainSelection,_listDateTimesProcedures[trackToothProcDates.Value]);
		}

		///<summary>This is, of course, called when module refreshed.  But it's also called when user sets missing teeth or tooth movements.  In that case, the Progress notes are not refreshed, so it's a little faster.  This also fills in the movement amounts.</summary>
		private void FillToothChart(bool retainSelection,DateTime dateLimit) {
			//Cursor=Cursors.WaitCursor;//Jordan 12/2022 This was just causing annoying flickering.
			ToothChartView_ResetIfOtherPatient();
			_toothChartRelay.BeginUpdate();
			_toothChartRelay.SetOrthoMode(checkOrthoMode.Checked);
			ToothNumberingNomenclature toothNumberingNomenclature=(ToothNumberingNomenclature)PrefC.GetInt(PrefName.UseInternationalToothNumbers);
			if(checkOrthoMode.Checked && toothNumberingNomenclature==ToothNumberingNomenclature.Universal){
				_toothChartRelay.SetToothNumberingNomenclature(ToothNumberingNomenclature.Palmer);
			}
			else{
				_toothChartRelay.SetToothNumberingNomenclature(toothNumberingNomenclature);
			}
			List<Def> listDefsChartGraphicColor=Defs.GetDefsForCategory(DefCat.ChartGraphicColors);
			_toothChartRelay.ColorBackgroundMain=listDefsChartGraphicColor[10].ItemColor;
			_toothChartRelay.ColorText=listDefsChartGraphicColor[11].ItemColor;
			_toothChartRelay.ColorTextHighlightFore=listDefsChartGraphicColor[12].ItemColor;
			_toothChartRelay.ColorTextHighlightBack=listDefsChartGraphicColor[13].ItemColor;
			//remember which teeth were selected
			List<string> listTeethSelected=new List<string>(_toothChartRelay.SelectedTeeth);
			_toothChartRelay.ResetTeeth();
			if(IsPatientNull()) {
				_toothChartRelay.EndUpdate();
				Observations_PaintPending();//SCRIBE-2b: nobody's lines
				FillTextBelow(null);
				FillMovementsAndHidden();
				//Cursor=Cursors.Default;
				return;
			}
			//primary teeth need to be set before resetting selected teeth, because some of them might be primary.
			//primary teeth also need to be set before initial list so that we can set a primary tooth missing.
			ToothChartPainter.PaintPrimaryTeeth(_toothChartRelay,Pd.ListToothInitials);
			if(checkShowTeeth.Checked || retainSelection) {
				for(int i=0;i<listTeethSelected.Count;i++) {
					_toothChartRelay.SetSelected(listTeethSelected[i],true);
				}
			}
			DataTable table=Pd.TableProgNotes.Copy();
			List<long> listProcNumsTreatPlans=null;
			if(checkTreatPlans.Checked) {
				//filter list of DataRows to only include completed work and work for the selected treatment plans
				listProcNumsTreatPlans=gridTreatPlans.SelectedIndices.SelectMany(x => _listTreatPlans[x].ListProcTPs).Select(x => x.ProcNumOrig).ToList();
			}
			_listDataRowsProcsForGraphical=ToothChartPainter.GetChartModuleRows(table,listProcNumsTreatPlans,_listDataRowsProcsOrig,dateLimit,
				out _listDataRowsProcsSkipped);
			FillTextBelow(_listDataRowsProcsForGraphical);//the same list the chart paints, so the strip follows the slider and the view's filters
			_listToothInitialsCopy=ToothChartPainter.GetChartModuleToothInitials(Pd.ListToothInitials,_listDataRowsProcsSkipped,_listDataRowsProcsForGraphical,
				dateLimit);
			ToothChartPainter.PaintToothInitials(_toothChartRelay,_listToothInitialsCopy);
			DrawProcGraphics();
			DrawOrthoHardware();
			_toothChartRelay.EndUpdate();
			Observations_PaintPending();//SCRIBE-2b: what was dictated and waits, at half strength, on screen only
			FillMovementsAndHidden();
			//By firing this event here, we propogate any charted procs/missing/movements immediately to the Patient Dashboard.  FillToothChart() is always
			//called via FillProgNotes() when ModuleSelected() is invoked, therefore, this event will fire when ModuleSelected() is called.  By only 
			//firing this event here, we avoid duplicate events.
			PatientDashboardDataEventArgs patientDashboardDataEventArgs=new PatientDashboardDataEventArgs();
			//The chart's image is made only when a Patient Dashboard is shown to take it (DashToothChart.SetData is its only reader); a dashboard
			//that opens later makes its own (DashToothChart.RefreshData). The WPF chart makes it in the background, so the refill does not wait for
			//its software render, and the dashboard shows it when it arrives (TC-3b: UserControlDashboard, ToothChartDashboardWait). The other engines
			//give no request and make it here, as before.
			if(dateLimit==DateTime.Today && FormOpenDental.IsDashboardVisible && !OpenPmsDentalBusiness.Api.PatientsArea.DashboardReads.IsOn()) {
				try {
					patientDashboardDataEventArgs.ImageToothChartRequest=_toothChartRelay.RequestBitmapInBackground();
					if(patientDashboardDataEventArgs.ImageToothChartRequest==null) {
						patientDashboardDataEventArgs.ImageToothChart=_toothChartRelay.GetBitmap();
					}
				}
				catch(Exception ex) {
					ex.DoNothing();//Failing to get the toothchart bitmap would only mean being unable to update the Patient Dashboard.  Since this is a fairly
					//rare exception, we can consider this to be not important enough to crash the program; the next module refresh should update the view.
				}
			}
			patientDashboardDataEventArgs.Pat=Pd.Patient;
			patientDashboardDataEventArgs.Fam=Pd.Family;
			patientDashboardDataEventArgs.ListAppts=Pd.ListAppointments;
			patientDashboardDataEventArgs.ListBenefits=Pd.ListBenefits;
			patientDashboardDataEventArgs.ListDocuments=Pd.ListDocuments;
			patientDashboardDataEventArgs.ListInsPlans=Pd.ListInsPlans;
			patientDashboardDataEventArgs.ListInsSubs=Pd.ListInsSubs;
			patientDashboardDataEventArgs.ListPatPlans=Pd.ListPatPlans;
			patientDashboardDataEventArgs.ListPlannedAppts=patientDashboardDataEventArgs.ExtractPlannedAppts(Pd.Patient,Pd.TablePlannedAppts);
			patientDashboardDataEventArgs.ListToothInitials=Pd.ListToothInitials;
			patientDashboardDataEventArgs.PatNote=Pd.PatientNote;
			patientDashboardDataEventArgs.SuperFamHead=Pd.PatientSuperFamHead;
			patientDashboardDataEventArgs.TableProgNotes=Pd.TableProgNotes;
			ODEvent.Fire(ODEventType.ModuleSelected,patientDashboardDataEventArgs);
			//Cursor=Cursors.Default;
		}

		///<summary>The TextBelow strip under the date slider (paint type TextBelow, Open Dental 26.2; TC-5): the paint texts of the TextBelow
		///procedures in listDataRows, the rows the chart paints, of any treatment area (ToothChartPainter.GetTextBelowStripText). Hidden when there is
		///none; when that changes, the control under the slider gets its room back or makes room again (LayoutTextBelow).</summary>
		private void FillTextBelow(List<DataRow> listDataRows) {
			if(textTextBelow.SetProcedures(listDataRows)) {
				LayoutTextBelow();
				return;
			}
			SetTextBelowVisible();//SetProcedures shows the strip whenever it has text; a layout without the slider keeps it hidden.
		}

		private void FillTrackSlider() {
			Play_Stop();//another patient, or other rows
			//This method can be called from many places and it would be annoying to the user if their slider always reset to today's date, so allow retaining selection.
			DateTime dateShown=_isRedrawLight && _listDateTimesProcedures!=null && trackToothProcDates.Value<_listDateTimesProcedures.Count ? _listDateTimesProcedures[trackToothProcDates.Value] : DateTime.Today;
			trackToothProcDates.Minimum=0;
			//FillToothChart is called after FillTrackSlider.  We don't need to fire the ValueChanged event, otherwise it calls FillToothChart unnecessarily
			trackToothProcDates.ValueChanged-=trackToothProcDates_ValueChanged;
			trackToothProcDates.Value=0;
			List<string> listProcNumStrsOrig=_listDataRowsProcsOrig.Select(y => y["ProcNum"].ToString()).ToList();
			//Fill the list of unique procedure dates with the new values found in the ProgNotes data table.
			//The proc dates can include TP, Completed, and Scheduled dates.  Each of these dates are significant in the patients history (visually).
			_listDateTimesProcedures=Pd.TableProgNotes.Select().Where(x => listProcNumStrsOrig.Contains(x["ProcNum"].ToString()))
				.SelectMany(x => new[] { x["DateTP"].ToString(),x["DateEntryC"].ToString(),((DateTime)x["ProcDate"]).ToShortDateString() }.Distinct())
				.Concat(new[] { DateTime.Today.ToShortDateString() })
				.Distinct()
				.Where(x => x!=DateTime.MinValue.ToShortDateString())
				.Select(x => PIn.Date(x))
				.OrderBy(x => x)
				.ToList();
			trackToothProcDates.Maximum=_listDateTimesProcedures.Count()-1;
			int indexShown=_listDateTimesProcedures.IndexOf(dateShown);
			trackToothProcDates.Value=indexShown>=0 ? indexShown : _listDateTimesProcedures.FindIndex(x => x==DateTime.Today);//Default to today's date which is guaranteed to be in our track bar
			trackToothProcDates.ValueChanged+=trackToothProcDates_ValueChanged;//Add the ValueChanged event handler back after setting the track bar value
			textToothProcDate.Text=_listDateTimesProcedures[trackToothProcDates.Value].ToShortDateString();
			Play_Enable();
		}

		private void AuditTreatPlans(long patNum,TreatPlanType treatPlanType) {
			TreatPlansL.ShowNotInStep(gridTreatPlans,TreatPlans.AuditPlans(patNum,treatPlanType));
		}

		private void FillTreatPlans() {
			gridTreatPlans.BeginUpdate();
			gridTreatPlans.Columns.Clear();
			gridTreatPlans.Columns.Add(new GridColumn(Lan.g("ChartTPList","Status"),50));
			gridTreatPlans.Columns.Add(new GridColumn(Lan.g("ChartTPList","Heading"),60){ IsWidthDynamic=true });
			gridTreatPlans.Columns.Add(new GridColumn(Lan.g("ChartTPList","Procs"),50,HorizontalAlignment.Center));
			gridTreatPlans.ListGridRows.Clear();
			if(IsPatientNull() || !checkTreatPlans.Checked) {
				gridTreatPlans.EndUpdate();
				return;
			}
			if(IsReadThroughApi) {
				TakeTreatPlans();
			}
			else {
				_listProcedures=null;
				_listProceduresTPs=null;
				FillTreatPlanProcedures();
				_listTreatPlans=TreatPlans.GetAllCurrentForPat(Pd.PatNum);
			}
			GridRow row;
			List<TreatPlanAttach> listTreatPlanAttaches=GetTreatPlanAttaches();
			for(int i=0;i<_listTreatPlans.Count;i++) {
				row=new GridRow();
				row.Cells.Add(_listTreatPlans[i].TPStatus.ToString());
				row.Cells.Add(_listTreatPlans[i].Heading);
				//if(_listTreatPlans[i].ResponsParty!=0) {
				//	//This should never be used for Active or Inactive treatment plans. Saved TPs only.
				//	str+="\r\n"+Lan.g(this,"Responsible Party: ")+Patients.GetLim(_listTreatPlans[i].ResponsParty).GetNameLF();
				//}
				row.Cells.Add(listTreatPlanAttaches.FindAll(x=>x.TreatPlanNum==_listTreatPlans[i].TreatPlanNum).Count.ToString());
				row.Tag=listTreatPlanAttaches.FindAll(x => x.TreatPlanNum==_listTreatPlans[i].TreatPlanNum);
				gridTreatPlans.ListGridRows.Add(row);
			}
			gridTreatPlans.EndUpdate();
			gridTreatPlans.SetSelected(0,true);
		}

		///<summary>Calls FillTpProcData and FillTpProcDisplay as well as showing checkTreatPlans and filling the priority list.</summary>
		private void FillTpProcs() {
			if(!checkTreatPlans.Checked) {
				return;
			}
			FillGridTpProcs();
		}

		private class ProcNumToLabs {
			public long ProcNumLab;
			public List<Procedure> listLabs;
		}
		
		/// <summary>Could be filled with procs from more than one TP.</summary>
		private void FillGridTpProcs() {
			List<long> listTreatPlanNumsSelected=new List<long>();
			List<TpRow> listTpRows=new List<TpRow>();
			#region FillTpProcData
			for(int i=0;i<gridTreatPlans.SelectedIndices.Length;i++) {
				long treatPlanNum=_listTreatPlans[gridTreatPlans.SelectedIndices[i]].TreatPlanNum;
				listTreatPlanNumsSelected.Add(treatPlanNum);
				List<TreatPlanAttach> listTreatPlanAttaches=(List<TreatPlanAttach>)gridTreatPlans.ListGridRows[gridTreatPlans.SelectedIndices[i]].Tag;
				List<Procedure> listProceduresTPAll=GetProceduresOnPlan(listTreatPlanAttaches.Select(x => x.ProcNum).ToList());
				List<Procedure> listProceduresTp=listProceduresTPAll.FindAll(x => x.ProcNumLab==0);//get all regular procedures/non-atatched labs
				List<ProcNumToLabs> listProcNumToLabss=listProceduresTPAll.FindAll(x => x.ProcNumLab!=0)
					.GroupBy(x => x.ProcNumLab, (key, group) => new ProcNumToLabs{ProcNumLab = key, listLabs = group.ToList()}).ToList();
				List<Procedure> listProceduresTPSorted=listProceduresTp
					.OrderBy(x => Defs.GetOrder(DefCat.TxPriorities,listTreatPlanAttaches.FirstOrDefault(y => y.ProcNum==x.ProcNum).Priority)<0)
					.ThenBy(x => Defs.GetOrder(DefCat.TxPriorities,listTreatPlanAttaches.FirstOrDefault(y => y.ProcNum==x.ProcNum).Priority))
					.ThenBy(x => Tooth.ToInt(x.ToothNum))
					.ThenBy(x => x.ProcDate).ToList();
				List<Procedure> listProceduresForTP= new List<Procedure>();
				for(int k=0;k<listProceduresTPSorted.Count;k++) {
					listProceduresForTP.Add(listProceduresTPSorted[k]);
					ProcNumToLabs procNumToLabs=listProcNumToLabss.FirstOrDefault(x => x.ProcNumLab==listProceduresTPSorted[k].ProcNum);
					if(procNumToLabs==null) {
						continue;
					}
					listProceduresForTP.AddRange(procNumToLabs.listLabs);
				}
				List<ProcTP> listProcTPs=new List<ProcTP>();
				TpRow tpRow;
				for(int j=0;j<listProceduresForTP.Count;j++) {
					tpRow=new TpRow();
					//Fill TpRow object with information.
					tpRow.Priority=Defs.GetName(DefCat.TxPriorities,listTreatPlanAttaches.FirstOrDefault(x => x.ProcNum==listProceduresForTP[j].ProcNum).Priority);
					tpRow.Tth=Tooth.Display(listProceduresForTP[j].ToothNum);
					if(ProcedureCodes.GetProcCode(listProceduresForTP[j].CodeNum).TreatArea==TreatmentArea.Surf) {
						tpRow.Surf=GetSurfOnPlan(listProceduresForTP[j]);
					}
					else if(ProcedureCodes.GetProcCode(listProceduresForTP[j].CodeNum).TreatArea==TreatmentArea.Sextant) {
						tpRow.Surf=Tooth.GetSextant(listProceduresForTP[j].Surf,(ToothNumberingNomenclature)PrefC.GetInt(PrefName.UseInternationalToothNumbers));
					}
					else {
						tpRow.Surf=listProceduresForTP[j].Surf; //I think this will properly allow UR, L, etc.
					}
					tpRow.Code=ProcedureCodes.GetProcCode(listProceduresForTP[j].CodeNum).ProcCode;//returns new ProcedureCode if not found
					string descript=ProcedureCodes.GetLaymanTerm(listProceduresForTP[j].CodeNum);
					if(listProceduresForTP[j].ToothRange!="") {
						descript+=" #"+Tooth.DisplayRange(listProceduresForTP[j].ToothRange);
					}
					tpRow.Description=descript;
					if(CultureInfo.CurrentCulture.Name.EndsWith("CA") && listProceduresForTP[j].ProcNumLab!=0) {//for canada lab fees
							tpRow.Description=$"^ ^ {descript}";
					}
					tpRow.ColorText=Defs.GetColorForText(DefCat.TxPriorities,listTreatPlanAttaches.FirstOrDefault(y => y.ProcNum==listProceduresForTP[j].ProcNum).Priority);
					Procedure procedure=listProceduresForTP[j];
					ProcTP procTP=new ProcTP();//dummy ProcTP for local list listProcTPsCur, used as the tag on this TP grid row
					procTP.PatNum=Pd.PatNum;
					procTP.TreatPlanNum=treatPlanNum;
					procTP.ProcNumOrig=procedure.ProcNum;
					procTP.ItemOrder=i;
					procTP.Priority=listTreatPlanAttaches.FirstOrDefault(x => x.ProcNum==procedure.ProcNum).Priority;
					procTP.ToothNumTP=Tooth.Display(procedure.ToothNum);
					if(ProcedureCodes.GetProcCode(procedure.CodeNum).TreatArea==TreatmentArea.Surf) {
						procTP.Surf=GetSurfOnPlan(procedure);
					}
					else {
						procTP.Surf=procedure.Surf;//for UR, L, etc.
					}
					procTP.ProcCode=ProcedureCodes.GetStringProcCode(procedure.CodeNum);
					procTP.Descript=TextFit.AtWord(tpRow.Description,ColumnWidths.Get<ProcTP>(nameof(ProcTP.Descript)));
					procTP.Prognosis=tpRow.Prognosis;
					procTP.Dx=tpRow.Dx;
					listProcTPs.Add(procTP);
					tpRow.Tag=procTP;
					listTpRows.Add(tpRow);
				}
				_listTreatPlans[gridTreatPlans.SelectedIndices[i]].ListProcTPs=listProcTPs;
			}
			#endregion FillTpProcData
			gridTpProcs.BeginUpdate();
			gridTpProcs.Columns.Clear();
			gridTpProcs.Columns.Add(new GridColumn(Lan.g("TableTP","Priority"),50));
			gridTpProcs.Columns.Add(new GridColumn(Lan.g("TableTP","Tth"),35));
			gridTpProcs.Columns.Add(new GridColumn(Lan.g("TableTP","Surf"),46));
			gridTpProcs.Columns.Add(new GridColumn(Lan.g("TableTP","Code"),50));
			gridTpProcs.Columns.Add(new GridColumn(Lan.g("TableTP","Description"),50){ IsWidthDynamic=true });
			gridTpProcs.ListGridRows.Clear();
			if(IsPatientNull() || listTreatPlanNumsSelected==null || gridTreatPlans.ListGridRows.Count==0) {
				gridTpProcs.EndUpdate();
				return;
			}
			GridRow row;
			for(int i=0;i<listTreatPlanNumsSelected.Count;i++) {
				row=new GridRow();
				if(listTreatPlanNumsSelected.Count>1) {
					row.Cells.Add("");
					row.Cells.Add("");
					row.Cells.Add("");
					row.Cells.Add("");
					row.Cells.Add(_listTreatPlans.FindAll(x => x.TreatPlanNum==listTreatPlanNumsSelected[i]).DefaultIfEmpty(new TreatPlan() { Heading="" }).FirstOrDefault().Heading);
					row.Bold=true;
					row.ColorLborder=Color.FromArgb(102,102,122);//from odGrid painting logic
					row.ColorBackG=Color.FromArgb(224,223,227);//from odGrid painting logic
					gridTpProcs.ListGridRows.Add(row);
					row=new GridRow();
				}
				List<TpRow> listTpRowsForTreatPlan=listTpRows.FindAll(x=>((ProcTP)x.Tag).TreatPlanNum==listTreatPlanNumsSelected[i]);
				//if there is another treatment plan after this one, add a row with just the TP Header and a bold lower line
				if(i<gridTreatPlans.SelectedIndices.Length-1 && listTpRowsForTreatPlan.Count>0) {
					listTpRowsForTreatPlan[listTpRowsForTreatPlan.Count-1].ColorLborder=Color.FromArgb(102,102,122);
				}
				for(int j=0;j<listTpRowsForTreatPlan.Count();j++) {
					ProcTP procTp=new ProcTP();
					if(listTpRowsForTreatPlan[j].Tag!=null) {
						procTp=(ProcTP)listTpRowsForTreatPlan[j].Tag;
					}
					row.Cells.Add(listTpRowsForTreatPlan[j].Priority??"");
					row.Cells.Add(listTpRowsForTreatPlan[j].Tth??"");
					row.Cells.Add(listTpRowsForTreatPlan[j].Surf??"");
					row.Cells.Add(listTpRowsForTreatPlan[j].Code??"");
					row.Cells.Add(listTpRowsForTreatPlan[j].Description??"");
					row.ColorText=listTpRowsForTreatPlan[j].ColorText;
					row.ColorLborder=listTpRowsForTreatPlan[j].ColorLborder;
					row.Tag=listTpRowsForTreatPlan[j].Tag;//Tag is a ProcTP
					row.Bold=listTpRowsForTreatPlan[j].Bold;
					gridTpProcs.ListGridRows.Add(row);
					row=new GridRow();
				}
			}
			gridTpProcs.EndUpdate();
		}

		///<summary>Returns the appropriate ChartModuleComponentsToLoad.</summary>
		private ChartModuleFilters GetChartModuleComponents() {
			if(UsingEcwTight()) {//ecw customers
				return new ChartModuleFilters(
					checkAppt.Checked,										//showAppointments
					checkComm.Checked,										//showCommLog.  The button is in a different toolbar.
					checkShowC.Checked,										//showCompleted
					checkShowCn.Checked,									//showConditions
					false, //checkEmail.Checked,					//showEmail
					checkShowE.Checked,										//showExisting
					false, //checkCommFamily.Checked,			//showFamilyCommLog
					false, //checkCommSuperFamily.Checked	//showSuperFamilyCommLog
					false,																//showFormPat
					checkLabCase.Checked,									//showLabCases
					checkNotes.Checked,										//showProcNotes
					checkShowR.Checked,										//showReferred
					checkRx.Checked,											//showRX
					checkSheets.Checked,									//showSheets, consent
					false, //checkTasks.Checked,					//showTasks (for now)
					checkShowTP.Checked);									//showTreatPlan
			}
			//all other customers and ecw full users
			return new ChartModuleFilters(
				checkAppt.Checked,						//showAppointments
				checkComm.Checked,						//showCommLog
				checkShowC.Checked,						//showCompleted
				checkShowCn.Checked,					//showConditions
				checkEmail.Checked,						//showEmail
				checkShowE.Checked,						//showExisting
				checkCommFamily.Checked,			//showFamilyCommLog
				checkCommSuperFamily.Checked,	//showSuperFamilyCommLog
				true,													//showFormPat
				checkLabCase.Checked,					//showLabCases
				checkNotes.Checked,						//showProcNotes
				checkShowR.Checked,						//showReferred
				checkRx.Checked,							//showRX
				checkSheets.Checked,					//showSheets, consent
				checkTasks.Checked,						//showTasks
				checkShowTP.Checked);					//showTreatPlan
		}

		/*
		private void GetXVWebImages(ODThread thread) {
			Patient patient=(Patient)thread.Parameters[0];
			List<string> listIdsToExclude=(List<string>)thread.Parameters[1];
			lock(_apteryxLocker) {
				if(_listApteryxThumbnails==null) {
					_listApteryxThumbnails=new List<ApteryxThumbnail>();
				}
				_listApteryxThumbnails.RemoveAll(x => x.PatNum!=patient.PatNum);
				listIdsToExclude.AddRange(_listApteryxThumbnails.Select(x => x.Image.Id.ToString()));
			}
			bool doDisplayXVWebInChart=XVWeb.IsDisplayingImagesInProgram
				&& Defs.GetDefsForCategory(DefCat.ImageCats,true).Any(x => x.ItemValue.Contains("X") //if tagged to show in Chart
				&& x.DefNum==PIn.Long(ProgramProperties.GetPropVal(Programs.GetProgramNum(ProgramName.XVWeb),XVWeb.ProgramProps.ImageCategory)));
			if(!doDisplayXVWebInChart) {
				return;
			}
			//make requests to the XVWeb Api to get a list of images for this patient.
			List<ApteryxThumbnail> listAT=new List<ApteryxThumbnail>();
			foreach(ApteryxThumbnail thumbnail in XVWeb.GetListThumbnails(patient,listIdsToExclude)) {
				lock(_apteryxLocker) {
					_listApteryxThumbnails.Add(thumbnail);
				}
				DisplayXVWebImages(patient.PatNum);
			}
		}*/

		///<summary>Returns an ODGridRow object which dictates how the row passed in should be displayed.</summary>
		private GridRow GridProgRowConstruction(DataRow dataRow,List<DisplayField> listDisplayFields) {
			long procNum=PIn.Long(dataRow["ProcNum"].ToString());//increase code efficiency
			GridRow row=new GridRow();
			row.ColorLborder=Color.Black;
			//remember that columns that start with lowercase are already altered for display rather than being raw data.
			for(int f=0;f<listDisplayFields.Count;f++) {
				switch(listDisplayFields[f].InternalName) {
					case "Date":
						row.Cells.Add(dataRow["procDate"].ToString());
						break;
					case "Time":
						row.Cells.Add(dataRow["procTime"].ToString());
						break;
					case "Th":
						row.Cells.Add(dataRow["toothNum"].ToString());
						break;
					case "Surf":
						row.Cells.Add(dataRow["surf"].ToString());
						break;
					case "Dx":
						row.Cells.Add(dataRow["dx"].ToString());
						break;
					case "Description":
						row.Cells.Add(dataRow["description"].ToString());
						break;
					case "Stat":
						long procNum2=PIn.Long(dataRow["ProcNum"].ToString());
						if(IsInProcess(procNum2)) {
							row.Cells.Add(Lan.g("enumProcStat",ProcStatExt.InProcess));
						}
						else {
							row.Cells.Add(dataRow["procStatus"].ToString());//Already translated for display
						}
						break;
					case "Prov":
						row.Cells.Add(dataRow["prov"].ToString());
						break;
					case "Amount":
						row.Cells.Add(dataRow["procFee"].ToString());
						break;
					case "Proc Code":
						row.Cells.Add(dataRow["ProcCode"].ToString());
						break;
					case "User":
						row.Cells.Add(dataRow["user"].ToString());
						break;
					case "Signed":
						_indexColumnSigned=row.Cells.Count;//FB-3a: where Unsaved goes while a draft is held
						row.Cells.Add(NoteRow_GetSignedText(dataRow));//FB-2a: "Unsigned" or the signer(s)
						break;
					case "Priority":
						row.Cells.Add(dataRow["priority"].ToString());
						break;
					case "Date Entry":
						row.Cells.Add(dataRow["dateEntryC"].ToString());
						break;
					case "Prognosis":
						row.Cells.Add(dataRow["prognosis"].ToString());
						break;
					case "Date TP":
						row.Cells.Add(dataRow["dateTP"].ToString());
						break;
					case "End Time":
						row.Cells.Add(dataRow["procTimeEnd"].ToString());
						break;
					case "Quadrant":
						row.Cells.Add(dataRow["quadrant"].ToString());
						break;
					case "Length":
						row.Cells.Add(dataRow["length"].ToString());
						break;
					case "Abbr": //abbreviation for procedures
						row.Cells.Add(dataRow["AbbrDesc"].ToString());
						break;
					case "Locked":
						row.Cells.Add(dataRow["isLocked"].ToString());
						break;
					case "HL7 Sent":
						row.Cells.Add(dataRow["hl7Sent"].ToString());
						break;
					case "Clinic":
						row.Cells.Add(Clinics.GetAbbr(PIn.Long(dataRow["ClinicNum"].ToString())));
						break;
					case "ClinicDesc":
						row.Cells.Add(Clinics.GetDesc(PIn.Long(dataRow["ClinicNum"].ToString())));
						break;
					case "Attachment":
						int countAttachments = PIn.Int(dataRow["attachmentCount"].ToString());
						row.Cells.Add((countAttachments>0?"X":""));
						break;
					//If you add something here, you should also add it to SearchProgNotes Method.
					default:
						row.Cells.Add("");
						break;
				}
			}
			if(checkNotes.Checked) {
				//If it's an automated commlog, show only the first line.
				if(Commlogs.IsAutomated(dataRow["commType"].ToString(),PIn.Enum<CommItemSource>(dataRow["CommSource"].ToString()))) {
					row.Note=Commlogs.GetNoteFirstLine(dataRow["note"].ToString());
				}
				else {
					row.Note=dataRow["note"].ToString();
				}
			}
			row.ColorText=Color.FromArgb(PIn.Int(dataRow["colorText"].ToString()));
			long provNum=PIn.Long(dataRow["ProvNum"].ToString());
			if(PrefC.GetBool(PrefName.UseProviderColorsInChart)
					&& procNum>0
					&& provNum>0
					&& new[] { ProcStat.C,ProcStat.EC }.Contains((ProcStat)PIn.Int(dataRow["ProcStatus"].ToString())))
			{
				row.ColorBackG=Providers.GetColor(provNum);
			}
			else {
				row.ColorBackG=Color.FromArgb(PIn.Int(dataRow["colorBackG"].ToString()));
			}
			row.Tag=dataRow;
			return row;
		}

		///<summary>Returns true if eCW is enabled and they turned on the Hide Chart Rx Buttons setting within the program link.</summary>
		private bool HasHideRxButtonsEcw() {
			if(Programs.IsEnabled(ProgramName.eClinicalWorks) 
				&& ProgramProperties.GetPropVal(Programs.GetProgramNum(ProgramName.eClinicalWorks),"HideChartRxButtons")=="1") 
			{
				return true;
			}
			return false;
		}

		private bool IsAuditMode(bool isSilent) {
			if(gridProg.SelectedIndices.Count(x => x>-1 && x<gridProg.ListGridRows.Count)==0) {
				if(!isSilent) {
					MsgBox.Show(this,"Please select an item first."); 
				}
				return false;
			}
			if(checkAudit.Checked) {
				if(!isSilent) {
					MsgBox.Show(this,"Not allowed in audit mode."); 
				}
				return false;
			}
			return true;
		}

		///<summary>This returns true if the patient is null or the module is not selected. Previously, we only tested for patient null, but that's not good enough anymore because we won't be setting patient to null when unselecting module. We still do set the patient to null when certain errors happen.</summary>
		private bool IsPatientNull(){
			if(!_isModuleSelected){
				return true;
			}
			if(Pd.Patient is null){
				return true;
			}
			if(Pd.PatNum==0){
				return true;
			}
			return false;
		}

		///<summary>Creates log entries for completed procedures</summary>
		private void logComplCreate(Procedure procedure) {
			if(_procStatNew!=ProcStat.C) {
				return;
			}
			string teeth=String.Join(", ",_toothChartRelay.SelectedTeeth);
			Procedures.LogProcComplCreate(Pd.PatNum,procedure,teeth);
		}

		///<summary>Sets the selected rows to the ProcStatus passed in.</summary>
		private void MenuItemSetSelectedProcsStatus(ProcStat procStatNew) {
			if(!IsEntryDateValid()) {
				return;
			}
			using ApiSaveScope apiSaveScope=SavesOfChart();//READS-CHART
			List<DataRow> listDataRowsSelected=gridProg.SelectedIndices.Where(x => x>-1 && x<gridProg.ListGridRows.Count)
				.Select(x => (DataRow)gridProg.ListGridRows[x].Tag).ToList();
			if(!listDataRowsSelected.All(x => CanChangeProcsStatus(procStatNew,x,isCheckDb:!IsReadThroughApi || x==listDataRowsSelected[0],isSilent:false))) {//through the API what they are checked with is read once for all; it checks each again
				return;
			}
			//SCRIBE-4: the change is in ProcStatusChange, unchanged.
			try {
				ProcStatusChange.Change(Pd,listDataRowsSelected.Select(x => PIn.Long(x["ProcNum"].ToString())).ToList(),procStatNew,PIn.Date(textDate.Text),new ChartProcStatusUi(this));
			}
			catch(ODException ex) when(ex.InnerException is OpenPmsDentalBusiness.Api.ApiException) {//MA-ROUTE-PROC: refused, none is changed
				if(ProcedureCalls.GetTextShown(ex)!="") {
					MessageBox.Show(this,ProcedureCalls.GetTextShown(ex));
				}
			}
			ModuleSelected(Pd.PatNum);
		}

		private void ModuleSelectedDoseSpot() {
			if(this.InvokeRequired) {
				this.BeginInvoke((Action)delegate () {
					ModuleSelectedDoseSpot();
				});
				return;
			}
			if(_isModuleSelected && !IsHoldingCommands) {//User might have switched to another module. The next patient on the way comes with what is new.
				ModuleSelected(Pd.PatNum);//Always use PatCur because by the time this gets called the patient has been changed to reflect in PatCur.
			}
		}

		///<summary>Returns true if new information was pulled back from NewCrop. Contacts NewCrop only when eRx is enabled with a NewCrop option and
		///NewCrop is configured; and, unless isForced (the eRx window closed, eRx > Refresh), at most once per patient every 10 minutes on this
		///workstation.</summary>
		private bool NewCropRefreshPrescriptions(bool isForced=false) {
			if(IsPatientNull() || !Programs.IsEnabled(ProgramName.eRx)) {
				return false;
			}
			ErxOption erxOption;
			try {
				erxOption=Erx.GetErxOption();
			}
			catch(Exception ex) {
				ex.DoNothing();
				return false;
			}
			if(erxOption!=ErxOption.NewCrop && erxOption!=ErxOption.DoseSpotWithNewCrop) {
				return false;
			}
			if(!ErxServer.MayAskByItself(Security.IsAuthorized(EnumPermType.RxCreate,true))) {
				return false;//This user is not given NewCrop's credentials: their prescriptions come in with somebody who prescribes.
			}
			if(!NewCropConfig.Load().IsConfigured()) {
				return false;//Not configured: NewCrop is never contacted, and the button keeps its normal color.
			}
			if(!ErxPollThrottle.Default.TryBegin("NewCrop","sync|"+POut.Long(Pd.PatNum),ErxPollThrottle.IntervalPrescriptionSync,isForced)) {
				return false;
			}
			if(ToolBarMain.Buttons["eRx"]!=null) {//Hidden for eCW
				ToolBarMain.Buttons["eRx"].IsRed=false; //Set the eRx button back to default color.
				ToolBarMain.Invalidate();
			}
			bool isNewInfo=false;
			List<RxPat> listRxPatsNew=new List<RxPat>();
			try {
				isNewInfo=NewCrop.RefreshPrescriptions(Pd.PatNum,ref listRxPatsNew);
			}
			catch { //An exception is thrown when the timeout is reached, or when the NewCrop servers are not accessible (because the servers are down, or because local internet is down).
				//We used to show a popup here each time the refresh failed, but users found it annoying when the NewCrop severs were down, because the popup would show each time they visited the Chart and impeded user workflow.
				//We tried silently logging a warning message into the Application log within system Event Viewer, but we found out that a decent number of users do not have permission to write to the Application log, which causes UEs sometimes.
				//We tried showing a popup exactly 1 time for each instance of OD launched, to avoid the permission issue, but users were still complaining about it popping up and they didn't know what to do to fix it.
				//We now change the background color of the eRx button red, and show an error message when user click the eRx button to alert them that interactions may be out of date.
				if(ToolBarMain.Buttons["eRx"]!=null) {//Hidden for eCW
					ToolBarMain.Buttons["eRx"].IsRed=true; //Marks the eRx button to be drawn with a red color.
					ToolBarMain.Invalidate();
				}
				return false;
			}
			if(listRxPatsNew.Count>0) {
				AutomationL.Trigger(EnumAutomationTrigger.RxCreate,new List<string>(),Pd.PatNum,0,listRxPatsNew);
			}
			return true;
		}

		private void PlannedApptPromptHelper() {
			if(IsPatientNull() || !PrefC.GetBool(PrefName.ShowPlannedAppointmentPrompt) || UsingEcwTightOrFull()) {
				return;
			}
			List<string> listCodesExcluded=CovCats.GetValidCodesForEbenCat(EbenefitCategory.Diagnostic)
				.Union(CovCats.GetValidCodesForEbenCat(EbenefitCategory.DiagnosticXRay))
				.Union(CovCats.GetValidCodesForEbenCat(EbenefitCategory.RoutinePreventive)).ToList();
			List<Procedure> listProceduresTP=GetProceduresWhole().FindAll(x => x.ProcStatus==ProcStat.TP);
			List<Procedure> listProceduresEligible=listProceduresTP
				.Where(x => x.AptNum==0 && !listCodesExcluded.Contains(ProcedureCodes.GetProcCode(x.CodeNum).ProcCode))
				.ToList();
			if(listProceduresEligible.Count==0 || listProceduresEligible.Any(x => x.PlannedAptNum!=0)) {//No eligible procs or already an existing planned appt
				return;
			}
			if(!listProceduresTP.Any(x => x.DateTP==DateTime.Now.Date)) {
				return;//Patient does not have any work that was TP today
			}
			//Make sure patient has no future scheduled non-recall appointment
			List<Appointment> listAppointments=(IsReadThroughApi ? Pd.ListAppointments.FindAll(x => x.AptStatus==ApptStatus.Scheduled) : Appointments.GetFutureSchedApts(Pd.PatNum))
				.FindAll(x => x.AptDateTime.Date>DateTime.Now.Date);
			for(int i=0;i<listAppointments.Count();i++) {
				List<Procedure> listProceduresOnAppt=GetProceduresOfAppointment(listAppointments[i].AptNum,isPlanned:false);
				if(listProceduresOnAppt.Any(x => !listCodesExcluded.Contains(ProcedureCodes.GetProcCode(x.CodeNum).ProcCode))) {
					return;//Patient has a future scheduled appt that is not Diagnostic,Xray,or Preventative
				}
			}
			if(!MsgBox.Show(this,MsgBoxButtons.YesNo,"Create Planned Appointment with highest priority planned treatment selected?")) {
				return;
			}
			List<Def> listDefsTreatPlanPriorities=Defs.GetDefsForCategory(DefCat.TxPriorities,true);
			List<Procedure> listProceduresHighestPriority=listProceduresEligible
				.GroupBy(x => listDefsTreatPlanPriorities.Find(y => y.DefNum==x.Priority)?.ItemOrder??int.MaxValue,x => x)
				.OrderBy(x => x.Key).First()?.ToList();
			int itemOrder=Pd.TablePlannedAppts.Rows.Count+1;
			List<long> listProcNums=listProceduresHighestPriority.Select(x => x.ProcNum).ToList();
			PlannedApptStatus plannedApptResult=AppointmentL.CreatePlannedAppt(GetPatientWhole(),itemOrder,listProcNums);
			if(plannedApptResult==PlannedApptStatus.FillGridNeeded) {
				FillPlanned();
				ChartLook();
			}
		}

		/// <summary> Checks ProcStat passed to see if one of the check boxes on the form contains a check for the ps passed. For example if ps is TP and the checkShowTP.Checked is true it will return true.</summary>
		private bool ProcStatDesired(ProcStat procStat,bool isLocked) {
			if(Plugins.HookMethod(this,"ControlChart.ProcStatDesired_begin")) {
				return true;
			}
			switch(procStat) {
				case ProcStat.TP:
					if(checkShowTP.Checked) {
						return true;
					}
					break;
				case ProcStat.C:
					if(checkShowC.Checked) {
						return true;
					}
					break;
				case ProcStat.EC:
					if(checkShowE.Checked) {
						return true;
					}
					break;
				case ProcStat.EO:
					if(checkShowE.Checked) {
						return true;
					}
					break;
				case ProcStat.R:
					if(checkShowR.Checked) {
						return true;
					}
					break;
				case ProcStat.D:
					if(checkAudit.Checked || (checkShowC.Checked && isLocked)) {
						return true;
					}
					break;
				case ProcStat.Cn:
					if(checkShowCn.Checked) {
						return true;
					}
					break;
				case ProcStat.TPi:
					if(checkTreatPlans.Checked) {
						return true;
					}
					break;
			}
			//TODO: if proc Date is within show date range; return true;
			return false;
		}

		///<summary>Refreshes the DoseSpot counts on the eRx button, renews the patient's medication-history consent and pulls the patient's
		///prescriptions, on a background thread, straight from DoseSpot with the office's own credentials. Does nothing unless eRx is enabled with a
		///DoseSpot option. Not configured (no subscription key, clinic ID or key, or user ID) is silent: the button shows no counts and nothing is
		///sent. Throttled per workstation (ErxPollThrottle): counts every 2 minutes per user and clinic, prescriptions every 10 minutes per patient,
		///consent every 24 hours per patient; isForced (the eRx window closed, eRx > Refresh) skips the first two limits. After a 429 every poll
		///waits for DoseSpot's Retry-After. Never shows a dialog from the background thread. With the practice's setting that the server asks DoseSpot (ErxServer), the server does
		///all of it and decides what is due; without it, a user who may not create prescriptions is not given the credentials, and nothing is asked.</summary>
		private void RefreshDoseSpotNotifications(bool isForced=false) {
			//toolBarButtonErx is cached, so also confirm it is still in the toolbar (it is left out when the eRx program link is disabled).
			if(toolBarButtonErx==null || ToolBarMain.Buttons["eRx"]==null || IsPatientNull()) {
				return;
			}
			Program program=Programs.GetCur(ProgramName.eRx);
			if(program==null || !program.Enabled) {
				return;
			}
			ErxOption erxOption;
			try {
				erxOption=Erx.GetErxOption();
			}
			catch(Exception ex) {
				ex.DoNothing();
				return;
			}
			if(erxOption!=ErxOption.DoseSpot && erxOption!=ErxOption.DoseSpotWithNewCrop) {
				return;
			}
			//Set the menu items for DoseSpot to visible.
			//Setting the menu items visible before this doesn't matter because this method is the only way to make the menu items valid any ways.
			menuItemDoseSpotPendingPescr.Visible=true;
			menuItemDoseSpotRefillReqs.Visible=true;
			menuItemDoseSpotTransactionErrors.Visible=true;
			if(!ErxServer.IsByServer() && ErxPollThrottle.Default.IsPaused(DoseSpotApiClient.VendorName)) {
				return;//DoseSpot asked us to wait (HTTP 429).
			}
			Patient patient=ErxServer.IsByServer() ? Pd.Patient : GetPatientWhole();//the server has the patient; here only the clinic counts
			PatientNote patientNote=Pd.PatientNote;
			long patNum=Pd.PatNum;
			long clinicNum=Clinics.ClinicNum;
			if(PrefC.HasClinicsEnabled && !PrefC.GetBool(PrefName.ElectronicRxClinicUseSelected)) {
				clinicNum=patient.ClinicNum;
			}
			Userod userod=Security.CurUser;
			long clinicNumUser=Clinics.ClinicNum;
			Action actionAskDoseSpot=() => {
				string doseSpotClinicID="";
				string doseSpotClinicKey="";
				string doseSpotUserID="";
				if(!ClinicalCalls.IsOn() && DoseSpotConfig.GetMissingClinicItems(clinicNum).Count>0) {//the API says what is missing
					SetErxButtonNotification(-1,-1,-1,true,isRedSuppressed:true);//Not configured: silent, no counts.
					return;
				}
				try {
					doseSpotUserID=DoseSpot.GetUserID(userod,clinicNum);
					DoseSpot.GetClinicIdAndKey(clinicNum,doseSpotUserID,null,null,out doseSpotClinicID,out doseSpotClinicKey);
				}
				catch(Exception ex) when(!ErxServer.IsOtherWay(ex)) {
					ex.DoNothing();
					SetErxButtonNotification(-1,-1,-1,true,isRedSuppressed:true);
					return;
				}
				string keyUser=POut.Long(userod.UserNum)+"|"+POut.Long(clinicNum);
				string keyPatient=POut.Long(patNum)+"|"+POut.Long(clinicNum);
				//We have DoseSpot credentials. Catch each call independently to gather as much as possible.
				if(ErxPollThrottle.Default.TryBegin(DoseSpotApiClient.VendorName,"counts|"+keyUser,ErxPollThrottle.IntervalNotificationCounts,isForced)) {
					try {
						DoseSpot.GetPrescriberNotificationCounts(doseSpotClinicID,doseSpotClinicKey,doseSpotUserID,
							out int countRefillRequests,out int countErrors,out int countPendingPrescriptions);
						SetErxButtonNotification(countRefillRequests,countErrors,countPendingPrescriptions,false);
					}
					catch(Exception ex) {
						ex.DoNothing();
						SetErxButtonNotification(-1,-1,-1,true,isRedSuppressed:IsDoseSpotErrorQuiet(ex));
					}
				}
				try {
					Action<List<RxPat>> actionRxAdd=new Action<List<RxPat>>((listRxPats) => {
						AutomationL.Trigger(EnumAutomationTrigger.RxCreate,new List<string>(),patNum,0,listRxPats);
					});
					//Consent for DoseSpot to share medication history must be renewed every 24 hours. Once the patient's consent is stored, it is renewed
					//at most once a day per patient from this workstation.
					if(patientNote!=null && patientNote.Consent.HasFlag(PatConsentFlags.ShareMedicationHistoryErx)
						&& ErxPollThrottle.Default.TryBegin(DoseSpotApiClient.VendorName,"consent|"+keyPatient,ErxPollThrottle.IntervalConsent))
					{
						try {
							DoseSpot.SetMedicationHistConsent(patient,clinicNum,isInteractive:false);
						}
						catch(Exception) {
							ErxPollThrottle.Default.Forget(DoseSpotApiClient.VendorName,"consent|"+keyPatient);//Try again on the next selection.
							throw;
						}
					}
					if(ErxPollThrottle.Default.TryBegin(DoseSpotApiClient.VendorName,"sync|"+keyPatient,ErxPollThrottle.IntervalPrescriptionSync,isForced)) {
						if(DoseSpot.SyncPrescriptionsFromDoseSpot(doseSpotClinicID,doseSpotClinicKey,doseSpotUserID,patNum,actionRxAdd)) {
							ModuleSelectedDoseSpot();
						}
					}
				}
				catch(Exception ex) {
					ex.DoNothing();
					SetErxButtonError(IsDoseSpotErrorQuiet(ex));
				}
			};
			ODThread threadRefreshDoseSpotNotifications=new ODThread((odThread) => {
				if(!ClinicalCalls.IsOn()) {
					actionAskDoseSpot();
					return;
				}
				try {
					ErxServer.Run(() => RefreshDoseSpotByServer(patNum,clinicNumUser,isForced),() => {
						if(ErxServer.MayAskByItself(Security.IsAuthorized(EnumPermType.RxCreate,true))) {
							actionAskDoseSpot();
							return;
						}
						SetErxButtonNotification(-1,-1,-1,true,isRedSuppressed:true);
					});
				}
				catch(OpenPmsDentalBusiness.Api.ApiException ex) {
					SetErxButtonError(isRedSuppressed:ex.Code==ErxServer.CodeOff);
				}
			});
			threadRefreshDoseSpotNotifications.Start();
		}

		///<summary>The server asks DoseSpot for what is due and stores it; this shows the counts it knows, starts the automations of new prescriptions and shows the chart anew when something changed. On the
		///background thread of RefreshDoseSpotNotifications. Throws ApiException.</summary>
		private void RefreshDoseSpotByServer(long patNum,long clinicNumUser,bool isForced) {
			OpenPmsDentalBusiness.Api.ErxRefreshed erxRefreshed=ErxServer.Refresh(patNum,clinicNumUser,isForced);
			bool isRed=ErxServer.IsRed(erxRefreshed);
			if(erxRefreshed.Counts==null) {
				SetErxButtonNotification(-1,-1,-1,true,isRedSuppressed:!isRed);
			}
			else {
				SetErxButtonNotification(erxRefreshed.Counts.RefillRequests,erxRefreshed.Counts.TransactionErrors,erxRefreshed.Counts.PendingPrescriptions,false);
				SetErxButtonError(isRedSuppressed:!isRed);
			}
			List<RxPat> listRxPatsNew=ErxServer.GetNew(patNum,erxRefreshed,x => IsReadThroughApi ? RxPats.GetAllForPat(patNum).FindAll(y => x.Contains(y.RxNum)) : RxPats.GetMultRxPats(x));
			if(listRxPatsNew.Count>0) {
				AutomationL.Trigger(EnumAutomationTrigger.RxCreate,new List<string>(),patNum,0,listRxPatsNew);
			}
			if(erxRefreshed.IsChanged) {
				ModuleSelectedDoseSpot();
			}
		}

		///<summary>True for DoseSpot failures that should not turn the eRx button red: a proxy user DoseSpot says is not authorized, a 429 (the
		///polls just wait), or missing settings.</summary>
		private static bool IsDoseSpotErrorQuiet(Exception ex) {
			if(ex is DoseSpotException doseSpotException) {
				return doseSpotException.Kind==DoseSpotErrorKind.NotAuthorized
					|| doseSpotException.Kind==DoseSpotErrorKind.RateLimited
					|| doseSpotException.Kind==DoseSpotErrorKind.NotConfigured;
			}
			return ex is ODException oDException && oDException.ErrorCodeAsEnum==ODException.ErrorCodes.DoseSpotNotAuthorized;
		}

		///<summary>Marks the eRx button red (unless isRedSuppressed) without touching the counts already shown. Safe from any thread.</summary>
		private void SetErxButtonError(bool isRedSuppressed) {
			if(this.InvokeRequired) {
				this.BeginInvoke((Action)delegate () {
					SetErxButtonError(isRedSuppressed);
				});
				return;
			}
			if(toolBarButtonErx==null || isRedSuppressed) {
				return;
			}
			toolBarButtonErx.IsRed=true;
			ToolBarMain.Invalidate();
		}

		///<summary>isFullRefresh is only set to false for eCW.</summary>
		private void RefreshModuleData(long patNum,bool isFullRefresh) {
			UpdateTreatmentNote(EnumNoteSave.BoxReplaced);
			if(patNum==0) {
				Pd.ClearAll();
				Pd.PatNum=0;
				return;
			}
			if(!isFullRefresh || IsReadThroughApi) {//READS-CHART: ChartAsk reads the patient
				return;
			}
			bool makeSecLog=false;
			if(_patNumLast!=patNum) {
				makeSecLog=true;
				_patNumLast=patNum;
			}
			Pd.ClearAll();
			Pd.PatNum=patNum;
			List<EnumPdTable> listEnumPdTablesType=ChartModules.FillPatientDataList(panelImages.Visible,checkShowOrtho.Checked);
			Pd.FillIfNeededChart(checkAudit.Checked,GetChartModuleComponents(),listEnumPdTablesType.ToArray());
			if(makeSecLog){
				SecurityLogs.MakeLogEntry(EnumPermType.ChartModule,patNum,"");
			}
			//_listSubstitutionLinks not filled here.
			_patFolder="";//not the last patient's when this one's cannot be used
			if(PrefC.AtoZfolderUsed==DataStorageType.LocalAtoZ || CloudStorage.IsCloudStorage) {
				ODException.SwallowAnyException(() => {
					_patFolder=ImageStore.GetPatientFolder(Pd.Patient,ImageStore.GetPreferredAtoZpath());
				});
			}
			_listProcButtonQuicks=ProcButtonQuicks.GetAll();//this would be better in cache
		}		

		private void SetChartView(ChartView chartView) {
			_chartViewDisplay=chartView;
			labelCustView.Visible=false;
			chartCustViewChanged=false;
			FillProgNotes(isForceFirstPage:true);
			LayoutControls();
		}

		///<summary>This does not currently handle custom views.</summary>
		private void SetDateRange() {
			switch(_chartViewDisplay.DatesShowing) {
				case ChartViewDates.All:
					_dateTimeShowStart=DateTime.MinValue;
					_dateTimeShowEnd=DateTime.MinValue;//interpreted as empty.  We want to show all future dates.
					break;
				case ChartViewDates.Today:
					_dateTimeShowStart=DateTime.Today;
					_dateTimeShowEnd=DateTime.Today;
					break;
				case ChartViewDates.Yesterday:
					_dateTimeShowStart=DateTime.Today.AddDays(-1);
					_dateTimeShowEnd=DateTime.Today.AddDays(-1);
					break;
				case ChartViewDates.ThisYear:
					_dateTimeShowStart=new DateTime(DateTime.Today.Year,1,1);
					_dateTimeShowEnd=new DateTime(DateTime.Today.Year,12,31);
					break;
				case ChartViewDates.LastYear:
					_dateTimeShowStart=new DateTime(DateTime.Today.Year-1,1,1);
					_dateTimeShowEnd=new DateTime(DateTime.Today.Year-1,12,31);
					break;
			}
		}

		///<summary>Currently only used for DoseSpot. isRedSuppressed keeps the button its normal color (not configured, not authorized, rate limited).</summary>
		private void SetErxButtonNotification(int countRefillRequests,int countErrors,int countPendingPrescriptions,bool isError,bool isRedSuppressed=false) {
			if(this.InvokeRequired) {
				this.BeginInvoke((Action)delegate () {
					SetErxButtonNotification(countRefillRequests,countErrors,countPendingPrescriptions,isError,isRedSuppressed);
				});
				return;
			}
			menuItemDoseSpotPendingPescr.Enabled=(!isError);
			menuItemDoseSpotRefillReqs.Enabled=(!isError);
			menuItemDoseSpotTransactionErrors.Enabled=(!isError);
			if(isRedSuppressed) {
				toolBarButtonErx.IsRed=false;//Not authorized errors shouldn't make the button red.
			}
			else {
				toolBarButtonErx.IsRed=isError;//Set the eRx button back to default color.
			}
			toolBarButtonErx.NotificationText="";
			menuItemDoseSpotPendingPescr.Text="Pending Prescriptions";
			menuItemDoseSpotRefillReqs.Text="Refill Requests";
			menuItemDoseSpotTransactionErrors.Text="Transaction Errors";
			//Has valid counts to display to the user.  There may have been an error, but if we have valid counts we should show them to the user.
			if(countRefillRequests>=0 && countErrors>=0 && countPendingPrescriptions>=0) {
				int numberOfNotifications=Math.Min(99,countRefillRequests+countErrors+countPendingPrescriptions);
				toolBarButtonErx.NotificationText=(numberOfNotifications==0) ? "" : numberOfNotifications.ToString();
				menuItemDoseSpotPendingPescr.Text+=" ("+countPendingPrescriptions+")";
				menuItemDoseSpotRefillReqs.Text+=" ("+countRefillRequests+")";
				menuItemDoseSpotTransactionErrors.Text+=" ("+countErrors+")";
			}
			ToolBarMain.Invalidate();//Cause the notification text on the eRx button to update as soon as possible.
		}

		///<summary>The supplied procedure row must include these columns: isLocked,ProcDate,ProcStatus,ProcCode,Surf,ToothNum, and ToothRange, all in raw database format.</summary>
		private bool ShouldDisplayProc(DataRow dataRow) {
			//if printing for hospital
			/*
			if(hospitalDate.Year > 1880) {
				if(hospitalDate.Date != PIn.DateT(row["ProcDate"].ToString()).Date) {
					return false;
				}
				if(row["ProcStatus"].ToString() != ((int)ProcStat.C).ToString()) {
					return false;
				}
			}*/
			if(checkShowTeeth.Checked) {//Only show selected teeth
				bool showProc=false;
				//ArrayList selectedTeeth = new ArrayList();//integers 1-32
				//for(int i = 0;i < toothChart.SelectedTeeth.Count;i++) {
				//	selectedTeeth.Add(Tooth.ToInt(toothChart.SelectedTeeth[i]));
				//}
				switch(ProcedureCodes.GetProcCode(dataRow["ProcCode"].ToString()).TreatArea) {
					case TreatmentArea.Arch:
						for(int s=0;s<_toothChartRelay.SelectedTeeth.Count;s++) {
							if(dataRow["Surf"].ToString()=="U" && Tooth.IsMaxillary(_toothChartRelay.SelectedTeeth[s])) {
								showProc=true;
							}
							else if(dataRow["Surf"].ToString()=="L" && !Tooth.IsMaxillary(_toothChartRelay.SelectedTeeth[s])) {
								showProc = true;
							}
						}
						break;
					case TreatmentArea.Mouth:
					case TreatmentArea.None:
					case TreatmentArea.Sextant://nobody will miss it
						showProc=false;
						break;
					case TreatmentArea.Quad:
						for(int s=0;s<_toothChartRelay.SelectedTeeth.Count;s++) {
							if(dataRow["Surf"].ToString()=="UR" && Tooth.ToInt(_toothChartRelay.SelectedTeeth[s])>=1 && Tooth.ToInt(_toothChartRelay.SelectedTeeth[s])<=8) {
								showProc=true;
							}
							else if(dataRow["Surf"].ToString()=="UL" && Tooth.ToInt(_toothChartRelay.SelectedTeeth[s])>=9 && Tooth.ToInt(_toothChartRelay.SelectedTeeth[s])<= 16) {
								showProc=true;
							}
							else if(dataRow["Surf"].ToString()=="LL" && Tooth.ToInt(_toothChartRelay.SelectedTeeth[s])>=17 && Tooth.ToInt(_toothChartRelay.SelectedTeeth[s])<=24) {
								showProc=true;
							}
							else if(dataRow["Surf"].ToString()=="LR" && Tooth.ToInt(_toothChartRelay.SelectedTeeth[s])>=25 && Tooth.ToInt(_toothChartRelay.SelectedTeeth[s])<=32) {
								showProc=true;
							}
						}
						break;
					case TreatmentArea.Surf:
					case TreatmentArea.Tooth:
						for(int s=0;s<_toothChartRelay.SelectedTeeth.Count;s++) {
							if(dataRow["ToothNum"].ToString()==_toothChartRelay.SelectedTeeth[s]) {
								showProc=true;
							}
						}
						break;
					case TreatmentArea.ToothRange:
						string[] stringArrayRange=dataRow["ToothRange"].ToString().Split(',');
						for(int s=0;s<_toothChartRelay.SelectedTeeth.Count;s++) {
							for(int r=0;r<stringArrayRange.Length;r++) {
								if(stringArrayRange[r]==_toothChartRelay.SelectedTeeth[s]) {
									showProc=true;
								}
							}
						}
						break;
				}
				if(!showProc) {
					return false;
				}
			}
			bool isLocked=(dataRow["isLocked"].ToString()=="X");
			if(!ProcStatDesired((ProcStat)PIn.Long(dataRow["ProcStatus"].ToString()),isLocked)) {
				return false;
			}
			// Put check for showing hygine in here
			// Put check for showing films in here
			return true;
		}		

		///<summary>Disposes a right-click menu that a grid no longer uses, after the current message: the menu can be replaced from a click on one of
		///its own items (a link that changes the patient or the module).</summary>
		private void DisposeContextMenuStripLater(ContextMenuStrip contextMenuStrip) {
			if(contextMenuStrip==null) {
				return;
			}
			if(!IsHandleCreated) {
				contextMenuStrip.Dispose();
				return;
			}
			BeginInvoke((Action)contextMenuStrip.Dispose);
		}

		///<summary>Displays the menu item as enabled if all the selected rows return true for isRowRelevant. Displays the menu item as disabled if at least one but not all return true. Hides the menu item if no rows return true.</summary>
		private void ShowMenuItemHelper(ToolStripMenuItem menuItem,Func<DataRowWithIdx,bool> isRowRelevant) {
			List<DataRowWithIdx> listDataRowsWithIdxsSelected=gridProg.SelectedIndices.Where(x => x>-1 && x<gridProg.ListGridRows.Count)
				.Select(x => new DataRowWithIdx((DataRow)gridProg.ListGridRows[x].Tag,x)).ToList();
			int countRelevant=listDataRowsWithIdxsSelected.Count(x => isRowRelevant(x));
			if(countRelevant==0) {
				menuItem.Visible=false;
				return;
			}
			menuItem.Visible=true;
			menuItem.Enabled=listDataRowsWithIdxsSelected.Count==countRelevant;
		}
		
		/*
		private void StartXVWebThread() {
			if(_threadImageRequest!=null) {
				return;
			}
			listViewImages.Scrollable=false;//Setting the scroll bar invisible in order to reduce the amount of blinking that goes on when filling the view.
			long patNum=_patCur.PatNum;
			_threadImageRequest=new ODThread(GetXVWebImages,_patCur.Copy()
				,_arrayDocuments.Where(x => x.ExternalSource==ExternalSourceType.XVWeb).Select(x => x.ExternalGUID).ToList());
			_threadImageRequest.AddExitHandler(o => {
				_threadImageRequest=null;
				this.Invoke(() => listViewImages.Scrollable=true);					
			});
			_threadImageRequest.AddExceptionHandler(e => {
				if(e is ApplicationException) {
					FriendlyException.Show(e.Message,e);
				}
				else {
					FriendlyException.Show("Unable to download images from XVWeb.",e);
				}
			});
			_threadImageRequest.Name="XVWebImageDownload";
			_threadImageRequest.Start(true);
		}*/

		///<summary>Mimics old ChartLayoutHelper logic. Called in various places when we want to ensure that checkTreatPlans is shown when it needs to.</summary>
		private void ToggleCheckTreatPlans() {
			listButtonCats.BringToFront();
			if(GetIsTPChartingAvailable()) {
				//adjust listBtnCats height so it will be 1 pixel above checkTPs Y pos
				LayoutManager.MoveHeight(listButtonCats,checkTreatPlans.Location.Y-listButtonCats.Location.Y-1);
				return;
			}
			checkTreatPlans.Checked=false;//TP charting not avaliable, make sure TP sheet layout is not selected.
			//set listBtnCats height so it will be 2 pixels below checkTPs Y pos + checkTPs height
			LayoutManager.MoveHeight(listButtonCats,checkTreatPlans.Location.Y+checkTreatPlans.Height+2-listButtonCats.Location.Y);
		}

		private void Tool_Anesthesia_Click() {
			/*
			AnestheticData AnestheticDataCur;
			AnestheticDataCur = new AnestheticData();
			FormAnestheticRecord FormAR = new FormAnestheticRecord(PatCur, AnestheticDataCur);
			FormAR.ShowDialog();

			PatCur = Patients.GetPat(Convert.ToInt32(PatCur.PatNum));
			OnPatientSelected(Convert.ToInt32(PatCur.PatNum), Convert.ToString(PatCur), true, Convert.ToString(PatCur));
			FillPtInfo();
			return;*/
		}

		private void Tool_CCD_Click() {
			if(IsPatientNull()) {
				MsgBox.Show(this,"Please select a patient.");
				return;
			}
			using FormContinuityOfCareDocument formContinuityOfCareDocument=new FormContinuityOfCareDocument();
			formContinuityOfCareDocument.PatCur=GetPatientWhole();
			formContinuityOfCareDocument.ShowDialog();
		}

		///<summary>Only used for eCW tight.  Everyone else has the commlog button up in the main toolbar.</summary>
		private void Tool_Commlog_Click() {
			Commlog commlog=new Commlog();
			commlog.PatNum=Pd.PatNum;
			commlog.CommDateTime=DateTime.Now;
			commlog.CommType=Commlogs.GetTypeAuto(CommItemTypeAuto.MISC);
			commlog.Mode_=CommItemMode.Phone;
			commlog.SentOrReceived=CommSentOrReceived.Received;
			commlog.UserNum=Security.CurUser.UserNum;
			commlog.IsNew=true;
			if(PatientWindowsOpen!=null) {//FB-2d-2: beside the program; the module refreshes when it closes
				long patNumShown=Pd.PatNum;
				BesideProgramWindows.ShowCommlog(PatientWindowsOpen,commlog,isSaved => RefreshIfShowing(patNumShown,isSaved));
				return;
			}
			FrmCommItem frmCommItem=new FrmCommItem(commlog);
			frmCommItem.ShowDialog();
			if(frmCommItem.IsDialogOK) {
				ModuleSelected(Pd.PatNum);
			}
		}

		private void Tool_Consent_Click(ODToolBarButton odToolBarButton) {
			if(IsPatientNull()) {
				MsgBox.Show(this,"Please select a patient.");
				return;
			}
			List<SheetDef> listSheetDefs=SheetDefs.GetCustomForType(SheetTypeEnum.Consent);
			if(listSheetDefs.Count>0) {
				ContextMenuStrip contextMenuConsent=odToolBarButton.ContextMenuStripDropDown;
				contextMenuConsent.Show(this,new Point(odToolBarButton.Bounds.X,odToolBarButton.Bounds.Y+odToolBarButton.Bounds.Height));
				return;
			}
			SheetDef sheetDef=SheetsInternal.GetSheetDef(SheetInternalType.Consent);
			Sheet sheet=SheetUtil.CreateSheet(sheetDef,Pd.PatNum);
			SheetParameter.SetParameter(sheet,"PatNum",Pd.PatNum);
			if(!FormOpenL.TryFill(sheet)) {
				return;
			}
			SheetUtil.CalculateHeights(sheet);
			FormSheetFillEdit.ShowForm(sheet,FormSheetFillEdit_FormClosing);
		}

		private void Tool_EHR_Click(bool onLoadShowOrders) {
			if(IsPatientNull()) {
				MsgBox.Show(this,"Please select a patient.");
				return;
			}
			//Quarterly key check was removed from here so that any customer can use EHR tools
			//But we require a EHR subscription for them to obtain their MU reports.
			if(Providers.GetProv(Pd.Patient.PriProv)==null) {
				MsgBox.Show(this,"Please set the patient's primary provider first.");
				return;
			}
			using FormEHR formEHR=new FormEHR();
			formEHR.PatNum=Pd.PatNum;
			formEHR.PatientNoteCur=Pd.PatientNote;
			formEHR.FamilyCur=Pd.Family;
			formEHR.ShowDialog();
			if(formEHR.DialogResult!=DialogResult.OK) {
				return;
			}
			if(formEHR.EhrFormResultOnClose==EhrFormResult.PatientSelect) {
				GlobalFormOpenDental.PatientSelected(Patients.GetPat(formEHR.PatNum),false);
				ModuleSelected(formEHR.PatNum);
			}
		}

		///<summary>Opens the eRx vendor's own prescribing screen for the current patient, straight from this workstation to DoseSpot or NewCrop, with
		///the office's own credentials (Setup > Program Links > eRx). Who may prescribe is decided locally (Lists > Providers, eRx Setup's NewCrop
		///provider list, the users' DoseSpot IDs) and by the vendor itself; no server of Open Dental's is asked. Nothing is sent until the chosen
		///vendor is configured.</summary>
		private void Tool_eRx_Click(bool isShowRefillsAndErrors=false) {
			if(!Security.IsAuthorized(EnumPermType.RxCreate)) {
				return;
			}
			if(IsPatientNull()) {
				MsgBox.Show(this,"No patient selected.");
				return;
			}
			FormErx formErx=_listFormErxs.Find(x=>x.PatientCur.PatNum==Pd.PatNum);
			if(formErx!=null){
				formErx.Restore();
				formErx.BringToFront();
				return;//FormErx is already open for this patient.  Simply bring it to the front to make the user aware that it is still there.
			}
			Program programErx=Programs.GetCur(ProgramName.eRx);
			if(programErx==null || !programErx.Enabled) {
				MsgBox.Show(this,"eRx is turned off. It can be turned on in Setup > Program Links > eRx.");
				return;
			}
			ErxOption erxOption;
			try {
				erxOption=Erx.GetErxOption();
			}
			catch(Exception ex) {
				FriendlyException.Show(ex.Message,ex);
				return;
			}
			bool isEmp=Erx.IsUserAnEmployee(Security.CurUser);
			Provider provider=null;
			if(!isEmp && Security.CurUser.ProvNum!=0) {
				provider=Providers.GetProv(Security.CurUser.ProvNum);
			}
			else {
				provider=Providers.GetProv(Pd.Patient.PriProv);
			}
			if(erxOption==ErxOption.DoseSpotWithNewCrop) {
				if(provider.IsErxEnabled==ErxEnabledStatus.EnabledWithLegacy) {
					InputBox inputBoxPickErxOption=new InputBox(Lan.g(this,"Which eRx option would you like to use?"),new List<string>() { "NewCrop","DoseSpot"});
					inputBoxPickErxOption.ShowDialog();
					if(inputBoxPickErxOption.IsDialogCancel) {
						return;
					}
					if(inputBoxPickErxOption.SelectedIndex==0) {//NewCrop
						erxOption=ErxOption.NewCrop;
					}
					else {
						erxOption=ErxOption.DoseSpot;
					}
				}
				else {//It's fine that the provider might not be enabled.  We will check it later and they will be blocked.
					erxOption=ErxOption.DoseSpot;
				}
			}
			bool willSeeProviderPicker=false;
			if(erxOption==ErxOption.DoseSpot && isEmp && !isShowRefillsAndErrors) {
				willSeeProviderPicker=true;
			}
			#region Provider Term Date Check
			//Prevents prescriptions from being added that have a provider selected that is past their term date
			string message="";
			List<long> listInvalidProvs=Providers.GetInvalidProvsByTermDate(new List<long> { provider.ProvNum },DateTime.Now);
			if(listInvalidProvs.Count>0 && !willSeeProviderPicker) {
				if(!isEmp && Security.CurUser.ProvNum!=0) {
					message="The provider attached to this user has a Term Date that has expired. "
						+"Please select another user or change the provider's term date.";
				}
				else {
					message="The primary provider for this patient has a Term Date that has expired. "
						+"Please change the primary provider for this patient or change the provider's term date.";
				}
				MsgBox.Show(this,message);
				return;
			}
			#endregion Provider Term Date Check
			if(!willSeeProviderPicker && provider.IsHidden) {
				MsgBox.Show(this,"The primary provider for this patient is hidden. Please select another provider.");
				return;
			}
			if(Security.CurUser.EmployeeNum==0 && Security.CurUser.ProvNum==0) {
				MsgBox.Show(this,"This user must be associated with either a provider or an employee.  The security admin must make this change before this user can submit prescriptions.");
				return;
			}
			if(erxOption==ErxOption.DoseSpot) {
				LaunchDoseSpot(isShowRefillsAndErrors,isEmp,provider);
				return;
			}
			LaunchNewCrop(isEmp,provider,erxOption);
		}

		///<summary>The DoseSpot half of Tool_eRx_Click: the server signs in and gives the page's address, or this computer does it all.</summary>
		private void LaunchDoseSpot(bool isShowRefillsAndErrors,bool isEmp,Provider provider) {
			if(!ClinicalCalls.IsOn()) {
				LaunchDoseSpotByProgram(isShowRefillsAndErrors,isEmp,provider);
				return;
			}
			try {
				ErxServer.Run(() => LaunchDoseSpotByServer(isShowRefillsAndErrors,isEmp,provider),() => LaunchDoseSpotByProgram(isShowRefillsAndErrors,isEmp,provider));
			}
			catch(OpenPmsDentalBusiness.Api.ApiException ex) {
				Cursor=Cursors.Default;
				MsgBox.Show(ErxServer.GetText(ex));
			}
		}

		///<summary>The server checks the clinic, the user, the prescriber and the patient, makes the patient known at DoseSpot and records the opening. Throws ApiException.</summary>
		private void LaunchDoseSpotByServer(bool isShowRefillsAndErrors,bool isEmp,Provider provider) {
			long provNumActsFor=0;
			if(isEmp && !isShowRefillsAndErrors) {
				long clinicNum=PrefC.HasClinicsEnabled ? (PrefC.GetBool(PrefName.ElectronicRxClinicUseSelected) ? Clinics.ClinicNum : Pd.Patient.ClinicNum) : 0;
				provider=PickPrescriber(provider,clinicNum);
				if(provider==null) {
					return;
				}
				provNumActsFor=provider.ProvNum;
			}
			if((!isEmp || provNumActsFor!=0) && !IsErxAuthorizedByPlugin(provider)) {
				return;
			}
			Cursor=Cursors.WaitCursor;
			string url;
			try {
				url=ErxServer.OpenPage(Pd.PatNum,Clinics.ClinicNum,isShowRefillsAndErrors ? ErxServer.PageRefillsErrors : ErxServer.PagePatient,provNumActsFor);
			}
			finally {
				Cursor=Cursors.Default;
			}
			FormErx formErxNew=new FormErx();
			formErxNew.PatientCur=Pd.Patient;
			formErxNew.UrlSignedIn=url;
			formErxNew.ErxOptionCur=ErxOption.DoseSpot;
			_listFormErxs.Add(formErxNew);//already checked that no forms for this pat.
			formErxNew.Show();//Non-modal so user can browse while writing prescription.  When form is closed, ErxBrowserClosed() is called above.
		}

		///<summary>Staff choose whom they act for, among those scheduled today at the clinic and the given one. Null when they cancelled.</summary>
		private Provider PickPrescriber(Provider provider,long clinicNum) {
			List<Provider> listProviders=new List<Provider>();
			try {
				listProviders=Providers.GetProvsScheduledToday(clinicNum);
			}
			catch(OpenPmsDentalBusiness.Api.ApiException ex) when(ex.Status==403) {
				//READS-CLINICAL: a user who may not see the schedules picks from all providers
			}
			if(!listProviders.Any(x => x.ProvNum==provider.ProvNum)) {
				listProviders.Add(provider);
			}
			FrmProviderPick frmProviderPick=new FrmProviderPick(listProviders.FindAll(x =>!x.IsHidden));
			frmProviderPick.ProvNumSelected=provider.ProvNum;
			frmProviderPick.IsNoneAvailable=false;
			frmProviderPick.IsShowAllAvailable=true;
			frmProviderPick.ShowDialog();
			return frmProviderPick.IsDialogOK ? Providers.GetProv(frmProviderPick.ProvNumSelected) : null;
		}

		///<summary>LaunchDoseSpot where this computer reaches DoseSpot itself. Throws ApiException only when the server does it (ErxServer.Run).</summary>
		private void LaunchDoseSpotByProgram(bool isShowRefillsAndErrors,bool isEmp,Provider provider) {
			//clinicNum should be 0 for offices not using clinics.
			long clinicNum=0;
			if(PrefC.HasClinicsEnabled) {
				clinicNum=Clinics.ClinicNum;
				if(!isShowRefillsAndErrors && !PrefC.GetBool(PrefName.ElectronicRxClinicUseSelected)) {
					clinicNum=Pd.Patient.ClinicNum;
				}
			}
			//Local gate: the clinic has an ID and a key that decrypts, and the subscription key is set. Nothing is sent otherwise.
			List<string> listMissing=ClinicalCalls.IsOn() ? new List<string>() : DoseSpotConfig.GetMissingClinicItems(clinicNum);//the API says what is missing
			if(listMissing.Count>0) {
				MessageBox.Show(Lan.g(this,"DoseSpot is not set up yet. Missing:")+"\r\n- "+string.Join("\r\n- ",listMissing));
				return;
			}
			string doseSpotClinicID="";
			string doseSpotClinicKey="";
			string doseSpotUserID="";
			DoseSpotCredentials doseSpotCredentials=null;
			try {
				doseSpotUserID=DoseSpot.GetUserID(Security.CurUser,clinicNum);
				DoseSpot.GetClinicIdAndKey(clinicNum,doseSpotUserID,null,null,out doseSpotClinicID,out doseSpotClinicKey);
				doseSpotCredentials=DoseSpotCredentials.FromConfig(doseSpotClinicID,doseSpotClinicKey,doseSpotUserID);
			}
			catch(Exception ex) when(!ErxServer.IsOtherWay(ex)) {
				FrmFriendlyException frmFriendlyException=new FrmFriendlyException(Lan.g(this,"Error:")+" "+ex.Message,ex,false);
				frmFriendlyException.Show();
				return;
			}
			if(!isEmp && Security.CurUser.ProvNum!=0) {//The user is the prescriber: the provider must be set up for eRx locally.
				if(!IsDoseSpotProviderAllowed(provider,clinicNum)) {
					return;
				}
			}
			string queryString="";
			if(isShowRefillsAndErrors) {
				try {
					ErxXml.BuildDoseSpotPostDataBytesRefillsErrors(doseSpotClinicID,doseSpotClinicKey,doseSpotUserID,out queryString);
				}
				catch(Exception ex) {
					FrmFriendlyException frmFriendlyException=new FrmFriendlyException(Lan.g(this,"Error:")+" "+ex.Message,ex,false);
					frmFriendlyException.Show();
					return;
				}
			}
			else {
				string onBehalfOfUserId="";
				if(isEmp) {
					provider=PickPrescriber(provider,clinicNum);
					if(provider==null) {
						return;
					}
					List<Userod> listUserodsDose=Userods.GetWhere(x => x.ProvNum==provider.ProvNum,true);//Only consider non-hidden users.
					listUserodsDose=listUserodsDose.FindAll(x => {//Finds users that have a DoseSpot ID
						try {
							return !string.IsNullOrWhiteSpace(DoseSpot.GetUserID(x,clinicNum));
						}
						catch(Exception) {
							return false;
						}
					});
					Userod userodOnBehalfOf=null;
					if(listUserodsDose.Count==1) {
						userodOnBehalfOf=listUserodsDose[0];
					}
					else if(listUserodsDose.Count==0) {
						MsgBox.Show(this,"The selected provider's user has no DoseSpot user ID. Enter it in Security > User Edit.");
						return;
					}
					else {
						MsgBox.Show(this,"More than one user with a DoseSpot user ID is linked to the selected provider.");
						return;
					}
					if(provider.IsHidden) {
						MsgBox.Show(this,"The primary provider for this patient is hidden. Please select another provider.");
						return;
					}
					#region Provider Term Date Check
					//Prevents prescriptions from being added that have a provider selected that is past their term date
					List<long> listInvalidProvs=Providers.GetInvalidProvsByTermDate(new List<long> { provider.ProvNum },DateTime.Now);
					if(listInvalidProvs.Count>0) {
						MsgBox.Show(this,"The provider selected has a Term Date that has expired. Please select another provider.");
						return;
					}
					#endregion Provider Term Date Check
					if(!IsDoseSpotProviderAllowed(provider,clinicNum)) {//The prescriber the staff member acts for must be set up for eRx too.
						return;
					}
					try {
						onBehalfOfUserId=DoseSpot.GetUserID(userodOnBehalfOf,clinicNum);
					}
					catch(Exception ex) {
						FrmFriendlyException frmFriendlyException=new FrmFriendlyException(Lan.g(this,"Error:")+" "+ex.Message,ex,false);
						frmFriendlyException.Show();
						return;
					}
				}
				try {
					Patient patientWhole=GetPatientWhole();
					DoseSpot.ValidatePatientData(patientWhole);
					Cursor=Cursors.WaitCursor;
					//A token proves the clinic ID and key, the user ID and the subscription key work together. Then add or update the patient.
					DoseSpotRESTV2.CheckCredentials(doseSpotCredentials,isInteractive:true);
					DoseSpot.AddOrUpdatePatient(doseSpotCredentials,patientWhole,isInteractive:true);
					ErxXml.BuildDoseSpotPostDataBytes(doseSpotClinicID,doseSpotClinicKey,doseSpotUserID,onBehalfOfUserId,patientWhole,out queryString);
				}
				catch(Exception ex) {
					Cursor=Cursors.Default;
					FrmFriendlyException frmFriendlyException=new FrmFriendlyException(Lan.g(this,"Error:")+" "+ex.Message,ex,false);
					frmFriendlyException.Show();
					return;
				}
				Cursor=Cursors.Default;
			}
			FormErx formErxNew=new FormErx();
			formErxNew.PatientCur=GetPatientWhole();
			formErxNew.StringSSOQuery=queryString;
			formErxNew.ErxOptionCur=ErxOption.DoseSpot;
			_listFormErxs.Add(formErxNew);//already checked that no forms for this pat.
			formErxNew.Show();//Non-modal so user can browse while writing prescription.  When form is closed, ErxBrowserClosed() is called above.
			ErxLog erxLogDoseSpot=new ErxLog();
			erxLogDoseSpot.PatNum=Pd.PatNum;
			erxLogDoseSpot.MsgText=Erx.RedactForLog(queryString,ErxOption.DoseSpot);//Never the SSO code or user verification.
			erxLogDoseSpot.ProvNum=provider.ProvNum;
			erxLogDoseSpot.UserNum=Security.CurUser.UserNum;
			if(ClinicalCalls.IsOn()) {//MA-ROUTE-CHART: with its line in the security log
				ClinicalL.TrySave(() => PrescriptionSaves.RecordErxOpened(erxLogDoseSpot.PatNum,erxLogDoseSpot.ProvNum,ErxOption.DoseSpot,erxLogDoseSpot.MsgText));
				return;
			}
			SecurityLogs.MakeLogEntry(EnumPermType.RxCreate,erxLogDoseSpot.PatNum,Lan.g(this,"eRx DoseSpot entry made for provider")+" "+Providers.GetAbbr(erxLogDoseSpot.ProvNum));
			ErxLogs.Insert(erxLogDoseSpot);
		}

		///<summary>The local check that replaced Open Dental's per-provider approval for DoseSpot: the provider has eRx enabled in Lists > Providers
		///and the data DoseSpot needs, and no plug-in objects. DoseSpot itself remains the authority on whether the clinician may prescribe.
		///Shows the reason and returns false if not.</summary>
		private bool IsDoseSpotProviderAllowed(Provider provider,long clinicNum) {
			try {
				DoseSpot.ValidateProvider(provider,clinicNum);
			}
			catch(Exception ex) {
				FrmFriendlyException frmFriendlyException=new FrmFriendlyException(Lan.g(this,"Error:")+" "+ex.Message,ex,false);
				frmFriendlyException.Show();
				return false;
			}
			return IsErxAuthorizedByPlugin(provider);
		}

		private bool IsErxAuthorizedByPlugin(Provider provider) {
			//hook for additional authorization before prescription is saved
			bool[] boolArrayAuthorized=new bool[1] { false };
			if(Plugins.HookMethod(this,"ContrChart.Tool_eRx_Click_Authorize",boolArrayAuthorized,provider)) {
				if(!boolArrayAuthorized[0]) {
					return false;
				}
			}
			return true;
		}

		///<summary>The NewCrop half of Tool_eRx_Click.</summary>
		private void LaunchNewCrop(bool isEmp,Provider provider,ErxOption erxOption) {
			NewCropConfig newCropConfig=NewCropConfig.Load();
			if(!newCropConfig.IsConfigured()) {
				MessageBox.Show(newCropConfig.GetNotConfiguredMessage());
				return;
			}
			//Validation------------------------------------------------------------------------------------------------------------------------------------------------------
			Employee employee=null;
			Clinic clinic=null;
			try {
				Erx.ValidatePracticeInfo();
			}
			catch(ODException ex) {//Purposefully only catch exceptions we throw due to validation
				FriendlyException.Show(ex.Message,ex);
				return;
			}
			//Clinic Validation
			if(PrefC.HasClinicsEnabled) {
				if(PrefC.GetBool(PrefName.ElectronicRxClinicUseSelected)) {
					clinic=Clinics.GetClinic(Clinics.ClinicNum);
				}
				else if(Pd.Patient.ClinicNum!=0) {//Use patient default clinic if the patient has one.
					clinic=Clinics.GetClinic(Pd.Patient.ClinicNum);
				}
				if(clinic!=null) {
					try {
						Erx.ValidateClinic(clinic);
					}
					catch(ODException ex) {//Purposefully only catch exceptions we throw due to validation
						FriendlyException.Show(ex.Message,ex);
						return;
					}
				}
			}
			if(isEmp) {
				employee=Employees.GetEmp(Security.CurUser.EmployeeNum);
				if(employee.LName=="") {//Checked in UI, but check here just in case this database was converted from another software.
					MessageBox.Show(Lan.g(this,"Employee last name missing for user")+": "+Security.CurUser.UserName);
					return;
				}
				if(employee.FName=="") {//Not validated in UI.
					MessageBox.Show(Lan.g(this,"Employee first name missing for user")+": "+Security.CurUser.UserName);
					return;
				}
			}
			try {
				Erx.ValidateProv(provider,clinic);
			}
			catch(ODException ex) {//Purposefully only catch exceptions we throw due to validation
				FriendlyException.Show(ex.Message,ex);
				return;
			}
			//hook for additional authorization before prescription is saved
			bool[] boolArrayAuthorized1=new bool[1] { false };
			if(Plugins.HookMethod(this,"ContrChart.Tool_eRx_Click_Authorize2",boolArrayAuthorized1,provider)) {
				if(!boolArrayAuthorized1[0]) {
					MsgBox.Show(Lans.g("Erx","Provider is not authenticated"));
					return;
				}
			}
			try {
				Erx.ValidatePat(GetPatientWhole());
			}
			catch(ODException ex) {//Purposefully only catch exceptions we throw due to validation
				FriendlyException.Show(ex.Message,ex);
				return;
			}
			#region ProviderErx Validation
			//Local gate, set in eRx Setup. NewCrop bills per prescriber, so a provider nobody enabled is never sent. Identity proofing happens inside
			//NewCrop's own screens, so it is not checked here.
			string npi=Regex.Replace(provider.NationalProvID,"[^0-9]*","");//NPI with all non-numeric characters removed.
			UpdateErxAccess(npi,erxOption);
			if(!NewCropConfig.IsProviderEnabled(npi)) {
				MessageBox.Show(Lan.g(this,"Provider")+" "+provider.Abbr+" "+Lan.g(this,"is not enabled for eRx in eRx Setup (Setup > Program Links > eRx)."));
				return;
			}
			#endregion ProviderErx Validation
			string clickThroughXml="";
			//clinic is set above in the order of ElectronicRxClinicUseSelected -> patient. If clinic is still null we should send the 0 clinicNum.
			long clinicNumToSend=0;
			if(clinic!=null) {
				clinicNumToSend=clinic.ClinicNum;
			}
			byte[] byteArrayPostDataBytes=ErxXml.BuildNewCropPostDataBytes(newCropConfig,provider,employee,GetPatientWhole(),clinicNumToSend,out clickThroughXml);
			string redactedXml=Erx.RedactForLog(clickThroughXml,ErxOption.NewCrop);//The click-through carries the NewCrop password.
			string tempString="";//This is only used for introspection
			if(Introspection.TryGetOverride(Introspection.IntrospectionEntity.NewCropRxEntryURL, out tempString)) {
				using MsgBoxCopyPaste msgBoxCopyPaste=new MsgBoxCopyPaste(redactedXml);
				msgBoxCopyPaste.ShowDialog();
			}
			FormErx formErxNew1=new FormErx();
			formErxNew1.PatientCur=GetPatientWhole();
			formErxNew1.ByteArray=byteArrayPostDataBytes;
			formErxNew1.ErxOptionCur=ErxOption.NewCrop;
			_listFormErxs.Add(formErxNew1);
			formErxNew1.Show();//Non-modal so user can browse while writing prescription.  When form is closed, ErxBrowserClosed() is called above.
			ErxLog erxLog=new ErxLog();
			erxLog.PatNum=Pd.PatNum;
			erxLog.MsgText=redactedXml;
			erxLog.ProvNum=provider.ProvNum;
			erxLog.UserNum=Security.CurUser.UserNum;
			if(ClinicalCalls.IsOn()) {//MA-ROUTE-CHART: with its line in the security log
				ClinicalL.TrySave(() => PrescriptionSaves.RecordErxOpened(erxLog.PatNum,erxLog.ProvNum,ErxOption.NewCrop,erxLog.MsgText));
				return;
			}
			SecurityLogs.MakeLogEntry(EnumPermType.RxCreate,erxLog.PatNum,Lan.g(this,"eRx entry made for provider")+" "+Providers.GetAbbr(erxLog.ProvNum));
			ErxLogs.Insert(erxLog);
		}

		private void Tool_ExamSheet_Click() {
			if(IsPatientNull()) {
				MsgBox.Show(this,"Please select a patient.");
				return;
			}
			FormExamSheets formExamSheets=new FormExamSheets();
			formExamSheets.PatNum=Pd.PatNum;
			formExamSheets.FormClosing+=FormExamSheets_FormClosing;
			formExamSheets.Show();
		}

		private void Tool_HL7_Click() {
			DataRow dataRow;
			if(gridProg.SelectedIndices.Length==0) {
				//autoselect procedures
				for(int i=0;i<gridProg.ListGridRows.Count;i++) {//loop through every line showing in progress notes
					dataRow=(DataRow)gridProg.ListGridRows[i].Tag;
					if(dataRow["ProcNum"].ToString()=="0") {
						continue;//ignore non-procedures
					}
					//May want to ignore procs with zero fee?
					//if((decimal)row["chargesDouble"]==0) {
					//  continue;//ignore zero fee procedures, but user can explicitly select them
					//}
					if(PIn.Date(dataRow["ProcDate"].ToString())==DateTime.Today && PIn.Int(dataRow["ProcStatus"].ToString())==(int)ProcStat.C) {
						gridProg.SetSelected(i,true);
					}
				}
				if(gridProg.SelectedIndices.Length==0) {//if still none selected
					MsgBox.Show(this,"Please select procedures first.");
					return;
				}
			}
			List<Procedure> listProcedures=new List<Procedure>();
			bool allAreProcedures=true;
			for(int i=0;i<gridProg.SelectedIndices.Length;i++) {
				dataRow=(DataRow)gridProg.ListGridRows[gridProg.SelectedIndices[i]].Tag;
				if(dataRow["ProcNum"].ToString()=="0") {
					allAreProcedures=false;
					continue;
				}
				listProcedures.Add(Procedures.GetOneProc(PIn.Long(dataRow["ProcNum"].ToString()),false));
			}
			if(!allAreProcedures) {
				MsgBox.Show(this,"You can only select procedures.");
				return;
			}
			long aptNum=0;
			for(int i=0;i<listProcedures.Count;i++) {
				if(listProcedures[i].AptNum==0) {
					continue;
				}
				aptNum=listProcedures[i].AptNum;
				break;
			}
			if(HL7Defs.GetOneDeepEnabled().IsProcApptEnforced && listProcedures.Any(x => x.AptNum==0)) {
				if(!MsgBox.Show(this,MsgBoxButtons.YesNo,"At least one of these procedures is not attached to an appointment. Send anyway?")) {
					return;
				}
			}
			if(Hl7Calls.IsChargeByApi()) {
				Hl7ChargeSent hl7ChargeSent=Hl7InterfaceL.TrySendCharges(this,"The procedures were not sent to the other program.",
					"The procedures may have been sent to the other program. Select the same ones and click HL7 again: they are not sent twice.",
					() => Hl7Calls.SendCharges(Hl7ChargeSource.Chart,Pd.PatNum,aptNum,listProcedures.ConvertAll(x => x.ProcNum),isWithoutAppointmentConfirmed:true,funcAskTooOld:x => Hl7InterfaceL.AskTooOld(this,x)));
				if(hl7ChargeSent==null) {
					return;
				}
				ModuleSelected(Pd.PatNum);//the procedures are marked as sent
				if(!hl7ChargeSent.IsSent) {
					return;//staff have read that they were sent before
				}
				int countSent=listProcedures.Count(x => !hl7ChargeSent.ListProcNumsSentBefore.Contains(x.ProcNum));
				string textBefore=Hl7InterfaceL.GetTextOfSentBefore(hl7ChargeSent,listProcedures);
				MessageBox.Show(this,countSent+" "+(countSent==1 ? Lan.g(this,"procedure") : Lan.g(this,"procedures"))+" "+Lan.g(this,"will be sent to the other program.")+(textBefore=="" ? "" : "\r\n"+textBefore));
				return;
			}
			if(!HL7Msgs.CanBeWritten(Pd.PatNum,aptNum)) {
				MsgBox.Show(this,HL7Msgs.NOT_WRITTEN);
				return;
			}
//todo: compare with: Bridges.ECW.AptNum, no need to generate PDF segment, pdfs only with eCW and this button not available with eCW integration
			MessageHL7 messageHL7=MessageConstructor.GenerateDFT(listProcedures,EventTypeHL7.P03,GetPatientWhole(),GetFamilyWhole().ListPats[0],aptNum,"treatment","PDF Segment");
			if(messageHL7==null) {
				MsgBox.Show(this,"There is no DFT message type defined for the enabled HL7 definition.");
				return;
			}
			HL7Msg hl7Msg=new HL7Msg();
			hl7Msg.AptNum=aptNum;
			hl7Msg.HL7Status=HL7MessageStatus.OutPending;//it will be marked outSent by the HL7 service.
			hl7Msg.MsgText=messageHL7.ToString();
			hl7Msg.PatNum=Pd.PatNum;
			HL7ProcAttach hl7ProcAttach=new HL7ProcAttach();
			hl7ProcAttach.HL7MsgNum=HL7Msgs.Insert(hl7Msg);
			for(int i=0;i<listProcedures.Count();i++) {
				hl7ProcAttach.ProcNum=listProcedures[i].ProcNum;
				HL7ProcAttaches.Insert(hl7ProcAttach);
			}
			if(ODBuild.IsDebug()) {
				MsgBox.Show(this,messageHL7.ToString());
				return;
			}
			MessageBox.Show(listProcedures.Count+" "+(listProcedures.Count==1?Lan.g(this,"procedure"):Lan.g(this,"procedures"))
				+" "+Lan.g(this,"queued to be sent by the HL7 service."));
		}

		private void Tool_LabCase_Click() {
			if(IsPatientNull()) {
				MsgBox.Show(this,"Please select a patient.");
				return;
			}
			LabCase labCase=new LabCase();
			labCase.PatNum=Pd.PatNum;
			labCase.ProvNum=Patients.GetProvNum(Pd.Patient);
			labCase.DateTimeCreated=MiscData.GetNowDateTime();
			if(!AppointmentCalls.IsOn()) {//else its window's Save stores it
				LabCases.Insert(labCase);//it will be deleted inside the form if user clicks cancel.
			}
			//We need the primary key in order to attach lab slip.
			if(PatientWindowsOpen!=null) {//FB-2d-1: beside the program
				BesideProgramWindows.ShowLabCase(PatientWindowsOpen,FindForm(),labCase,true,() => RefreshIfShowing(labCase.PatNum),patient:Pd.Patient);
				return;
			}
			using FormLabCaseEdit formLabCaseEdit=new FormLabCaseEdit();
			formLabCaseEdit.LabCaseCur=labCase;
			formLabCaseEdit.PatientCur=Pd.Patient;
			formLabCaseEdit.IsNew=true;
			formLabCaseEdit.ShowDialog();
			//needs to always refresh due to complex ok/cancel
			ModuleSelected(Pd.PatNum);
		}

		private void Tool_Layout_Click() {
			if(!Security.IsAuthorized(EnumPermType.Setup)) {
				return;
			}
			using FormSheetDefs formSheetDefs=new FormSheetDefs(SheetTypeEnum.ChartModule);
			formSheetDefs.ShowDialog();
			SecurityLogs.MakeLogEntry(EnumPermType.Setup,0,"Sheets");
			RefreshModuleScreen(false);//Update UI to reflect any changed dynamic SheetDefs.
			LayoutControls();
		}

		private void Tool_MedLab_Click() {
			FormMedLabs formMedLabs=new FormMedLabs();
			formMedLabs.PatientCur=GetPatientWhole();
			formMedLabs.Show();
		}

		private void Tool_Perio_Click() {
			if(IsPatientNull() || Pd.TableProgNotes==null) {
				MsgBox.Show(this,"Please select a patient and try again.");
				return;
			}
			if(PatientWindowsOpen!=null) {//FB-2d-1: beside the program; closing refreshes the perio status on the tooth chart
				long patNum=Pd.PatNum;
				BesideProgramWindows.ShowPerio(PatientWindowsOpen,FindForm(),GetPatientWhole(),() => RefreshIfShowing(patNum));
				return;
			}
			using FormPerio formPerio1=new FormPerio(GetPatientWhole());
			formPerio1.ShowDialog();
		}

		///<summary>FB-2d: the windows open beside the program, set by the main window; null in a test without it (the windows then block).</summary>
		public PatientWindows PatientWindowsOpen { get; set; }

		///<summary>After a window beside the program closed: the module refreshes when it still shows that patient; otherwise the next module
		///switch does.</summary>
		///<param name="isSaved">What the window has saved is asked for at once, and also what it may have saved (null).</param>
		private void RefreshIfShowing(long patNum,bool? isSaved=null) {
			if(!IsDisposed && Visible && !IsPatientNull() && Pd.PatNum==patNum) {
				ApiSaveScope.NoteSaved(_apiScreenChart?.Saved,isSaved);
				ModuleSelected(patNum);
			}
		}

		private void Tool_Ortho_Click() {
			if(IsPatientNull()) {
				MsgBox.Show(this,"Please select a patient.");
				return;
			}
			//We store the current patNum because previously we've seen PatCur become null prior to ModuleSelected(...) being called somehow.
			long patNum=Pd.PatNum;
			FormOrthoChart.ShowNonModal(FindForm(),GetPatientWhole(),0,OrthoChartSaved);//25.3: no longer blocks the program.
		}

		///<summary>An ortho chart window saved. Refreshes the module when it is showing that patient; otherwise the next module switch refreshes.</summary>
		private void OrthoChartSaved(long patNum) {
			if(Visible && !IsPatientNull() && Pd.PatNum==patNum) {
				ModuleSelected(patNum);
			}
		}

		private void Tool_Print_Click() {
			if(!IsChartComplete()) {
				return;
			}
			_countPagesPrinted=0;
			_isHeadingPrinted=false;
			ODprintout printoutCounting=new ODprintout(
				printPageEventHandler:pd2_PrintPage,
				totalPages:0
			);
			_countPages=0;
			if(!PrinterL.HasValidSettings()) {
				return;
			}
			//FB-4j: counted on a printer Windows can draw pages for, as the preview is (PrinterL.PreviewClassic)
			if(!PrinterL.TryUsePrinterThatDraws(printoutCounting.PrintDoc,out _,out string problemPrinter)) {
				MessageBox.Show(PrinterL.GetNoPrinterDrawsText(printoutCounting.PrintDoc.PrinterSettings.PrinterName,problemPrinter));
				return;
			}
			printoutCounting.PrintDoc.PrintController=new PreviewPrintController();//dummy to ignore actual printing commands
			printoutCounting.PrintDoc.PrintPage+=(sender,e) => _countPages++;//second event handler that also fires
			try {
				printoutCounting.PrintDoc.Print();
			}
			catch(Exception ex) when(ProgramEntry.IsPrinterFailure(ex)) {
				//FB-4f (staff report, 2026-12-19: this closed the program): the printer passed the check above but refused a page, so neither the
				//count nor the preview can be drawn. The preview draws its pages through the same printer, so it is not opened.
				string printerName=printoutCounting.PrintDoc.PrinterSettings.PrinterName;
				Logger.WriteLine("Print Progress Notes: the printer could not start a page: "+ex.GetType().Name+": "+ex.Message,"Printing");
				MsgBox.Show(Lan.g(this,"The printer could not start a page, so the progress notes cannot be previewed or printed.")+"\r\n"
					+Lan.g(this,"Printer:")+" "+printerName+" ("+ex.Message+")\r\n"
					+Lan.g(this,"Check that the printer is on and can be reached, or choose another printer."));
				return;
			}
			//done counting pages, so reset
			_countPagesPrinted=0;
			_isHeadingPrinted=false;
			PrinterL.TryPrintOrDebugClassicPreview(pd2_PrintPage,
				PrintedItem.OfPatient(PrintedKind.ProgressNotes,Pd.PatNum),
				totalPages:_countPages,
				isForcedPreview:true
			);
		}

		private void Tool_Rx_Click() {
			//This code is a copy of FormRxManage.butRxNew_Click().  Any changes to this code need to be changed there too.
			if(!Security.IsAuthorized(EnumPermType.RxCreate)) {
				return;
			}
			if(UsingEcwTightOrFull() && Bridges.ECW.UserId!=0) {
				//The eClinicalWorks Rx window was opened through Open Dental's closed VBbridges.dll, removed on 2026-11-01. eClinicalWorks does not
				//publish that interface, so the action says it is not available instead of guessing.
				MsgBox.Show(this,BridgeNotAvailable.EcwRx);
				return;
			}
			using FormRxSelect formRxSelect=new FormRxSelect(Pd.Patient);
			formRxSelect.ShowDialog();
			if(formRxSelect.DialogResult!=DialogResult.OK) {
				return;
			}
			ModuleSelected(Pd.PatNum);
			RxPats.LogCreated(Pd.PatNum);
		}
		
		private void Tool_ToothChart_Click(ODToolBarButton odToolBarButton) {
			ContextMenuStrip contextMenuConsent=odToolBarButton.ContextMenuStripDropDown;
			contextMenuConsent.Show(this,new Point(odToolBarButton.Bounds.X,odToolBarButton.Bounds.Y+odToolBarButton.Bounds.Height));
		}

		///<summary>Reads the local eRx access records, with no network call. This replaces the sync with Open Dental's servers, which used
		///to grant each provider and clinic access and doubled as their monthly billing check.
		///NewCrop: looks again for the provider's providererx row, which eRx Setup on another computer may just have stored. Stores nothing.
		///DoseSpot: nothing to sync. Access is the provider's eRx setting (Lists > Providers) plus the clinic and user credentials, and DoseSpot itself
		///decides whether the clinician may prescribe; providererx and clinicerx are no longer read for DoseSpot.
		///Fails silently.</summary>
		private void UpdateErxAccess(string npi,ErxOption erxOption) {
			if(erxOption!=ErxOption.NewCrop) {
				return;
			}
			try {
				NewCropConfig.GetProviderErx(npi);
			}
			catch(Exception ex) {
				ex.DoNothing();
			}
		}

		///<summary>This reduces the number of places where Programs.UsingEcwTight() is called.  This helps with organization.  All calls from ContrChart must pass through here.</summary>
		private bool UsingEcwTight() {
			return Programs.UsingEcwTightMode();
		}

		///<summary>This reduces the number of places where Programs.UsingEcwTightOrFull() is called.  This helps with organization.  All calls from ContrChart must pass through here./summary>
		private bool UsingEcwTightOrFull() {
			return Programs.UsingEcwTightOrFullMode();
		}
		#endregion Methods - Private - General

		#region Methods - Private - SheetLayout
		///<summary>Returns a dictionary such that the key is a sheetFieldDef.FieldName and the value is a corresponding control from this instance of ContrChart. Dictionary values can be null if control is not matched.</summary>
		private Dictionary<string,Control> LayoutSheet_GetControlDict() {
			return LayoutSheet_GetControlDict(LayoutSheet_GetMode());
		}

		///<summary>The dictionary of LayoutSheet_GetControlDict() for the given layout mode (also read by BSHELLTests' TextBelow layout test, which has
		///no database to choose the mode).</summary>
		private Dictionary<string,Control> LayoutSheet_GetControlDict(SheetFieldLayoutMode sheetFieldLayoutMode) {
			Dictionary<string,Control> dictControls=new Dictionary<string,Control>();
			//Use internal list because it implements all sheetFieldDefs.  We expect the def to always match the controls in the Chart.
			List<SheetFieldDef> listSheetFieldDefsAll=SheetsInternal.GetSheetDef(SheetInternalType.ChartModule).SheetFieldDefs;
			for(int i=0;i<listSheetFieldDefsAll.Count;i++){
				if(listSheetFieldDefsAll[i].LayoutMode!=sheetFieldLayoutMode) {
					continue;
				}
				Control control=null;
				switch(listSheetFieldDefsAll[i].FieldName) {
					#region Set control based on matching FieldName
					case "PatientInfo":
						control=this.gridPtInfo;
						if(control.Parent!=this) {//Depending on the mode this control can be moved into tabProc
							LayoutManager.Add(control,this);
						}
						break;
					case "ProgressNotes":
						control=this.panelGridProg;
						break;
					case "ChartModuleTabs":
						control=this.tabControlProc;
						break;
					case "TreatmentNotes":
						control=textTreatmentNotes;
						break;
					case "TrackToothProcDates":
						control=panelToothTrackBar;
						break;
					case "toothChart":
						control=toothChartWrapper;
						break;
					case "PanelEcw":
						control=panelEcw;
						break;
					//ButtonErxAccess, ButtonPhoneNums, ButtonForeignKey and ButtonUSAKey were Open Dental HQ's customer tools, which were removed.
					//Their sheet field defs stay in the database and match no control.
					//These 4 FieldNames can still be found in the DB and in xml, but they are deprecated:
					/*case "ButtonNewTP":
						control=butNewTP;
						break;
					case "Procedures":
						control=gridTpProcs;
						break;
					case "TreatmentPlans":
						control=gridTreatPlans;
						break;
					case "SetPriorityListBox":
						control=panelTPpriority;
						break;*/
					#endregion
					default:
						//Control not matched
						break;
				}
				dictControls.Add(listSheetFieldDefsAll[i].FieldName,control);//Can add null
			}
			return dictControls;
		}

		///<summary>This mimics FormSheetDefEdit.InitLayoutModes() logic.</summary>
		private SheetFieldLayoutMode LayoutSheet_GetMode() {
			SheetFieldLayoutMode sheetFieldLayoutMode;
			if(UsingEcwTightOrFull()) {
				sheetFieldLayoutMode=SheetFieldLayoutMode.Ecw;
				return sheetFieldLayoutMode;
			}
			if(Clinics.IsMedicalPracticeOrClinic(Clinics.ClinicNum)) {
				sheetFieldLayoutMode=SheetFieldLayoutMode.MedicalPractice;
				return sheetFieldLayoutMode;
			}
			sheetFieldLayoutMode=SheetFieldLayoutMode.Default;
			return sheetFieldLayoutMode;
		}

		///<summary>Does a fresh layout of the controls, based on the Sheet, the ChartView, and TP mode.</summary>
		public void LayoutControls() {
			LayoutControls(0);
		}

		///<summary>LayoutControls; heightTabProcKept: when not 0, treatment entry (tabControlProc) keeps that height (collapsed by a click on its
		///tab), and the grids below it follow it, as the sheet layout's grids do (FB-4i).</summary>
		private void LayoutControls(int heightTabProcKept) {
			//FB-4g: the sheet layout puts every part back at its sheet place (the tooth chart at its usual size) before the user's size is applied;
			//drawn once, at the end
			Drawing_Pause();
			try {
				SheetFieldLayoutMode sheetFieldLayoutMode=LayoutSheet_GetMode();
				Dictionary<string,Control> dictionaryStringControl=LayoutSheet_GetControlDict();
				_sheetLayoutController.ReloadSheetLayout(sheetFieldLayoutMode,dictionaryStringControl);
				for(int i=0;i<dictionaryStringControl.Count;i++){
					LayoutManager.Synch(dictionaryStringControl.Values.ElementAt(i));//The controls were just moved around programmatically by the sheetLayoutController.
					//This will also pick up any change in anchor and move that over to the LayoutManager
				}
				if(heightTabProcKept==0) {
					heightTabProcKept=Observations_GetTabHeight();//SCRIBE-2b: the Dictation tab is higher than the others
				}
				if(heightTabProcKept>0 && tabControlProc.Height!=heightTabProcKept) {
					//FB-4i: the sheet gave treatment entry its own height; the height the click set, and the grids' room again (Open Dental's refresh)
					LayoutManager.MoveHeight(tabControlProc,heightTabProcKept);
					List<SheetFieldDef> listSheetFieldDefs=_sheetLayoutController.GetPertinentSheetFieldDefs(sheetFieldLayoutMode);
					_sheetLayoutController.RefreshGridVerticalSpace(sheetFieldLayoutMode,dictionaryStringControl,listSheetFieldDefs);
					for(int i=0;i<dictionaryStringControl.Count;i++){
						LayoutManager.Synch(dictionaryStringControl.Values.ElementAt(i));
					}
				}
				LayoutTreatmentEntryWidth();//FB-3b: treatment entry as wide as Progress Notes
				ToothChart_CaptureLayout(dictionaryStringControl);//FB-3b
				LayoutAfterSheet(sheetFieldLayoutMode,dictionaryStringControl);
			}
			finally {
				Drawing_Resume();
			}
		}

		///<summary>What LayoutControls does after the sheet layout placed the controls; also while the tooth chart's grip is dragged (FB-3b).</summary>
		private void LayoutAfterSheet(SheetFieldLayoutMode sheetFieldLayoutMode,Dictionary<string,Control> dictionaryStringControl) {
			ToothChart_ApplySize();//FB-3b: the user's tooth chart size, its neighbours moved
			Observations_LayoutWidth();//SCRIBE-2b
			LayoutTextBelowAfterSheet(sheetFieldLayoutMode,dictionaryStringControl);
			//float fontSize=gridProg.Font.Size;
			if(checkShowOrtho.Checked){
				//The panelGridProg will be visible only if it is in the SheetDef and checkTreatPlans.Checked==false and checkShowOrtho.Checked==false
				panelGridProg.Visible=false;
				tabControlOrthoCategories.Visible=true;
				LayoutManager.MoveLocation(tabControlOrthoCategories,new Point(panelGridProg.Left,panelGridProg.Top));
				LayoutManager.MoveSize(tabControlOrthoCategories,new Size(panelGridProg.Width,LayoutManager.Scale(23)));
				gridOrtho.Visible=true;
				LayoutManager.MoveLocation(gridOrtho,new Point(panelGridProg.Left,tabControlOrthoCategories.Bottom));
				LayoutManager.MoveSize(gridOrtho,new Size(panelGridProg.Width,panelGridProg.Bottom-gridOrtho.Top));
				return;
			}
			if(checkTreatPlans.Checked){
				panelGridProg.Visible=false;
				//These 4 controls are not visible to user during layout in SheetDef because they are no longer SheetFieldDefs, but they are needed if in TP mode.
				//It might work a little better to put them all in a panel, and then just plop the panel in place, but this works fine, too.
				gridTreatPlans.Visible=true;
				LayoutManager.MoveLocation(gridTreatPlans,new Point(panelGridProg.Left,panelGridProg.Top));//412,263
				LayoutManager.MoveSize(gridTreatPlans,LayoutManager.ScaleSize(new Size(435,120)));
				butNewTP.Visible=true;
				LayoutManager.MoveLocation(butNewTP,new Point(gridTreatPlans.Right+LayoutManager.Scale(5),gridTreatPlans.Top-LayoutManager.Scale(1)));//852,262
				LayoutManager.MoveSize(butNewTP,LayoutManager.ScaleSize(new Size(77,23)));
				gridTpProcs.Visible=true;
				LayoutManager.MoveLocation(gridTpProcs,new Point(gridTreatPlans.Left,gridTreatPlans.Bottom+LayoutManager.Scale(2)));//412,385
				LayoutManager.MoveSize(gridTpProcs,new Size(LayoutManager.Scale(460),panelGridProg.Bottom-gridTreatPlans.Bottom-LayoutManager.Scale(2)));
				panelTPpriority.Visible=true;
				LayoutManager.MoveLocation(panelTPpriority,new Point(gridTpProcs.Right+LayoutManager.Scale(3),gridTpProcs.Top));//875,385
				LayoutManager.MoveSize(panelTPpriority,new Size(LayoutManager.Scale(77),panelGridProg.Bottom-gridTpProcs.Top));
				return;
			}
			gridTreatPlans.Visible=false;
			butNewTP.Visible=false;
			gridTpProcs.Visible=false;
			panelTPpriority.Visible=false;
		}

		///<summary>After the sheet layout placed the controls (LayoutControls): finds the control that starts right under the date slider and
		///overlaps it across (the treatment notes in the standard layout, the tooth chart in a layout with the slider above it, such as Open Dental's
		///"Big" layout), keeps the place the sheet gave it, and lays out the TextBelow strip (LayoutTextBelow). The sheet layout has just hidden every
		///control it does not place, the strip too (SheetLayoutController.InitLayoutForSheetDef), so LayoutTextBelow shows it again. A layout without
		///the slider never shows the strip and moves no control for it.</summary>
		private void LayoutTextBelowAfterSheet(SheetFieldLayoutMode sheetFieldLayoutMode,Dictionary<string,Control> dictionaryStringControl) {
			_controlUnderTextBelow=null;
			_isTextBelowSliderPlaced=dictionaryStringControl.TryGetValue("TrackToothProcDates",out Control controlSlider)
				&& controlSlider==panelToothTrackBar
				&& _sheetLayoutController.SheetDefDynamicLayoutCur!=null
				&& _sheetLayoutController.GetPertinentSheetFieldDefs(sheetFieldLayoutMode).Any(x => x.FieldName=="TrackToothProcDates");
			if(!_isTextBelowSliderPlaced) {
				LayoutTextBelow();
				return;
			}
			int heightStrip=textTextBelow.Height+LayoutManager.Scale(2);
			foreach(Control control in dictionaryStringControl.Values) {
				if(control==null || control==panelToothTrackBar || control==textTextBelow || control.Parent!=this) {
					continue;
				}
				if(control.Top<panelToothTrackBar.Bottom || control.Top>panelToothTrackBar.Bottom+heightStrip) {
					continue;
				}
				if(control.Right<=panelToothTrackBar.Left || control.Left>=panelToothTrackBar.Right) {
					continue;
				}
				if(_controlUnderTextBelow==null || control.Top<_controlUnderTextBelow.Top) {
					_controlUnderTextBelow=control;
				}
			}
			if(_controlUnderTextBelow!=null) {
				_rectangleUnderTextBelow=_controlUnderTextBelow.Bounds;
				_sizeMinimumUnderTextBelow=_controlUnderTextBelow.MinimumSize;
			}
			LayoutTextBelow();
		}

		///<summary>The TextBelow strip (TC-5), one line right under the date slider and as wide as it, in every layout. While it has text, the control
		///found under the slider (LayoutTextBelowAfterSheet) starts under the strip instead and keeps its bottom edge; without text that control has
		///the sheet's place. Also sets the strip's visibility, which the sheet layout clears on every layout (SetTextBelowVisible).</summary>
		private void LayoutTextBelow() {
			if(!_isTextBelowSliderPlaced) {
				SetTextBelowVisible();
				return;
			}
			LayoutManager.MoveLocation(textTextBelow,new Point(panelToothTrackBar.Left,panelToothTrackBar.Bottom+LayoutManager.Scale(1)));
			LayoutManager.MoveWidth(textTextBelow,panelToothTrackBar.Width);
			textTextBelow.BringToFront();
			SetTextBelowVisible();
			if(_controlUnderTextBelow==null) {
				return;
			}
			if(!textTextBelow.HasText) {
				_controlUnderTextBelow.MinimumSize=_sizeMinimumUnderTextBelow;
				LayoutManager.Move(_controlUnderTextBelow,_rectangleUnderTextBelow);
				return;
			}
			int top=Math.Max(_rectangleUnderTextBelow.Top,textTextBelow.Bottom+LayoutManager.Scale(1));
			int height=Math.Max(_rectangleUnderTextBelow.Bottom-top,LayoutManager.Scale(20));
			//The field's minimum height would keep the control from shrinking, so its bottom would move down over the control below it.
			_controlUnderTextBelow.MinimumSize=new Size(_sizeMinimumUnderTextBelow.Width,Math.Min(_sizeMinimumUnderTextBelow.Height,height));
			LayoutManager.Move(_controlUnderTextBelow,new Rectangle(_rectangleUnderTextBelow.Left,top,_rectangleUnderTextBelow.Width,height));
		}

		///<summary>Shows the TextBelow strip while it has text and the current layout places the date slider, else hides it. Called after every layout,
		///because the sheet layout hides each control that is not a sheet field or a static control, the strip among them, and after every fill.</summary>
		private void SetTextBelowVisible() {
			textTextBelow.Visible=_isTextBelowSliderPlaced && textTextBelow.HasText;
		}
		#endregion Methods - Private - SheetLayout

		#region Methods - Private - Tab EnterTx
		///<summary>Sets many fields for a new procedure, then displays it for editing before inserting it into the db.  No need to worry about ProcOld because it's an insert, not an update.  AddProcedure and AddQuick both call AddProcHelper, where most of the logic for setting the fields for a new procedure is located.</summary>
		private void AddProcedure(Procedure procedure,List<Fee> listFees) {
			if(TextLimits.IsTooLong<Procedure>(procedure.ToothRange,nameof(Procedure.ToothRange),Lan.g(this,"Tooth range"))) {
				return;//a tooth cut short would be another tooth
			}
			if(ProceduresArea.IsOn()) {
				ChartEntry_AddWithWindow(procedure,listFees);//MA-ROUTE-PROC, ControlChart.Routed.cs
				return;
			}
			Pd.FillIfNeeded(EnumPdTable.Procedure);
			if(!AddProcHelper(procedure,listFees)) { //Procedure was deleted.
				return;
			}
			//Get from DB to get updated timestamps for permission checks and to initialize nullable variables, like strings, before filling FormProcEdit.
			bool isAdditionalProc=procedure.IsAdditional;
			procedure=Procedures.GetOneProc(procedure.ProcNum,true);//This breaks the reference to the original Procedure object in the calling method.
			procedure.IsAdditional=isAdditionalProc;
			List<ClaimProcHist> listClaimProcHistsLoop=new List<ClaimProcHist>();
			List<ClaimProc> listClaimProcs=ClaimProcs.RefreshForTP(Pd.PatNum);
			List<Procedure> listProceduresTP=Pd.ListProcedures.FindAll(x=>x.ProcStatus==ProcStat.TP);
			for(int i=0;i<listProceduresTP.Count;i++) {
				if(listProceduresTP[i].ProcNum==procedure.ProcNum) {
					break;
				}
				listClaimProcHistsLoop.AddRange(ClaimProcs.GetHistForProc(listClaimProcs,listProceduresTP[i],listProceduresTP[i].CodeNum));
			}
			procedure.ProcStatus=_procStatNew;
			using FormProcEdit formProcEdit=new FormProcEdit(procedure,GetPatientWhole().Copy(),GetFamilyWhole(),listToothInitials:Pd.ListToothInitials);
			formProcEdit.IsNew=true;
			formProcEdit.ListClaimProcHistsLoop=listClaimProcHistsLoop;
			Pd.FillIfNeeded(EnumPdTable.ClaimProcHist);
			formProcEdit.ListClaimProcHists=Pd.ListClaimProcHists;
			formProcEdit.ShowDialog();
			if(formProcEdit.DialogResult==DialogResult.Cancel) {
				try {
					Procedures.Delete(procedure.ProcNum);//also deletes the claimprocs
					Pd.ListProcedures.RemoveAll(x=>x.ProcNum==procedure.ProcNum);
				}
				catch(Exception ex) {
					MessageBox.Show(ex.Message);
				}
				return;//cancelled insert
			}
			if(procedure.ProcStatus==ProcStat.TP || procedure.ProcStatus==ProcStat.TPi) {//Now that a procedure is selected, attach it to the correct TP or TPi
				long priorityNum=GetPriorityNumForNew();//FB-3e: a button visit's priority, else the Priority box
				if(gridTreatPlans.GetSelectedIndex()>=0) {
					List<long> listTpNums=gridTreatPlans.SelectedIndices.Select(x => _listTreatPlans[x].TreatPlanNum).ToList();
					ChartModules.AttachProcToTPs(procedure,_listTreatPlans,listTpNums,Pd,priorityNum);
				}
			}
			//The status may have been edited in formProcEdit, should rely on ProcCur.ProcStatus
			ChartModules.AddProcSetCompleteHelper(procedure);
			logComplCreate(procedure);
			PreAuthReminder_Queue(procedure);//26.1 carrier preauth reminder, in ControlChart.PreAuth.cs.
		}

		///<summary>Called by AddProcedure and AddQuick.  Both methods contained versions of this code and a bug was introduced in version 15.3 because the order of the regions changed in the two methods and no longer matched.  This helper method prevents bugs caused by trying to keep duplicate code blocks synced.</summary>
		private bool AddProcHelper(Procedure procedure,List<Fee> listFees) {
			if(ProcedureCodes.AreAnyProcCodesHidden(procedure.CodeNum)) {
				MessageBox.Show(this,Lan.g(this,"Cannot add procedure because it is in a hidden category")+$": {ProcedureCodes.GetProcCode(procedure.CodeNum).ProcCode}");
				return false;
			}
			//ProcCur.CodeNum=ProcedureCodes.GetProcCode(ProcCur.OldCode).CodeNum;//already set
			if(textDate.Text=="" || !textDate.IsValid()) {
				procedure.DateTP=DateTime.Today;
			}
			else {
				procedure.DateTP=PIn.Date(textDate.Text);
			}
			if(_procStatNew==ProcStat.C) {
				if(procedure.ProcDate.Date>DateTime.Today.Date && !PrefC.GetBool(PrefName.FutureTransDatesAllowed)) {
					MsgBox.Show(this,"Completed procedures cannot be set for future dates.");
					return false;
				}
			}
			long priorityNum=GetPriorityNumForNew();//FB-3e: a button visit's priority, else the Priority box
			long diagnosisNum=0;
			if(listDx.SelectedIndex!=-1) {
				diagnosisNum=listDx.GetSelected<Def>().DefNum;
			}
			long prognosisNum=0;
			if(comboPrognosis.SelectedIndex!=0) {
				prognosisNum=comboPrognosis.GetSelectedDefNum();
			}
			List<long> listTpNums=new List<long>();
			if(gridTreatPlans.GetSelectedIndex()>=0) {
				listTpNums=gridTreatPlans.SelectedIndices.Select(x => _listTreatPlans[x].TreatPlanNum).ToList();
			}
			List<ClaimProc> listClaimProcs=new List<ClaimProc>();
			List<ClaimProcHist> listClaimProcHistsLoop=new List<ClaimProcHist>();
			//B44786 We started pre-inserting procedures as Deleted because users on other systems were able to schedule procedures charted here before the procedure was done being edited.
			if(ChartModules.IsToothSelectionValidForTxArea(procedure) 
				//If proc has selected teeth, it is safe to insert as-is. Set status to what the user picked. 
				//This is because proc edit window won't need to be opened to fill in missing data.
				|| !_procStatNew.In(ProcStat.TP,ProcStat.C)) 
				//B60210 Only TP and C proc types can be added to an appointment in Appointment Edit Window, so other statuses are safe to insert as-is
			{
				procedure.ProcStatus=_procStatNew;
			}
			else {
				//proc edit window will be shown, so use Deleted status when inserting.
				procedure.ProcStatus=ProcStat.D;
			}
			if(!ChartModules.AddProcHelper(procedure,listFees,Pd,procedure.ProcStatus,_listProceduresCharted,_listTreatPlans,_listSubstitutionLinks,priorityNum,listTpNums,
				ref listClaimProcs,ref listClaimProcHistsLoop,diagnosisNum,prognosisNum)) 
			{
				_listProceduresLingualClassV.Remove(procedure);
				return false;
			}
			if(_listProceduresLingualClassV.Remove(procedure)) {
				ProcLingualClassVs.Set(procedure.ProcNum,true);//LINGUAL-V: charted as L5
			}
			ProcedureCode procedureCode=ProcedureCodes.GetProcCode(procedure.CodeNum);
			if(procedure.ProcStatus==ProcStat.C) {
				Procedures.SetOrthoProcComplete(procedure,procedureCode); //does nothing if not an ortho proc
			}
			bool isMandibular=false;
			if(!string.IsNullOrEmpty(procedure.ToothRange)) {
				isMandibular=procedure.ToothRange.Split(',').Any(x => !Tooth.IsMaxillary(x));
			}
			long codeNumRecommended=AutoCodeItems.GetRecommendedCodeNum(procedure,procedureCode,Pd.Patient,isMandibular,listClaimProcs);
			if(procedure.CodeNum==codeNumRecommended) {
				return true;
			}
			FrmAutoCodeLessIntrusive frmAutoCodeLessIntrusive=new FrmAutoCodeLessIntrusive(GetPatientWhole(),procedure,procedureCode,codeNumRecommended,Pd.ListPatPlans,Pd.ListInsSubs,Pd.ListInsPlans,
				Pd.ListBenefits,listClaimProcs);

			if(frmAutoCodeLessIntrusive.ShowDialog() || !PrefC.GetBool(PrefName.ProcEditRequireAutoCodes)) {
				return true;
			}
			procedure.ProcStatus=_procStatNew;
			using FormProcEdit formProcEdit=new FormProcEdit(procedure,GetPatientWhole(),GetFamilyWhole(),listToothInitials:Pd.ListToothInitials);//ProcCur may be modified in this form due to passing by reference. Intentional.
			formProcEdit.ListClaimProcHistsLoop=listClaimProcHistsLoop;
			Pd.FillIfNeeded(EnumPdTable.ClaimProcHist);
			formProcEdit.ListClaimProcHists=Pd.ListClaimProcHists;
			formProcEdit.ShowDialog();
			if(formProcEdit.DialogResult==DialogResult.OK) {
				return true;
			}
			try {
				Procedures.Delete(procedure.ProcNum,true);//also deletes the claimprocs
				Pd.ListProcedures.RemoveAll(x=>x.ProcNum==procedure.ProcNum);
			}
			catch(Exception ex) {
				MessageBox.Show(ex.Message);
			}
			return false;
		}

		///<summary>Add a procedure for all selected quadrants.</summary>
		private void AddQuadProcs(Procedure procedure,List<Fee> listFees) {
			if(_toothChartRelay.SelectedTeeth.Count>0) {
				List<string> listSelectedQuads=Tooth.GetQuadsForTeeth(_toothChartRelay.SelectedTeeth);
				for(int i=0;i<listSelectedQuads.Count();i++) {
					Procedure procedureAdding=procedure.Copy();
					procedureAdding.Surf=listSelectedQuads[i];
					AddQuick(procedureAdding,listFees);
				}
				return;
			}
			//Don't know what to set the surface to, so we have the user enter it.
			AddProcedure(procedure,listFees);
		}

		///<summary>Add a procedure for all selected quadrants and maintains the selected tooth range for each quadrant.</summary>
		private void AddQuadProcsWithToothRange(Procedure procedure,List<Fee> listFees) {
			if(_toothChartRelay.SelectedTeeth.Count<=0) {
				AddProcedure(procedure,listFees); //Don't know what to set the surface to, so we have the user enter it.
				return;
			}
			List<string> listQuadsSelected=Tooth.GetQuadsForTeeth(_toothChartRelay.SelectedTeeth);
			List<string> listTeethSelected=_toothChartRelay.SelectedTeeth;
			List<string> listQuadTeeth;
			List<string> listToothRangesFinal=new List<string>();
			for(int i=0;i<listQuadsSelected.Count();i++) {
				Procedure procedureAdding=procedure.Copy();
				procedureAdding.Surf=listQuadsSelected[i];
				if(listQuadsSelected[i]=="UR") {
					listQuadTeeth=new List<string>{"1","2","3","4","5","6","7","8"};
					listToothRangesFinal=listTeethSelected.Intersect(listQuadTeeth).ToList();
				}
				if(listQuadsSelected[i]=="UL") {
					listQuadTeeth=new List<string>{"9","10","11","12","13","14","15","16"};
					listToothRangesFinal=listTeethSelected.Intersect(listQuadTeeth).ToList();
				}
				if(listQuadsSelected[i]=="LL") {
					listQuadTeeth=new List<string>{"17","18","19","20","21","22","23","24"};
					listToothRangesFinal=listTeethSelected.Intersect(listQuadTeeth).ToList();
				}
				if(listQuadsSelected[i]=="LR") {
					listQuadTeeth=new List<string>{"25","26","27","28","29","30","31","32"};
					listToothRangesFinal=listTeethSelected.Intersect(listQuadTeeth).ToList();
				}
				procedureAdding.ToothRange="";
				for(int b=0;b<listToothRangesFinal.Count;b++) {
					if(b!=0) {
						procedureAdding.ToothRange+=",";
					}
					procedureAdding.ToothRange+=listToothRangesFinal[b];
				}
				AddQuick(procedureAdding,listFees);
			}
		}

		///<summary>Add a procedure for all selected arches and maintains the selected tooth range for each arch.</summary>
		private void AddArchProcsWithToothRange(Procedure procedure,List<Fee> listFees) {
			if(_toothChartRelay.SelectedTeeth.Count<=0) {
				AddProcedure(procedure,listFees); //Don't know what to set the surface to, so we have the user enter it.
				return;
			}
			List<string> listArchesSelected=Tooth.GetArchesForTeeth(_toothChartRelay.SelectedTeeth);
			List<string> listTeethSelected=_toothChartRelay.SelectedTeeth;
			List<string> listTeethArch;
			List<string> listTeethFinal=new List<string>();
			for(int i=0;i<listArchesSelected.Count;i++) {
				Procedure procedureAdding=procedure.Copy();
				procedureAdding.Surf=listArchesSelected[i];
				if(listArchesSelected[i]=="U") {
					listTeethArch=new List<string>{"1","2","3","4","5","6","7","8","9","10","11","12","13","14","15","16"};
					listTeethFinal=listTeethSelected.Intersect(listTeethArch).ToList();
				}
				if(listArchesSelected[i]=="L") {
					listTeethArch=new List<string>{"17","18","19","20","21","22","23","24","25","26","27","28","29","30","31","32"};
					listTeethFinal=listTeethSelected.Intersect(listTeethArch).ToList();
				}
				procedureAdding.ToothRange="";
				for(int b=0;b<listTeethFinal.Count;b++) {
					if(b!=0) {
						procedureAdding.ToothRange+=",";
					}
					procedureAdding.ToothRange+=listTeethFinal[b];
				}
				AddQuick(procedureAdding,listFees);
			}
		}

		///<summary>No user dialog is shown.  This only works for some kinds of procedures.  Set the codeNum first. AddProcedure and AddQuick both call AddProcHelper, where most of the logic for setting the fields for a new procedure is located. No validation is done before adding the procedure so check all permissions and such prior to calling this method.</summary>
		private void AddQuick(Procedure procedure,List<Fee> listFees) {
			if(TextLimits.IsTooLong<Procedure>(procedure.ToothRange,nameof(Procedure.ToothRange),Lan.g(this,"Tooth range"))) {
				return;//a tooth cut short would be another tooth
			}
			Plugins.HookAddCode(this,"ContrChart.AddQuick_begin",procedure,listFees);
			if(ProceduresArea.IsOn()) {
				ChartEntry_AddQuick(procedure,listFees);//MA-ROUTE-PROC, ControlChart.Routed.cs
				return;
			}
			Pd.FillIfNeeded(EnumPdTable.Procedure);
			if(!AddProcHelper(procedure,listFees)) { //Procedure was deleted.
				return;
			}
			ChartModules.AddProcSetCompleteHelper(procedure);
			logComplCreate(procedure);
			PreAuthReminder_Queue(procedure);//26.1 carrier preauth reminder, in ControlChart.PreAuth.cs.
		}

		private void ClearButtons() {
			//unfortunately, these colors no longer show since the XP button style was introduced.
			butM.IsChosen=false;
			butOI.IsChosen=false;
			butD.IsChosen=false;
			butL.IsChosen=false;
			butL5.IsChosen=false;
			butBF.IsChosen=false;
			butV.IsChosen=false;
			textSurf.Text="";
			listDx.SelectedIndex=-1;
			//listProcButtons.SelectedIndex=-1;
			listViewButtons.SelectedIndices.Clear();
			if(_isDrawingAnswer && textProcCode.Focused) {
				return;//an answer that comes while somebody types a code: what is typed stays, and the hint does not get into it
			}
			textProcCode.Text=Lan.g(this,"Type Proc Code");
		}

		private void DeleteRows() {
			List<DataRow> listDataRowsSelected=gridProg.SelectedTags<DataRow>();
			if(listDataRowsSelected.IsNullOrEmpty()) {
				MessageBox.Show(Lan.g(this,"Please select an item first."));
				return;
			}
			//FB-3d (docs/specs/fb3-revisions.md, section 5): Yes and No, Yes the default, as Tx Plan's Delete asks.
			string question=listDataRowsSelected.Count==1 ? Lan.g(this,"Delete the selected item?")
				: Lan.g(this,"Delete the")+" "+listDataRowsSelected.Count+" "+Lan.g(this,"selected items?");
			if(!MsgBox.Show(MsgBoxButtons.YesNo,question)) {
				return;
			}
			using ApiSaveScope apiSaveScope=SavesOfChart();//READS-CHART: from the menu and from the Delete key
			int countSkippedSecurity=0;
			int countSkippedRxSecurity=0;
			int countSkippedSheetSecurity=0;
			int countSkippedCannotDelete=0;
			int countSkippedC=0;
			int countSkippedAttached=0;
			int countSkippedLinkedToOrthoCase=0;
			int countSkippedAttachedToPreauth=0;
			List<long> listProcNumsSelected=listDataRowsSelected
				.Where(x => PIn.Long(x["ProcNum"].ToString())!=0)
				.Select(x => PIn.Long(x["ProcNum"].ToString())).ToList();
			PatientData pdForDelete=GetPdForDelete();//READS-CHART
			if(pdForDelete==Pd) {
				Pd.ClearAndFill(EnumPdTable.Procedure,EnumPdTable.Appointment);
				List<Procedure> listProceduresSelected=Pd.ListProcedures.FindAll(x => listProcNumsSelected.Contains(x.ProcNum));
				string message=Appointments.CheckRequiredProcForApptType(listProceduresSelected,pd:Pd);
				if(message!=""){
					MsgBox.Show(message);
					return;
				}
				if(PrefC.GetBool(PrefName.ApptsRequireProc)) {
					List<Appointment> listAppointmentsEmpty=Appointments.GetApptsGoingToBeEmpty(listProceduresSelected,pd:Pd);
					if(listAppointmentsEmpty.Count>0) {
						MsgBox.Show("At least one procedure must be attached to the appointment.");
						return;
					}
				}
				Pd.Clear(EnumPdTable.ClaimProc,EnumPdTable.OrthoCase,EnumPdTable.PaySplit,EnumPdTable.ProcGroupItem);
			}
			if(ProceduresArea.IsOn()) {//the procedures first: when the API refuses them, nothing else is deleted either
				listDataRowsSelected=listDataRowsSelected.OrderBy(x => PIn.Long(x["ProcNum"].ToString())==0).ToList();
			}
			List<Procedure> listProceduresToDelete=new List<Procedure>();
			bool isProceduresSent=false;
			bool TryDeleteProcedures() {//MA-ROUTE-PROC: all of them in one call
				if(!ProceduresArea.IsOn() || isProceduresSent) {
					return true;
				}
				isProceduresSent=true;
				return TryDeleteProceduresRouted(listProceduresToDelete,ref countSkippedSecurity,ref countSkippedC,ref countSkippedAttached,ref countSkippedLinkedToOrthoCase,
					ref countSkippedAttachedToPreauth);
			}
			for(int i=0;i<listDataRowsSelected.Count;i++) {
				long procNum=PIn.Long(listDataRowsSelected[i]["ProcNum"].ToString());
				if(procNum==0 && !TryDeleteProcedures()) {
					ModuleSelected(Pd.PatNum);
					return;
				}
				long rxNum=PIn.Long(listDataRowsSelected[i]["RxNum"].ToString());
				long sheetNum=PIn.Long(listDataRowsSelected[i]["SheetNum"].ToString(),false);
				OrthoProcLink orthoProcLink=null;
				if(procNum!=0) {
					pdForDelete.FillIfNeeded(EnumPdTable.OrthoCase);
					orthoProcLink=pdForDelete.ListOrthoProcLinks.Find(x=>x.ProcNum==procNum);
				}
				EnumSkippedRow enumSkippedRow=CanDeleteRow(listDataRowsSelected[i],isCheckDb:false,orthoProcLink,pdKnown:pdForDelete);
				switch(enumSkippedRow) {
					case EnumSkippedRow.Security:
						countSkippedSecurity++;
						continue;
					case EnumSkippedRow.RxSecurity:
						countSkippedRxSecurity++;
						continue;
					case EnumSkippedRow.SheetSecurity:
						countSkippedSheetSecurity++;
						continue;
					case EnumSkippedRow.Complete:
						countSkippedC++;
						continue;
					case EnumSkippedRow.Attached:
						countSkippedAttached++;
						continue;
					case EnumSkippedRow.LinkedToOrthoCase:
						countSkippedLinkedToOrthoCase++;
						continue;
					case EnumSkippedRow.AttachedToPreauth:
						countSkippedAttachedToPreauth++;
						continue;
					case EnumSkippedRow.NoneButCannotDelete://the Delete key comes here for any row; the menu's Delete is off for these
						countSkippedCannotDelete++;
						continue;
					case EnumSkippedRow.None:
						break;
				}
				Sheet sheet=null;
				if(sheetNum!=0) {
					sheet=Sheets.GetSheet(sheetNum);
				}
				//This specific sheet was saved as a document due to it having a procedure grid and cannot be deleted through FormSheetFillEdit
				if(sheet!=null && ImagesCalls.IsOn()) {//MA-ROUTE-FORMS: the API deletes the letter's PDF too, and writes the security log
					if(SetupListsL.TrySave(() => Sheets.Delete(sheet.SheetNum)) && Documents.GetByNum(sheet.DocNum,true)!=null) {
						MsgBox.Show(this,"The letter was deleted, but its PDF is still in Images: it is in use, or another sheet shows it.");
					}
					continue;
				}
				if(sheet!=null) {
					Sheets.Delete(sheet.SheetNum);//just changes status instead of actually removing
					SecurityLogs.MakeLogEntry(EnumPermType.SheetEdit,sheet.PatNum,sheet.Description
						+" "+Lan.g(this,"deleted from")+" "+sheet.DateTimeSheet.ToShortDateString());
					Document document=new Document();
					document=Documents.GetByNum(sheet.DocNum,true);
					if(document!=null) {
						try {
							ImageStore.DeleteDocuments(new List<Document> {document},GetPatFolder());
						}
						catch(Exception ex) {//Image could not be deleted, in use.
							MsgBox.Show(this,ex.Message);
						}
					}
					continue;
				}
				if(procNum!=0 && ProceduresArea.IsOn()) {
					listProceduresToDelete.Add(new Procedure { ProcNum=procNum });//TryDeleteProcedures
					continue;
				}
				if(procNum!=0) {
					try {
						Procedures.Delete(procNum);//also deletes the claimprocs
					}
					catch(Exception ex) {
						MessageBox.Show(ex.Message);
						continue;
					}
					Pd.FillIfNeeded(EnumPdTable.Procedure);
					Procedure procedure=Pd.ListProcedures.Find(x => x.ProcNum==procNum);
					if(procedure!=null) {
						CanadianLabFeeHelper(procedure.ProcNumLab);
					}
					SecurityLogs.MakeLogEntry(EnumPermType.ProcDelete,Pd.PatNum,listDataRowsSelected[i]["ProcCode"].ToString()+" ("+listDataRowsSelected[i]["procStatus"]+"), "
						+PIn.Double(listDataRowsSelected[i]["procFee"].ToString()).ToStringNetFx("c"));
					continue;
				}
				if(rxNum!=0 && ClinicalCalls.IsOn()) {//MA-ROUTE-CHART: the API writes the security log
					ClinicalL.TrySave(() => RxPats.Delete(rxNum));
				}
				else if(rxNum!=0) {
					RxPat rxPat=RxPats.GetRx(rxNum);
					SecurityLogs.MakeLogEntry(EnumPermType.RxEdit,Pd.PatNum,"FROM("+rxPat.RxDate.ToShortDateString()+","+rxPat.Drug+","+RecordReferenceText.Of(RecordKind.Provider,rxPat.ProvNum)+","
						+rxPat.Disp+","+rxPat.Refills+")"+"\r\nTO('deleted')",rxPat.RxNum,rxPat.DateTStamp);
					RxPats.Delete(rxNum);
				}
			}
			if(!TryDeleteProcedures()) {
				ModuleSelected(Pd.PatNum);
				return;
			}
			if(!ProceduresArea.IsOn()) {
				Recalls.Synch(Pd.PatNum);
			}
			if(countSkippedC>0) {
				MessageBox.Show(Lan.g(this,"Not allowed to delete completed procedures from here.")+"\r"
					+countSkippedC.ToString()+" "+Lan.g(this,"item(s) skipped."));
			}
			if(countSkippedLinkedToOrthoCase>0) {
				MessageBox.Show(Lan.g(this,"Not allowed to delete procedures that are linked to ortho cases. "+
					"Detach the procedure or delete the ortho case first.")+"\r"+countSkippedLinkedToOrthoCase.ToString()+" "+Lan.g(this,"item(s) skipped."));
			}
			if(countSkippedSecurity>0) {
				MessageBox.Show(Lan.g(this,"Not allowed to delete procedures due to security.")+"\r"
					+countSkippedSecurity.ToString()+" "+Lan.g(this,"item(s) skipped."));
			}
			if(countSkippedRxSecurity>0) {
				MessageBox.Show(Lan.g(this,"Not allowed to delete Rx due to security.")+"\r"
					+countSkippedRxSecurity.ToString()+" "+Lan.g(this,"item(s) skipped."));
			}
			if(countSkippedSheetSecurity>0) {
				MessageBox.Show(Lan.g(this,"Not allowed to delete sheets due to security.")+"\r"
					+countSkippedSheetSecurity.ToString()+" "+Lan.g(this,"item(s) skipped."));
			}
			if(countSkippedCannotDelete>0) {
				MessageBox.Show(Lan.g(this,"Not a kind of item that is deleted from here.")+"\r"
					+countSkippedCannotDelete.ToString()+" "+Lan.g(this,"item(s) skipped."));
			}
			if(countSkippedAttached>0) {
				MessageBox.Show(Lan.g(this,"Not allowed to delete TP procedures with payments attached.")+"\r"
					+countSkippedAttached.ToString()+" "+Lan.g(this,"item(s) skipped. "));
			}
			if(countSkippedAttachedToPreauth>0) {
				MessageBox.Show(Lan.g(this,"Not allowed to delete the last TP procedure attached to a preauth")+"\r"
					+countSkippedAttachedToPreauth.ToString()+" "+Lan.g(this,"item(s) skipped. "));
			}
			ModuleSelected(Pd.PatNum);
		}

		private void EnterTypedCode() {
			if(!IsEntryDateValid()) {
				return;
			}
			using ApiSaveScope apiSaveScope=SavesOfChart();//READS-CHART
			if(_procStatNew==ProcStat.C) {
				if(!PrefC.GetBool(PrefName.AllowSettingProcsComplete)) {
					MsgBox.Show(this,"Set the procedure complete by setting the appointment complete. "
						+"If you want to be able to set procedures complete, you must turn on that option in Setup | Preferences | Chart - General | Procedures.");
					return;
				}
				//We will call this method again with the real ProcFee once we know it.
				if(!Security.IsAuthorized(EnumPermType.ProcComplCreate,PIn.Date(textDate.Text),ProcedureCodes.GetCodeNum(textProcCode.Text),0)) {
					return;
				}
			}
			if(CultureInfo.CurrentCulture.Name=="en-US" && Regex.IsMatch(textProcCode.Text,@"^\d{4}$")) {//if exactly 4 digits
				if(!ProcedureCodes.GetContainsKey(textProcCode.Text)) {//4 digit code is not found
					textProcCode.Text="D"+textProcCode.Text;
				}
				else { //or if it's a 4 digit code that's hidden, also add the D
					ProcedureCode procedureCode1=ProcedureCodes.GetProcCode(textProcCode.Text);
					if(Defs.GetHidden(DefCat.ProcCodeCats,procedureCode1.ProcCat)) {
						textProcCode.Text="D"+textProcCode.Text;
					}
				}
			}
			if(!ProcedureCodes.IsValidCode(textProcCode.Text)) {
				MessageBox.Show(Lan.g(this,"Invalid code."));
				//textProcCode.Text="";
				textProcCode.SelectionStart=textProcCode.Text.Length;
				return;
			}
			if(Defs.GetHidden(DefCat.ProcCodeCats,ProcedureCodes.GetProcCode(textProcCode.Text).ProcCat)) {//if the category is hidden
				MessageBox.Show($"{Lan.g(this,"Code is in a hidden category and cannot be added from here")}: {textProcCode.Text}");
				textProcCode.SelectionStart=textProcCode.Text.Length;
				return;
			}
			//Do not return past this point---------------------------------------------------------------------------------
			ProcedureCode procedureCode=ProcedureCodes.GetProcCode(textProcCode.Text);
			List<Fee> listFees=GetFeesForEntry(new List<ProcedureCode>(){ procedureCode });
			List<string> listProcCodes=new List<string>();
			//broken appointment procedure codes shouldn't trigger DateFirstVisit update.
			if(!ProceduresArea.IsOn() && textProcCode.Text!="D9986" && textProcCode.Text!="D9987") {
				Procedures.SetDateFirstVisit(DateTime.Today,1,Pd.Patient);
			}
			TreatmentArea treatmentArea;
			Procedure procedure;
			for(int n=0;n==0 || n<_toothChartRelay.SelectedTeeth.Count;n++) {//always loops at least once.
				procedure=new Procedure();//this will be an insert, so no need to set CurOld
				procedure.ProcStatus=ProcStat.D;
				procedure.CodeNum=ProcedureCodes.GetCodeNum(textProcCode.Text);
				bool isValid=true;
				treatmentArea=procedureCode.TreatArea;//ProcedureCodes.GetProcCode(ProcCur.CodeNum).TreatArea;
				if((treatmentArea==TreatmentArea.None
					|| treatmentArea==TreatmentArea.Arch
					|| treatmentArea==TreatmentArea.Mouth
					|| treatmentArea==TreatmentArea.Quad
					|| treatmentArea==TreatmentArea.Sextant
					|| treatmentArea==TreatmentArea.ToothRange)
					&& n>0) {//the only two left are tooth and surf
					continue;//only entered if n=0, so they don't get entered more than once.
				}
				else if(procedureCode.AreaAlsoToothRange) { // if AreaAlsoToothRange==true and procedureCode set for Quad or Arch
					if(_toothChartRelay.SelectedTeeth.Count==0) {
						AddProcedure(procedure,listFees);
					}
					else { 
						if(treatmentArea==TreatmentArea.Arch) { 
							AddArchProcsWithToothRange(procedure,listFees);
						}
						else if(treatmentArea==TreatmentArea.Quad) {
							AddQuadProcsWithToothRange(procedure,listFees);
						}
					}
				}
				else if(treatmentArea==TreatmentArea.Quad) {
					AddQuadProcs(procedure,listFees);
				}
				else if(treatmentArea==TreatmentArea.Surf) {
					if(_toothChartRelay.SelectedTeeth.Count==0) {
						isValid=false;
					}
					else {
						procedure.ToothNum=_toothChartRelay.SelectedTeeth[n];
					}
					if(textSurf.Text=="") {
						isValid=false;
					}
					else {
						procedure.Surf=SurfFromDisplayCharting(procedure,textSurf.Text);//it's ok if toothnum is invalid
					}
					if(isValid) {
						AddQuick(procedure,listFees);
					}
					else {
						AddProcedure(procedure,listFees);
					}
				}
				else if(treatmentArea==TreatmentArea.Tooth) {
					if(_toothChartRelay.SelectedTeeth.Count==0) {
						AddProcedure(procedure,listFees);
					}
					else {
						procedure.ToothNum=_toothChartRelay.SelectedTeeth[n];
						AddQuick(procedure,listFees);
					}
				}
				else if(treatmentArea==TreatmentArea.ToothRange) {
					if(_toothChartRelay.SelectedTeeth.Count==0) {
						AddProcedure(procedure,listFees);
					}
					else {
						procedure.ToothRange="";
						for(int b=0;b<_toothChartRelay.SelectedTeeth.Count;b++) {
							if(b!=0) procedure.ToothRange+=",";
							procedure.ToothRange+=_toothChartRelay.SelectedTeeth[b];
						}
						AddQuick(procedure,listFees);
					}
				}
				else if(treatmentArea==TreatmentArea.Arch) {
					if(_toothChartRelay.SelectedTeeth.Count==0) {
						AutoCodeItem autoCodeItem=null;
						if(AutoCodeItems.GetContainsKey(procedure.CodeNum)) { 
							autoCodeItem=AutoCodeItems.GetListForCode(AutoCodeItems.GetOne(procedure.CodeNum).AutoCodeNum)
								.FirstOrDefault(x => x.CodeNum==procedure.CodeNum);
						}
						List<AutoCodeCond> listAutoCodeCond=new List<AutoCodeCond>();
						if(autoCodeItem!=null) {
							listAutoCodeCond=AutoCodeConds.GetListForItem(autoCodeItem.AutoCodeItemNum);
						}
						if(listAutoCodeCond.Count==1) {
							if(listAutoCodeCond[0].Cond==AutoCondition.Maxillary) {
								procedure.Surf="U";
							}
							else if(listAutoCodeCond[0].Cond==AutoCondition.Mandibular) {
								procedure.Surf="L";
							}
						}
						else {
							procedure.Surf=CodeMapping.GetArchSurfaceFromProcCode(ProcedureCodes.GetProcCode(procedure.CodeNum));
						}
						AddProcedure(procedure,listFees);
						continue;
					}
					List<string> listArches = Tooth.GetArchesForTeeth(_toothChartRelay.SelectedTeeth);
					for(int i = 0;i<listArches.Count;i++) {
						Procedure procedureCopy =procedure.Copy();
						procedureCopy.Surf=listArches[i];
						AddQuick(procedureCopy,listFees);
					}
				}
				else if(treatmentArea==TreatmentArea.Sextant) {
					AddProcedure(procedure,listFees);
				}
				else {//mouth
					AddQuick(procedure,listFees);
				}
				listProcCodes.Add(ProcedureCodes.GetProcCode(procedure.CodeNum).ProcCode);
			}//end of for n loop selected teeth
			if(!ChartEntry_Send()) {
				listProcCodes.Clear();
			}
			//this was requiring too many irrelevant queries and going too slowly   //ModuleSelected(PatCur.PatNum);
			RefreshMarks(EnumPdTable.ToothInitial);
			ClearButtons();
			FillProgNotes();
			textProcCode.Text="";
			textProcCode.Select();
			if(_procStatNew==ProcStat.C) {
				AutomationL.Trigger(EnumAutomationTrigger.ProcedureComplete,listProcCodes,Pd.PatNum);
			}
			SignalBillingList();
		}

		///<summary>If quickbutton, then pass in procButtonQuick and set procButton to null.</summary>
		private void ProcButtonClicked(ProcButton procButton,ProcButtonQuick procButtonQuick=null) {
			EnterCodes(procButton,procButtonQuick,null);
		}

		///<summary>What a procedure button enters. listCodeNumsChosen: CODES-SEVERAL, the codes chosen in the Procedure Codes list instead, without a button; null for a button.</summary>
		private void EnterCodes(ProcButton procButton,ProcButtonQuick procButtonQuick,List<long> listCodeNumsChosen) {
			if(!IsEntryDateValid()) {
				return;
			}
			using ApiSaveScope apiSaveScope=SavesOfChart();//READS-CHART
			if(_procStatNew==ProcStat.C) {
				if(!PrefC.GetBool(PrefName.AllowSettingProcsComplete)) {
					MsgBox.Show(this,"Set the procedure complete by setting the appointment complete. "
						+"If you want to be able to set procedures complete, you must turn on that option in Setup | Preferences | Chart - General | Procedures.");
					return;
				}
				//Of chosen codes some may be allowed before the lock date: that was asked before the list opened, and each is asked about by its code as it is entered.
				if(listCodeNumsChosen==null && !Security.IsAuthorized(EnumPermType.ProcComplCreate,PIn.Date(textDate.Text))) {
					return;
				}
			}
			bool isValid;
			TreatmentArea treatmentArea;
			int quadCount=0;//automates quadrant codes.
			List<long> listCodeNums;
			List<long> listAutoCodeNums;
			if(listCodeNumsChosen!=null) {
				listCodeNums=listCodeNumsChosen;
				listAutoCodeNums=new List<long>();
			}
			else if(procButton==null) {//Quick Button
				listCodeNums=new List<long>();
				listCodeNums.Add(ProcedureCodes.GetCodeNum(procButtonQuick.CodeValue));
				if(listCodeNums[0]==0) {
					MessageBox.Show(this,Lan.g(this,"Procedure code does not exist in database")+" : "+procButtonQuick.CodeValue);
					return;
				}
				listAutoCodeNums=new List<long>();
			}
			else {//Proc Button
				listCodeNums=ProcButtonItems.GetCodeNumListForButton(procButton.ProcButtonNum);
				listAutoCodeNums=ProcButtonItems.GetAutoListForButton(procButton.ProcButtonNum);
			}
			//It is very important that we stop users here before entering any procedures or doing any automation.
			for(int i = 0;i<listAutoCodeNums.Count;i++) {
				if(!AutoCodes.GetContainsKey(listAutoCodeNums[i])) {
					MsgBox.Show(this,$"The procedure button '{procButton.Description}' contains an invalid AutoCode.\r\n" +
						$"Run {nameof(DatabaseMaintenances.ProcButtonItemsDeleteWithInvalidAutoCode)} in the Database Maintenance Tool and try again.");
					return;
				}
				AutoCode autoCode=AutoCodes.GetOne(listAutoCodeNums[i]);
				if(AutoCodeItems.GetListForCode(autoCode.AutoCodeNum).Count==0) {
					//AutoCode is not setup correctly.
					MessageBox.Show(this,Lan.g(this,"The following AutoCode has no associated Procedure Codes: ")+"\r\n"+autoCode.Description+"\r\n"
						+Lan.g(this,"AutoCode must be setup correctly before it can be used with a Quick Proc Button."));
					return;
				}
			}
			//Do not return past this point---------------------------------------------------------------------------------
			List<ProcedureCode> listProcedureCodes=new List<ProcedureCode>();//just for the fee info
			for(int i=0;i<listCodeNums.Count;i++) {
				listProcedureCodes.Add(ProcedureCodes.GetProcCode(listCodeNums[i]));//could be a harmless empty code
			}
			string toothNumString;
			for(int i=0;i<listAutoCodeNums.Count;i++) {//this is just a quick loop for fees. The real one is down further
				for(int n=0;n==0 || n<_toothChartRelay.SelectedTeeth.Count;n++) {
					isValid=true;
					if(_toothChartRelay.SelectedTeeth.Count!=0) {
						toothNumString=_toothChartRelay.SelectedTeeth[n];
					}
					else {
						toothNumString="";
					}
					string surf="";
					if(textSurf.Text=="5" && CultureInfo.CurrentCulture.Name.EndsWith("CA")) {
						surf="V";
					}
					else {
						surf=Tooth.SurfTidyForClaims(textSurf.Text,toothNumString);
					}
					bool isAdditional=n>0;
					bool willBeMissing=WillBeMissing(toothNumString);//db call, but this NEEDS to happen.
					long codeNum=AutoCodeItems.GetCodeNum(listAutoCodeNums[i],toothNumString,surf,isAdditional,Pd.PatNum,Pd.Patient.Age,willBeMissing);
					listProcedureCodes.Add(ProcedureCodes.GetProcCode(codeNum));
				}
			}
			List<Fee> listFees=GetFeesForEntry(listProcedureCodes);
			//If there are any codes in the list that are NOT 9986s and 9987s, then set the date first visit.
			if(!ProceduresArea.IsOn()
				&& listCodeNums.Any(x => ProcedureCodes.GetStringProcCode(x) != "D9986" && ProcedureCodes.GetStringProcCode(x) != "D9987")) {
				Procedures.SetDateFirstVisit(DateTime.Today,1,Pd.Patient);
			}
			List<string> listProcCodes=new List<string>();
			//"Bug fix" for Dr. Lazar-------------
			bool isPeriapicalSix=false;
			if(listCodeNums.Count==6) {//quick check before checking all codes. So that the program isn't slowed down too much.
				string tempVal="";
				for(int i = 0;i<listCodeNums.Count;i++) {
					tempVal+=ProcedureCodes.GetProcCode(listCodeNums[i]).AbbrDesc;
				}
				if(tempVal=="PAPA+PA+PA+PA+PA+") {
					isPeriapicalSix=true;
					_toothChartRelay.SelectedTeeth.Clear();//set tooth numbers later
				}
			}
			Procedure procedure=null;
			_listProceduresCharted=new List<Procedure>();
			long patNum=Pd.PatNum;
			CodesLeftOut codesLeftOut=listCodeNumsChosen==null ? null : new CodesLeftOut(Pd.Patient);
			long[] arrayPriorityNumsVisit=ButtonVisits_GetPriorities(procButton,listCodeNums);//FB-3e: each code's visit as a priority
			if(arrayPriorityNumsVisit==null) {//said already
				_listProceduresCharted=null;
				return;
			}
			try {
			_codesLeftOut=codesLeftOut;
			for(int i=0;i<listCodeNums.Count;i++) {
				_priorityNumVisit=arrayPriorityNumsVisit[i];//FB-3e
				//needs to loop at least once, regardless of whether any teeth are selected.
				for(int n=0;n==0 || n<_toothChartRelay.SelectedTeeth.Count;n++) {
					isValid=true;
					procedure=new Procedure();//insert, so no need to set CurOld
					procedure.CodeNum=ProcedureCodes.GetProcCode(listCodeNums[i]).CodeNum;
					treatmentArea=ProcedureCodes.GetProcCode(procedure.CodeNum).TreatArea;
					if(_codesLeftOut!=null && (_codesLeftOut.IsAny || _codesLeftOut.IsUserGone || Pd.PatNum!=patNum)) {//one before it could not be sent, or a window outlived its user: the rest is named instead
						bool isByTooth=treatmentArea==TreatmentArea.Tooth || treatmentArea==TreatmentArea.Surf;
						if(n==0 || isByTooth) {
							_codesLeftOut.Add(procedure.CodeNum,isByTooth && n<_toothChartRelay.SelectedTeeth.Count ? _toothChartRelay.SelectedTeeth[n] : "");
						}
						continue;
					}
					//"Bug fix" for Dr. Lazar-------------
					if(isPeriapicalSix) {
						//PA code is already set to treatment area mouth by default.
						procedure.ToothNum=",8,14,19,24,30".Split(',')[i];//first code has tooth num "";
						if(i==0) {
							treatmentArea=TreatmentArea.Mouth;
						}
						else {
							treatmentArea=TreatmentArea.Tooth;
						}
					}
					if((treatmentArea==TreatmentArea.None
						|| treatmentArea==TreatmentArea.Arch
						|| treatmentArea==TreatmentArea.Mouth
						|| treatmentArea==TreatmentArea.Quad
						|| treatmentArea==TreatmentArea.Sextant
						|| treatmentArea==TreatmentArea.ToothRange)
						&& n>0) 
					{//the only two left are tooth and surf
						continue;//only entered if n=0, so they don't get entered more than once.
					}
					else if(ProcedureCodes.GetProcCode(procedure.CodeNum).AreaAlsoToothRange) { // if AreaAlsoToothRange==true and procedureCode set for Quad or Arch
						if(_toothChartRelay.SelectedTeeth.Count==0) {
							AddProcedure(procedure,listFees);
						}
						else { 
							if(treatmentArea==TreatmentArea.Arch) { 
								AddArchProcsWithToothRange(procedure,listFees);
							}
							else if(treatmentArea==TreatmentArea.Quad) {
								AddQuadProcsWithToothRange(procedure,listFees);
							}
						}
					}
					else if(treatmentArea==TreatmentArea.Quad) {
						if(_toothChartRelay.SelectedTeeth.Count==0 && listCodeNumsChosen!=null) {
							AddProcedure(procedure,listFees);//a button is set up with its quadrants in this order; here nobody said which it is
						}
						else if(_toothChartRelay.SelectedTeeth.Count==0) {
							switch(quadCount%4) {
								case 0: procedure.Surf="UR"; break;
								case 1: procedure.Surf="UL"; break;
								case 2: procedure.Surf="LL"; break;
								case 3: procedure.Surf="LR"; break;
							}
							quadCount++;
							if(procButtonQuick!=null && !string.IsNullOrWhiteSpace(procButtonQuick.Surf)) {//from quick buttons only.
								procedure.Surf=SurfFromDisplayCharting(procedure,procButtonQuick.Surf);
							}
							AddQuick(procedure,listFees);
						}
						else {
							AddQuadProcs(procedure,listFees);
						}
					}
					else if(treatmentArea==TreatmentArea.Surf) {
						if(_toothChartRelay.SelectedTeeth.Count==0) {
							isValid=false;
						}
						else {
							procedure.ToothNum=_toothChartRelay.SelectedTeeth[n];
						}
						if(textSurf.Text=="" && procButtonQuick==null) {
							isValid=false;// Pre-ODButtonPanel behavior
						}
						else if(procButtonQuick!=null && procButtonQuick.Surf=="") {
							isValid=false; // ODButtonPanel behavior
						}
						else {
							procedure.Surf=SurfFromDisplayCharting(procedure,textSurf.Text);//it's ok if toothnum is not valid.
							if(procButtonQuick!=null && !string.IsNullOrWhiteSpace(procButtonQuick.Surf)) {//from quick buttons only.
								procedure.Surf=SurfFromDisplayCharting(procedure,procButtonQuick.Surf);
								if(string.IsNullOrWhiteSpace(procedure.Surf)) {
									//QuickButton setup with a surface that is invalid for the selected tooth.  User should manually select surfaces via FormProcEdit.
									isValid=false;
								}
								//ProcCur.Surf=pbq.Surf;
							}
						}
						if(isValid) {
							AddQuick(procedure,listFees);
						}
						else {
							AddProcedure(procedure,listFees);
						}
					}
					else if(treatmentArea==TreatmentArea.Tooth) {
						if(isPeriapicalSix) {
							AddQuick(procedure,listFees);
						}
						else if(_toothChartRelay.SelectedTeeth.Count==0) {
							AddProcedure(procedure,listFees);
						}
						else {
							procedure.ToothNum=_toothChartRelay.SelectedTeeth[n];
							AddQuick(procedure,listFees);
						}
					}
					else if(treatmentArea==TreatmentArea.ToothRange) {
						if(_toothChartRelay.SelectedTeeth.Count==0) {
							AddProcedure(procedure,listFees);
						}
						else {
							procedure.ToothRange="";
							for(int b=0;b<_toothChartRelay.SelectedTeeth.Count;b++) {
								if(b!=0) procedure.ToothRange+=",";
								procedure.ToothRange+=_toothChartRelay.SelectedTeeth[b];
							}
							AddQuick(procedure,listFees);
						}
					}
					else if(treatmentArea==TreatmentArea.Arch) {
						if(_toothChartRelay.SelectedTeeth.Count==0) {
							procedure.Surf=CodeMapping.GetArchSurfaceFromProcCode(ProcedureCodes.GetProcCode(procedure.CodeNum));
							AddProcedure(procedure,listFees);
							continue;
						}
						List<string> listArches = Tooth.GetArchesForTeeth(_toothChartRelay.SelectedTeeth);
						for(int j = 0;j<listArches.Count;j++) {
							Procedure procedureCopy =procedure.Copy();
							procedureCopy.Surf=listArches[j];
							AddQuick(procedureCopy,listFees);
						}
					}
					else if(treatmentArea==TreatmentArea.Sextant) {
						AddProcedure(procedure,listFees);
					}
					else {//mouth
						AddQuick(procedure,listFees);
					}
					listProcCodes.Add(ProcedureCodes.GetProcCode(procedure.CodeNum).ProcCode);
				}//n selected teeth
			}//end Part 1 checking for ProcCodes, now will check for AutoCodes
			}
			finally {
				_priorityNumVisit=0;//FB-3e: the Auto Codes and every other entry take the Priority box
				_codesLeftOut=null;
			}
			if(codesLeftOut!=null && (codesLeftOut.IsUserGone || Pd.PatNum!=patNum)) {//what is on the screen now is somebody else's
				_listProceduresCharted=null;
				_listProceduresToEnter.ForEach(x => codesLeftOut.Add(x.CodeNum,x.ToothNum));
				_listProceduresToEnter=new List<Procedure>();
				codesLeftOut.Tell(this,isPatientNamed:true);
				return;
			}
			for(int i=0;i<listAutoCodeNums.Count;i++) {
				for(int n=0;n==0 || n<_toothChartRelay.SelectedTeeth.Count;n++) {
					isValid=true;
					if(_toothChartRelay.SelectedTeeth.Count!=0) {
						toothNumString=_toothChartRelay.SelectedTeeth[n];
					}
					else {
						toothNumString="";
					}
					procedure=new Procedure();//this will be an insert, so no need to set CurOld
					//Clean to db
					string surf="";
					//For Canadians, when the only surface charted is 5, we need to not remove the 5 so that the correct one surface auto code is found.
					//However, if multiple surfaces are chated with the 5 then we need to remove the 5 because the surface is redundant.  E.g. B5 -> B
					if(textSurf.Text=="5" && CultureInfo.CurrentCulture.Name.EndsWith("CA")) {//Canadian. en-CA or fr-CA
						//5 is the Canadian equivalent of V and V is how we save it to the database.
						//We have to do this little extra step right here because SurfTidyForClaims() ignores the 5 surface because it Converts db to claim value.
						surf="V";
					}
					else {
						surf=Tooth.SurfTidyForClaims(textSurf.Text,toothNumString);
					}
					procedure.IsAdditional=n>0;	//This is used for determining the correct autocode in a little bit.
					bool willBeMissing=WillBeMissing(toothNumString);
					procedure.CodeNum=AutoCodeItems.GetCodeNum(listAutoCodeNums[i],toothNumString,surf,procedure.IsAdditional,Pd.PatNum,Pd.Patient.Age,willBeMissing);
					treatmentArea=ProcedureCodes.GetProcCode(procedure.CodeNum).TreatArea;
					if((treatmentArea==TreatmentArea.None
						|| treatmentArea==TreatmentArea.Arch
						|| treatmentArea==TreatmentArea.Mouth
						|| treatmentArea==TreatmentArea.Quad
						|| treatmentArea==TreatmentArea.Sextant
						|| treatmentArea==TreatmentArea.ToothRange)
						&& n>0)
					{//the only two left are tooth and surf
						continue;//only entered if n=0, so they don't get entered more than once.
					}
					else if(treatmentArea==TreatmentArea.Quad) {
						if(toothNumString=="") {
							switch(quadCount%4) {
								case 0: procedure.Surf="UR"; break;
								case 1: procedure.Surf="UL"; break;
								case 2: procedure.Surf="LL"; break;
								case 3: procedure.Surf="LR"; break;
							}
							quadCount++;
							AddQuick(procedure,listFees);
						}
						else {
							AddQuadProcs(procedure,listFees);
						}
					}
					else if(treatmentArea==TreatmentArea.Surf) {
						if(_toothChartRelay.SelectedTeeth.Count==0) {
							isValid=false;
						}
						else {
							procedure.ToothNum=_toothChartRelay.SelectedTeeth[n];
						}
						if(textSurf.Text=="") {
							isValid=false;
						}
						else {
							procedure.Surf=SurfFromDisplayCharting(procedure,textSurf.Text);//it's ok if toothnum is invalid
						}
						
						if(isValid) {
							AddQuick(procedure,listFees);
						}
						else {
							AddProcedure(procedure,listFees);
						}
					}
					else if(treatmentArea==TreatmentArea.Tooth) {
						if(_toothChartRelay.SelectedTeeth.Count==0) {
							AddProcedure(procedure,listFees);
						}
						else {
							procedure.ToothNum=_toothChartRelay.SelectedTeeth[n];
							AddQuick(procedure,listFees);
						}
					}
					else if(treatmentArea==TreatmentArea.ToothRange) {
						if(_toothChartRelay.SelectedTeeth.Count==0) {
							AddProcedure(procedure,listFees);
						}
						else {
							if (_toothChartRelay.SelectedTeeth.All(x => Tooth.IsMaxillary(x))
								|| _toothChartRelay.SelectedTeeth.All(x => !Tooth.IsMaxillary(x)))
							{
								procedure.ToothRange="";
								for(int b=0;b<_toothChartRelay.SelectedTeeth.Count;b++) {
									if(b!=0) {
										procedure.ToothRange+=",";
									}
									procedure.ToothRange+=_toothChartRelay.SelectedTeeth[b];
								}
								AddQuick(procedure,listFees);
							}
							else {
								string maxToothList="";
								string manToothList="";
								for (int j=0;j<_toothChartRelay.SelectedTeeth.Count;j++) {
									if (Tooth.IsMaxillary(_toothChartRelay.SelectedTeeth[j])) {
										if(!string.IsNullOrEmpty(maxToothList)) {
											maxToothList+=",";
										}
										maxToothList+=_toothChartRelay.SelectedTeeth[j];
									}
									else {
										if(!string.IsNullOrEmpty(manToothList)) {
											manToothList+=",";
										}
										manToothList+=_toothChartRelay.SelectedTeeth[j];
									}
								}
								procedure.ToothRange=maxToothList;
								string toothNum=maxToothList.Split(',')[0];
								procedure.CodeNum=AutoCodeItems.GetCodeNum(listAutoCodeNums[i],toothNum,surf:"",procedure.IsAdditional,Pd.PatNum,Pd.Patient.Age,willBeMissing);
								AddQuick(procedure.Copy(),listFees);//what a click enters is sent at its end, and by then the same object has the values of the lower arch
								listProcCodes.Add(ProcedureCodes.GetProcCode(procedure.CodeNum).ProcCode);//the lower one's is added below
								procedure.ToothRange=manToothList;
								toothNum=manToothList.Split(',')[0];
								procedure.CodeNum=AutoCodeItems.GetCodeNum(listAutoCodeNums[i],toothNum,surf:"",procedure.IsAdditional,Pd.PatNum,Pd.Patient.Age,willBeMissing);
								AddQuick(procedure,listFees);
							}
						}
					}
					else if(treatmentArea==TreatmentArea.Arch) {
						if(_toothChartRelay.SelectedTeeth.Count==0) {
							procedure.Surf=CodeMapping.GetArchSurfaceFromProcCode(ProcedureCodes.GetProcCode(procedure.CodeNum));
							AddProcedure(procedure,listFees);
							continue;
						}
						List<string> listArches = Tooth.GetArchesForTeeth(_toothChartRelay.SelectedTeeth);
						for(int j=0;j<listArches.Count;j++) {//U,L, or U and L
							procedure.Surf=listArches[j];//U or L
							string toothNum="1";
							if(listArches[j]=="L"){
								toothNum="32";
							}
							//GetCodeNum ignores arch(surf) and only uses toothNum
							procedure.CodeNum=AutoCodeItems.GetCodeNum(listAutoCodeNums[i],toothNum,surf:"",procedure.IsAdditional,Pd.PatNum,Pd.Patient.Age,willBeMissing);
							AddQuick(procedure.Copy(),listFees);//as above
							if(j<listArches.Count-1) {
								listProcCodes.Add(ProcedureCodes.GetProcCode(procedure.CodeNum).ProcCode);//the last one's is added below
							}
						}
					}
					else if(treatmentArea==TreatmentArea.Sextant) {
						AddProcedure(procedure,listFees);
					}
					else {//mouth
						AddQuick(procedure,listFees);
					}
					listProcCodes.Add(ProcedureCodes.GetProcCode(procedure.CodeNum).ProcCode);
				}//n selected teeth
			}//for i
			//this was requiring too many irrelevant queries and going too slowly   //ModuleSelected(PatCur.PatNum);			
			if(codesLeftOut!=null && codesLeftOut.IsAny) {//why was said already
				if(_listProceduresToEnter.Count>0) {//chosen before the one that could not be entered
					ChartEntry_Send();
				}
				codesLeftOut.Tell(this);
				listProcCodes.Clear();
			}
			else if(!ChartEntry_Send(procButton,listAutoCodeNums.Count>0)) {//MA-ROUTE-PROC: with the button's multi-visit groups
				listProcCodes.Clear();
			}
			RefreshMarks(EnumPdTable.ToothInitial);
			if(!ProceduresArea.IsOn() && procButton!=null && procButton.IsMultiVisit) {
				//There are many complicated paths which might cause some of the procedures to be deleted (such as user cancel).
				//Refresh the procedures from the database to ensure the ones that we group together actually exist.
				_listProceduresCharted=Procedures.GetManyProc(_listProceduresCharted.Select(x => x.ProcNum).Where(x => x!=0).ToList(),false)
					.FindAll(x => x.ProcStatus!=ProcStat.D);
				if(listAutoCodeNums.Count>0) {
					ProcMultiVisits.CreateGroup(_listProceduresCharted);//Add all procedures within the procedure button to one group since there is an Auto code (ex Bridge).
				}
				else {
					//Create multi visit groups for each tooth that are not in a ToothRange
					for(int i=0;i<_toothChartRelay.SelectedTeeth.Count;i++) {
						List<Procedure> listProceduresTooth=_listProceduresCharted.FindAll(x => x.ToothNum==_toothChartRelay.SelectedTeeth[i] && x.ToothRange=="");
						ProcMultiVisits.CreateGroup(listProceduresTooth);
					}
					if(_toothChartRelay.SelectedTeeth.Count==0){
						List<Procedure> listProceduresTeeth=_listProceduresCharted.FindAll(x => !string.IsNullOrEmpty(x.ToothNum) && x.ToothRange=="");
						List<string> listDistinctToothNumbers=listProceduresTeeth.Select(x => x.ToothNum).ToList();
						listDistinctToothNumbers=listDistinctToothNumbers.Distinct().ToList();
						for(int i=0;i<listDistinctToothNumbers.Count;i++) {
							List<Procedure> listProceduresTeethMatches=listProceduresTeeth.FindAll(x => x.ToothNum==listDistinctToothNumbers[i]).ToList();
							ProcMultiVisits.CreateGroup(listProceduresTeethMatches);
						}
					}
					//Add any leftover procedures to it's own group
					List<Procedure> listProceduresRanged=_listProceduresCharted.FindAll(x => x.ToothNum=="");
					ProcMultiVisits.CreateGroup(listProceduresRanged);
				}
			}
			_listProceduresCharted=null;
			ClearButtons();
			FillProgNotes();
			if(_procStatNew==ProcStat.C) {
				AutomationL.Trigger(EnumAutomationTrigger.ProcedureComplete,listProcCodes,Pd.PatNum);
				Pd.FillIfNeeded(EnumPdTable.Procedure);
			}
			SignalBillingList();
			ModuleSelected(Pd.PatNum);
		}

		private void UpdateSurf() {
			textSurf.Text="";
			if(_toothChartRelay.SelectedTeeth.Count==0) {
				return;
			}
			if(butM.IsChosen) {
				textSurf.AppendText("M");
			}
			if(butOI.IsChosen) {
				if(ToothGraphic.IsAnterior(_toothChartRelay.SelectedTeeth[0])) {
					textSurf.AppendText("I");
				}
				else {	
					textSurf.AppendText("O");
				}
			}
			if(butD.IsChosen) {
				textSurf.AppendText("D");
			}
			if(butV.IsChosen) {
				if(CultureInfo.CurrentCulture.Name.EndsWith("CA")) {//Canadian. en-CA or fr-CA
					textSurf.AppendText("5");
				}
				else if(ToothGraphic.IsAnterior(_toothChartRelay.SelectedTeeth[0])) {
					textSurf.AppendText("F5");//LINGUAL-V: the facial Class V as shown (Tooth.SurfTidyFromDbToDisplay), read back as V
				}
				else {
					textSurf.AppendText("B5");
				}
			}
			if(butBF.IsChosen) {
				if(ToothGraphic.IsAnterior(_toothChartRelay.SelectedTeeth[0])) {
					if(CultureInfo.CurrentCulture.Name.EndsWith("CA")) {//Canadian. en-CA or fr-CA
						textSurf.AppendText("V");//vestibular
					}
					else {
						textSurf.AppendText("F");
					}
				}
				else {
					textSurf.AppendText("B");
				}
			}
			if(butL.IsChosen) {
				textSurf.AppendText("L");
			}
			if(butL5.IsChosen) {
				textSurf.AppendText("L5");//LINGUAL-V: the lingual Class V, saved as L with the procedure's mark
			}
		}

		///<summary>The surfaces as saved, from the surfaces as typed or chosen (Tooth.SurfTidyFromDisplayToDb). A lingual Class V (L5) is remembered
		///for AddProcHelper, which marks the procedure once it is saved (LINGUAL-V).</summary>
		private string SurfFromDisplayCharting(Procedure procedure,string surfDisplay) {
			string surfDb=Tooth.SurfTidyFromDisplayToDb(surfDisplay,procedure.ToothNum);
			_listProceduresLingualClassV.Remove(procedure);
			if(surfDb.Contains("L") && Tooth.HasLingualClassV(surfDisplay)) {
				_listProceduresLingualClassV.Add(procedure);
			}
			return surfDb;
		}

		public void UserLogOffCommited() {
			NoteRow_UserLeaves();
			_sheetLayoutController?.UserLogOffCommited();//Can be null if user never visted the chart module.
		}
		#endregion Methods - Private Tab - EnterTx

		#region Methods - Private - Tab Movements
		///<summary>Fills all of the toothinitial controls in the various tabs, including movements, hidden, and text drawing.</summary>
		private void FillMovementsAndHidden() {
			#region Movement
			if(_toothChartRelay.SelectedTeeth.Count==0) {
				textShiftM.Text="";
				textShiftO.Text="";
				textShiftB.Text="";
				textRotate.Text="";
				textTipM.Text="";
				textTipB.Text="";
			}
			else {
				textShiftM.Text=
					ToothInitials.GetMovement(Pd.ListToothInitials,_toothChartRelay.SelectedTeeth[0],ToothInitialType.ShiftM).ToStringNetFx();
				textShiftO.Text=
					ToothInitials.GetMovement(Pd.ListToothInitials,_toothChartRelay.SelectedTeeth[0],ToothInitialType.ShiftO).ToStringNetFx();
				textShiftB.Text=
					ToothInitials.GetMovement(Pd.ListToothInitials,_toothChartRelay.SelectedTeeth[0],ToothInitialType.ShiftB).ToStringNetFx();
				textRotate.Text=
					ToothInitials.GetMovement(Pd.ListToothInitials,_toothChartRelay.SelectedTeeth[0],ToothInitialType.Rotate).ToStringNetFx();
				textTipM.Text=
					ToothInitials.GetMovement(Pd.ListToothInitials,_toothChartRelay.SelectedTeeth[0],ToothInitialType.TipM).ToStringNetFx();
				textTipB.Text=
					ToothInitials.GetMovement(Pd.ListToothInitials,_toothChartRelay.SelectedTeeth[0],ToothInitialType.TipB).ToStringNetFx();
				//At this point, all 6 blanks have either a number or 0.
				//As we go through this loop, none of the values will change.
				//The only thing that will happen is that some of them will become blank.
				string move;
				for(int i=1;i<_toothChartRelay.SelectedTeeth.Count;i++) {
					move=ToothInitials.GetMovement(Pd.ListToothInitials,_toothChartRelay.SelectedTeeth[i],ToothInitialType.ShiftM).ToStringNetFx();
					if(textShiftM.Text!=move) {
						textShiftM.Text="";
					}
					move=ToothInitials.GetMovement(Pd.ListToothInitials,_toothChartRelay.SelectedTeeth[i],ToothInitialType.ShiftO).ToStringNetFx();
					if(textShiftO.Text!=move) {
						textShiftO.Text="";
					}
					move=ToothInitials.GetMovement(Pd.ListToothInitials,_toothChartRelay.SelectedTeeth[i],ToothInitialType.ShiftB).ToStringNetFx();
					if(textShiftB.Text!=move) {
						textShiftB.Text="";
					}
					move=ToothInitials.GetMovement(Pd.ListToothInitials,_toothChartRelay.SelectedTeeth[i],ToothInitialType.Rotate).ToStringNetFx();
					if(textRotate.Text!=move) {
						textRotate.Text="";
					}
					move=ToothInitials.GetMovement(Pd.ListToothInitials,_toothChartRelay.SelectedTeeth[i],ToothInitialType.TipM).ToStringNetFx();
					if(textTipM.Text!=move) {
						textTipM.Text="";
					}
					move=ToothInitials.GetMovement(Pd.ListToothInitials,_toothChartRelay.SelectedTeeth[i],ToothInitialType.TipB).ToStringNetFx();
					if(textTipB.Text!=move) {
						textTipB.Text="";
					}
				}
			}
			#endregion Movement
			#region Hidden
			listHidden.Items.Clear();
			_listHiddenTeeth=ToothInitials.GetHiddenTeeth(Pd.ListToothInitials);
			for(int i=0;i<_listHiddenTeeth.Count;i++) {
				listHidden.Items.Add(Tooth.Display(_listHiddenTeeth[i]));
			}
			#endregion Hidden
			#region TextDraw
			listBoxText.Items.Clear();
			_listToothInitialsText=new List<ToothInitial>();
			if(Pd.ListToothInitials!=null){
				_listToothInitialsText=Pd.ListToothInitials.FindAll(x=>x.InitialType==ToothInitialType.Text);
			}
			for(int i=0;i<_listToothInitialsText.Count;i++) {
				listBoxText.Items.Add(_listToothInitialsText[i].GetTextString(),_listToothInitialsText[i]);
			}
			#endregion TextDraw
		}
		#endregion Methods - Private - Tab Movements

		#region Methods - Private - Tab Planned
		///<summary>The Planned Appts grid's columns, the last one Scheduling (SREL-1), the note taking what is left. The grid is in BeginUpdate.</summary>
		private void FillPlannedColumns() {
			gridPlanned.Columns.Clear();
			GridColumn col;
			col=new GridColumn(Lan.g("TablePlannedAppts","#"),25,HorizontalAlignment.Center);
			gridPlanned.Columns.Add(col);
			col=new GridColumn(Lan.g("TablePlannedAppts","Min"),35);
			gridPlanned.Columns.Add(col);
			col=new GridColumn(Lan.g("TablePlannedAppts","Procedures"),140);
			gridPlanned.Columns.Add(col);
			col=new GridColumn(Lan.g("TablePlannedAppts","Note"),60) { IsWidthDynamic=true };
			gridPlanned.Columns.Add(col);
			col=new GridColumn(Lan.g("TablePlannedAppts","DateSched"),80);
			gridPlanned.Columns.Add(col);
			gridPlanned.Columns.Add(new GridColumn(Lan.g("TablePlannedAppts","Scheduling"),115));
		}

		private void FillPlanned() {
			if(IsPatientNull()) {
				//clear patient data, might be left over if login sessions changed
				gridPlanned.BeginUpdate();
				gridPlanned.ListGridRows.Clear();
				gridPlanned.EndUpdate();
				checkDone.Checked=false;
				butNew.Enabled=false;
				butPin.Enabled=false;
				butClear.Enabled=false;
				butUp.Enabled=false;
				butDown.Enabled=false;
				gridPlanned.Enabled=false;
				return;
			}
			else {
				butNew.Enabled=true;
				butPin.Enabled=!Programs.UsingEcwTightOrFullMode();
				butClear.Enabled=true;
				butUp.Enabled=true;
				butDown.Enabled=true;
				gridPlanned.Enabled=true;
			}
			if(Pd.Patient.PlannedIsDone) {
				checkDone.Checked=true;
			}
			else {
				checkDone.Checked=false;
			}
			//Fill grid
			gridPlanned.BeginUpdate();
			FillPlannedColumns();
			gridPlanned.ListGridRows.Clear();
			GridRow row;
			_tablePlannedAll=Pd.TablePlannedAppts;
			//This gets done in the business layer:
			/*
			bool iochanged=false;
			for(int i=0;i<table.Rows.Count;i++) {
				if(table.Rows[i]["ItemOrder"].ToString()!=i.ToString()) {
					PlannedAppt planned=PlannedAppts.CreateObject(PIn.PLong(table.Rows[i]["PlannedApptNum"].ToString()));
					planned.ItemOrder=i;
					PlannedAppts.InsertOrUpdate(planned);
					iochanged=true;
				}
			}
			if(iochanged) {
				DataSetMain=ChartModules.GetAll(PatCur.PatNum,checkAudit.Checked);
				table=_loadData.TablePlannedAppts;
			}*/
			_listDataRowsPlannedAppts=new List<DataRow>();
			List<Procedure> listProcedures=GetPdForMenu(isCheckDb:false,isSilent:true).ListProcedures;
			for(int i=0;i<_tablePlannedAll.Rows.Count;i++) {
				long aptNum=PIn.Long(_tablePlannedAll.Rows[i]["AptNum"].ToString());
				bool hasCompletedProcedures=false;
				bool hasNonCompletedProcedures=false;
				List<Procedure> listProceduresPlannedAppt=Procedures.GetProcsOneApt(aptNum,listProcedures,true);
				if(!listProcedures.IsNullOrEmpty()) {
					hasCompletedProcedures=listProceduresPlannedAppt.Exists(x=>x.ProcStatus==ProcStat.C);
					hasNonCompletedProcedures=listProceduresPlannedAppt.Exists(x=>x.ProcStatus!=ProcStat.C);
				}
				if(_tablePlannedAll.Rows[i]["AptStatus"].ToString()=="2" && !checkShowCompleted.Checked) {//attached appointment is complete
					continue;
				}
				if(hasCompletedProcedures && !hasNonCompletedProcedures && !checkShowCompleted.Checked) {//all procedures are complete on planned appt
					continue;
				}
				_listDataRowsPlannedAppts.Add(_tablePlannedAll.Rows[i]);//List containing only rows we are showing, can be the same as _tablePlannedAll
				row=new GridRow();
				row.Cells.Add((gridPlanned.ListGridRows.Count+1).ToString());
				row.Cells.Add(_tablePlannedAll.Rows[i]["minutes"].ToString());
				row.Cells.Add(_tablePlannedAll.Rows[i]["ProcDescript"].ToString());
				row.Cells.Add(_tablePlannedAll.Rows[i]["Note"].ToString());
				ApptStatus apptStatus=(ApptStatus)(PIn.Long(_tablePlannedAll.Rows[i]["AptStatus"].ToString()));
				if(apptStatus==ApptStatus.UnschedList) {
					row.Cells.Add(Lan.g(this,"Unsched"));
				}
				else if(apptStatus==ApptStatus.Broken) {
					row.Cells.Add(Lan.g(this,"Broken"));
				}
				else {//scheduled, complete and ASAP
					row.Cells.Add(_tablePlannedAll.Rows[i]["dateSched"].ToString());
				}
				row.Cells.Add(GetReleaseLine(aptNum));//SREL-1: filled when the API answers (SchedulingReleases_FillColumnAsync)
				row.ColorText=Color.FromArgb(PIn.Int(_tablePlannedAll.Rows[i]["colorText"].ToString()));
				row.ColorBackG=Color.FromArgb(PIn.Int(_tablePlannedAll.Rows[i]["colorBackG"].ToString()));
				row.Tag=PIn.Long(_tablePlannedAll.Rows[i]["AptNum"].ToString());
				gridPlanned.ListGridRows.Add(row);
			}
			gridPlanned.EndUpdate();
			for(int i=0;i<_listDataRowsPlannedAppts.Count;i++) {
				if(_listAptNumsSelected.Contains(PIn.Long(_listDataRowsPlannedAppts[i]["AptNum"].ToString()))) {
					gridPlanned.SetSelected(i,true);
				}
			}
			SchedulingReleases_AfterFillPlanned();//SREL-1
		}

		///<summary>Sets item orders appropriately. Does not reorder list, and does not repaint/refill grid.</summary>
		private void moveItemOrderHelper(DataRow dataRowPlannedAppt,int itemOrderNew) {
			int intPlannedApptItemOrder=PIn.Int(dataRowPlannedAppt["ItemOrder"].ToString());
			if(intPlannedApptItemOrder>itemOrderNew) {//moving item up, itterate down through list
				for(int i=0;i<_tablePlannedAll.Rows.Count;i++) {
					int itemOrder=PIn.Int(_tablePlannedAll.Rows[i]["ItemOrder"].ToString());
					if(_tablePlannedAll.Rows[i]["AptNum"].ToString()==dataRowPlannedAppt["AptNum"].ToString()) {
						_tablePlannedAll.Rows[i]["ItemOrder"]=itemOrderNew;//set item order of this PlannedAppt.
						continue;
					}
					if(itemOrder>=itemOrderNew && itemOrder<intPlannedApptItemOrder) {//all items between newItemOrder and oldItemOrder
						_tablePlannedAll.Rows[i]["ItemOrder"]=itemOrder+1;
					}
				}
			}
			else {//moving item down, itterate up through list
				for(int i=_tablePlannedAll.Rows.Count-1;i>=0;i--) {
					int itemOrder=PIn.Int(_tablePlannedAll.Rows[i]["ItemOrder"].ToString());
					if(_tablePlannedAll.Rows[i]["AptNum"].ToString()==dataRowPlannedAppt["AptNum"].ToString()) {
						_tablePlannedAll.Rows[i]["ItemOrder"]=itemOrderNew;//set item order of this PlannedAppt.
						continue;
					}
					if(itemOrder<=itemOrderNew && itemOrder>intPlannedApptItemOrder) {//all items between newItemOrder and oldItemOrder
						_tablePlannedAll.Rows[i]["ItemOrder"]=itemOrder-1;
					}
				}
			}
			//tablePlannedAll has correct itemOrder values, which we need to copy to _listPlannedAppt without changing the actual order of _listPlannedAppt.
			for(int i=0;i<_listDataRowsPlannedAppts.Count;i++) {
				for(int j=0;j<_tablePlannedAll.Rows.Count;j++) {
					if(_listDataRowsPlannedAppts[i]["AptNum"].ToString()!=_tablePlannedAll.Rows[j]["AptNum"].ToString()) {
						continue;
					}
					_listDataRowsPlannedAppts[i]=_tablePlannedAll.Rows[j];//update order.
				}
			}
		}

		///<summary>Updates database based on the values in _tablePlannedAll.Rows. False when the save was refused; the user was told.</summary>
		private bool saveChangesToDBHelper() {
			if(AppointmentCalls.IsOn()) {//MA-ROUTE-APPT: the whole order in one save
				List<long> listAptNums=_tablePlannedAll.Select().OrderBy(x => PIn.Int(x["ItemOrder"].ToString())).Select(x => PIn.Long(x["AptNum"].ToString())).ToList();
				return AppointmentL.TrySave(this,() => {
					AppointmentCalls.IsRouted();//throws when the API cannot be used
					AppointmentSaves.ReorderPlanned(Pd.PatNum,listAptNums);
				});
			}
			//Get all PlannedAppts from db to check for changes
			List<Appointment> listPlannedApptsAllDB=Appointments.GetRefreshedPlannedAppts(Pd.PatNum);
			//Itterate through current PlannedAppts list in memory and compare to db list
			for(int i=0;i<_tablePlannedAll.Rows.Count;i++) {
				//find db version of PlannedAppt to update
				Appointment plannedApptOld=null;
				Appointment plannedAppt=null;
				for(int j=0;j<listPlannedApptsAllDB.Count;j++) {
					if(PIn.Long(_tablePlannedAll.Rows[i]["AptNum"].ToString())!=listPlannedApptsAllDB[j].AptNum) {
						continue;//not the correct PlannedAppt
					}
					//found the correct PlannedAppt
					plannedApptOld=Appointments.GetOneApt(PIn.Long(_tablePlannedAll.Rows[i]["AptNum"].ToString()));
					plannedAppt=plannedApptOld.Copy();
					plannedAppt.ItemOrderPlanned=PIn.Int(_tablePlannedAll.Rows[i]["ItemOrder"].ToString());
					break;//found match
				}
				if(plannedAppt==null) {//should never happen, this would mean a planned appt in our local list doesn't exist in the db
					continue;
				}
				Appointments.Update(plannedAppt,plannedApptOld);
			}
			return true;
		}
		#endregion Methods - Private - Tab Planned

		#region Methods - Private - Tab Show
		///<summary>Searches the given row at the given column for any matching search terms in searchInput. If a match is found, the search term is removed from searchInput.</summary>
		private void CheckForSearchMatch(string columnName,DataRow dataRow,ref List<string> listSearchInputs,bool isClinicDesc=false,bool isClinicAbbr=false) {
			string text=dataRow[columnName].ToString();
			if(isClinicAbbr) {
				text=Clinics.GetAbbr(PIn.Long(text));
			}
			else if(isClinicDesc) {
				text=Clinics.GetDesc(PIn.Long(text));
			}
			text=text.ToLower();//The search terms are in lower case.
			listSearchInputs.RemoveAll(x => text.Contains(x));
		}

		///<summary>Searchs the progress notes for the entered search text.</summary>
		private void SearchProgNotes() {
			List<string> listSearchWords=new List<string>();
			string currentSearchText=textSearch.Text.ToLower();
			string[] stringArrayWords=textSearch.Text.ToLower().Split(' ');
			for(int i=0;i<stringArrayWords.Count();i++) {
				if(stringArrayWords[i]!="") {
					listSearchWords.Add(stringArrayWords[i]);
				}
			}
			_dateTimeLastSearch=DateTime.Now;
			//Create copy of list results to loop through within the search function
			List<DataRow> listDataRowsSearchResult=new List<DataRow>();
			if(_listDataRowsSearchResults!=null) {
				for(int i=0;i<_listDataRowsSearchResults.Count();i++) {
					DataRow dataRow=Pd.TableProgNotes.NewRow();
					dataRow.ItemArray=_listDataRowsSearchResults[i].ItemArray;
					listDataRowsSearchResult.Add(dataRow);
				}
			}
			else {
				listDataRowsSearchResult=null;
			}
			SearchProgNotes(listSearchWords,_dateTimeLastSearch,listDataRowsSearchResult,currentSearchText);
		}
		
		///<summary>Searches the current view of the progress notes for any search terms passed in.</summary>
		private void SearchProgNotes(List<string> listSearchWords,DateTime dateTimeStartSearch,List<DataRow>listDataRowsSearchResult, 
			string currentSearchText) 
		{
			string previousSearchText=_searchTextPrevious;
			List<DisplayField> listDisplayFields;
			if(_chartViewDisplay==null) {//No chart views, Use default values.
				listDisplayFields=DisplayFields.GetDefaultList(DisplayFieldCategory.None);
			}
			else {
				listDisplayFields=DisplayFields.GetForChartView(_chartViewDisplay.ChartViewNum);
			}
			DataTable table=new DataTable();
			//If the current search is the last search with more added on, only search the currently selected rows. Helps with speed for long progress notes.
			if(currentSearchText.StartsWith(previousSearchText) && previousSearchText!="" && listDataRowsSearchResult!=null) {
				table=Pd.TableProgNotes.Clone();
				for(int i=0;i<listDataRowsSearchResult.Count;i++) {
					table.Rows.Add(listDataRowsSearchResult[i].ItemArray);
				}
			}
			else {
				//Otherwise search all of the progress notes.
				table=Pd.TableProgNotes;
			}
			listDataRowsSearchResult?.Clear();
			listDataRowsSearchResult=new List<DataRow>();
			for(int i=0;i<table.Rows.Count;i++) {
				//We are going to remove words as they are found from this list. If the list is empty, then that means it matches all the search terms.
				List<string> listSearchInputs=new List<string>(listSearchWords);
				if(checkNotes.Checked) {
					CheckForSearchMatch("note",table.Rows[i],ref listSearchInputs);
				}
				for(int f=0;f<listDisplayFields.Count;f++) {
					switch(listDisplayFields[f].InternalName) {
						case DisplayFields.InternalNames.ChartView.Date:
							CheckForSearchMatch("procDate",table.Rows[i],ref listSearchInputs);
							break;
						case DisplayFields.InternalNames.ChartView.Time:
							CheckForSearchMatch("procTime",table.Rows[i],ref listSearchInputs);
							break;
						case DisplayFields.InternalNames.ChartView.Th:
							CheckForSearchMatch("toothNum",table.Rows[i],ref listSearchInputs);
							break;
						case DisplayFields.InternalNames.ChartView.Surf:
							CheckForSearchMatch("surf",table.Rows[i],ref listSearchInputs);
							break;
						case DisplayFields.InternalNames.ChartView.Dx:
							CheckForSearchMatch("dx",table.Rows[i],ref listSearchInputs);
							break;
						case DisplayFields.InternalNames.ChartView.Description:
							CheckForSearchMatch("description",table.Rows[i],ref listSearchInputs);
							break;
						case DisplayFields.InternalNames.ChartView.Stat:
							CheckForSearchMatch("procStatus",table.Rows[i],ref listSearchInputs);
							break;
						case DisplayFields.InternalNames.ChartView.Prov:
							CheckForSearchMatch("prov",table.Rows[i],ref listSearchInputs);
							break;
						case DisplayFields.InternalNames.ChartView.Amount:
							CheckForSearchMatch("procFee",table.Rows[i],ref listSearchInputs);
							break;
						case DisplayFields.InternalNames.ChartView.ProcCode:
							CheckForSearchMatch("ProcCode",table.Rows[i],ref listSearchInputs);
							break;
						case DisplayFields.InternalNames.ChartView.User:
							CheckForSearchMatch("user",table.Rows[i],ref listSearchInputs);
							break;
						case DisplayFields.InternalNames.ChartView.Signed:
							CheckForSearchMatch("signature",table.Rows[i],ref listSearchInputs);
							break;
						case DisplayFields.InternalNames.ChartView.Priority:
							CheckForSearchMatch("priority",table.Rows[i],ref listSearchInputs);
							break;
						case DisplayFields.InternalNames.ChartView.DateEntry:
							CheckForSearchMatch("dateEntryC",table.Rows[i],ref listSearchInputs);
							break;
						case DisplayFields.InternalNames.ChartView.Prognosis:
							CheckForSearchMatch("prognosis",table.Rows[i],ref listSearchInputs);
							break;
						case DisplayFields.InternalNames.ChartView.DateTP:
							CheckForSearchMatch("dateTP",table.Rows[i],ref listSearchInputs);
							break;
						case DisplayFields.InternalNames.ChartView.EndTime:
							CheckForSearchMatch("procTimeEnd",table.Rows[i],ref listSearchInputs);
							break;
						case DisplayFields.InternalNames.ChartView.Quadrant:
							CheckForSearchMatch("quadrant",table.Rows[i],ref listSearchInputs);
							break;
						case DisplayFields.InternalNames.ChartView.Length:
							CheckForSearchMatch("length",table.Rows[i],ref listSearchInputs);
							break;
						case DisplayFields.InternalNames.ChartView.Abbr: //abbreviation for procedures
							CheckForSearchMatch("AbbrDesc",table.Rows[i],ref listSearchInputs);
							break;
						case DisplayFields.InternalNames.ChartView.Locked:
							CheckForSearchMatch("isLocked",table.Rows[i],ref listSearchInputs);
							break;
						case DisplayFields.InternalNames.ChartView.HL7Sent:
							CheckForSearchMatch("hl7Sent",table.Rows[i],ref listSearchInputs);
							break;
						case DisplayFields.InternalNames.ChartView.Clinic:
							CheckForSearchMatch("ClinicNum",table.Rows[i],ref listSearchInputs,isClinicAbbr:true);
							break;
						case DisplayFields.InternalNames.ChartView.ClinicDesc:
							CheckForSearchMatch("ClinicNum",table.Rows[i],ref listSearchInputs,isClinicDesc:true);
							break;
						default:
							break;
					}
					if(listSearchInputs.Count==0) {//All the passed in search terms match.
						listDataRowsSearchResult.Add(table.Rows[i]);
						break;
					}
				}
			}
			//Thread.Sleep(200);//This is so that we don't fill the grid after the user has only typed one search character.
			if(_dateTimeLastSearch==dateTimeStartSearch) {//If the user has not typed something while the search occurred
				_searchTextPrevious=currentSearchText;
				_listDataRowsSearchResults=listDataRowsSearchResult;
				FillProgNotes(isSearch: true);
			}
		}
		#endregion Methods - Private - Tab Show

		#region Methods - Private - Tab Ortho
		private void butOrthoAdd_Click(object sender,EventArgs e) {
			using ApiSaveScope apiSaveScope=SavesOfChart();//READS-CHART
			if(!checkShowOrtho.Checked){
				MsgBox.Show(this,"First, check the box to Show Ortho grids.");
				return;
			}
			if(_toothChartRelay.SelectedTeeth.Count==0) {
				MsgBox.Show(this,"Please select teeth first.");
				return;
			}
			List<OrthoHardware> listOrthoHardwaresToday=Pd.ListOrthoHardwares.FindAll(x=>x.DateExam==DateTime.Today);
			if(Pd.ListOrthoHardwares.Count>0 && listOrthoHardwaresToday.Count==0) {
				if(!MsgBox.Show(this,MsgBoxButtons.OKCancel,"Normally, you would make a copy of a previous exam date before adding more hardware. Continue anyway?")){
					return;
				}
			}
			if(listOrthoHardwaresToday.Count>0 && comboOrthoDate.GetSelected<DateTime>() !=DateTime.Today) {
				if(!MsgBox.Show(this,MsgBoxButtons.OKCancel,"Normally, you would show today's exam date before adding more hardware. Continue anyway?")){
					return;
				}
			}
			using FormOrthoHardwareAdd formOrthoHardwareAdd=new FormOrthoHardwareAdd();
			formOrthoHardwareAdd.ShowDialog();
			if(formOrthoHardwareAdd.DialogResult!=DialogResult.OK){
				return;
			}
			if(ClinicalCalls.IsOn()) {//MA-ROUTE-CHART: all kinds on all teeth in one save
				ClinicalL.TrySave(() => OrthoSaves.AddHardware(Pd.PatNum,formOrthoHardwareAdd.ListOrthoHardwareSpecsSelected.Select(x => x.OrthoHardwareSpecNum).ToList(),
					_toothChartRelay.SelectedTeeth.ToList()));
			}
			for(int p=0;p<formOrthoHardwareAdd.ListOrthoHardwareSpecsSelected.Count && !ClinicalCalls.IsOn();p++){
				if(formOrthoHardwareAdd.ListOrthoHardwareSpecsSelected[p].OrthoHardwareType==EnumOrthoHardwareType.Bracket){
					for(int i=0;i<_toothChartRelay.SelectedTeeth.Count;i++) {
						OrthoHardware orthoHardware=new OrthoHardware();
						orthoHardware.PatNum=Pd.PatNum;
						orthoHardware.OrthoHardwareType=formOrthoHardwareAdd.ListOrthoHardwareSpecsSelected[p].OrthoHardwareType;
						orthoHardware.DateExam=DateTime.Today;
						orthoHardware.OrthoHardwareSpecNum=formOrthoHardwareAdd.ListOrthoHardwareSpecsSelected[p].OrthoHardwareSpecNum;
						orthoHardware.ToothRange=_toothChartRelay.SelectedTeeth[i];
						OrthoHardwares.Insert(orthoHardware);
					}
				}
				if(formOrthoHardwareAdd.ListOrthoHardwareSpecsSelected[p].OrthoHardwareType==EnumOrthoHardwareType.Wire){
					List<string> listStringsUpper=new List<string>();
					List<string> listStringsLower=new List<string>();
					for(int i=0;i<_toothChartRelay.SelectedTeeth.Count;i++) {
						if(Tooth.IsMaxillary(_toothChartRelay.SelectedTeeth[i])){
							listStringsUpper.Add(_toothChartRelay.SelectedTeeth[i]);
							continue;
						}
						listStringsLower.Add(_toothChartRelay.SelectedTeeth[i]);
					}
					//They should still be in order
					if(listStringsUpper.Count>1){
						OrthoHardware orthoHardware=new OrthoHardware();
						orthoHardware.PatNum=Pd.PatNum;
						orthoHardware.OrthoHardwareType=formOrthoHardwareAdd.ListOrthoHardwareSpecsSelected[p].OrthoHardwareType;
						orthoHardware.DateExam=DateTime.Today;
						orthoHardware.OrthoHardwareSpecNum=formOrthoHardwareAdd.ListOrthoHardwareSpecsSelected[p].OrthoHardwareSpecNum;
						orthoHardware.ToothRange=listStringsUpper[0]+"-"+listStringsUpper[listStringsUpper.Count-1];
						OrthoHardwares.Insert(orthoHardware);
					}
					if(listStringsLower.Count>1){
						OrthoHardware orthoHardware=new OrthoHardware();
						orthoHardware.PatNum=Pd.PatNum;
						orthoHardware.OrthoHardwareType=formOrthoHardwareAdd.ListOrthoHardwareSpecsSelected[p].OrthoHardwareType;
						orthoHardware.DateExam=DateTime.Today;
						orthoHardware.OrthoHardwareSpecNum=formOrthoHardwareAdd.ListOrthoHardwareSpecsSelected[p].OrthoHardwareSpecNum;
						orthoHardware.ToothRange=listStringsLower[0]+"-"+listStringsLower[listStringsLower.Count-1];
						OrthoHardwares.Insert(orthoHardware);
					}
				}
				if(formOrthoHardwareAdd.ListOrthoHardwareSpecsSelected[p].OrthoHardwareType==EnumOrthoHardwareType.Elastic){
					string teeth="";
					for(int i=0;i<_toothChartRelay.SelectedTeeth.Count;i++) {
						if(i>0){
							teeth+=",";
						}
						teeth+=_toothChartRelay.SelectedTeeth[i];
					}
					OrthoHardware orthoHardware=new OrthoHardware();
					orthoHardware.PatNum=Pd.PatNum;
					orthoHardware.OrthoHardwareType=formOrthoHardwareAdd.ListOrthoHardwareSpecsSelected[p].OrthoHardwareType;
					orthoHardware.DateExam=DateTime.Today;
					orthoHardware.OrthoHardwareSpecNum=formOrthoHardwareAdd.ListOrthoHardwareSpecsSelected[p].OrthoHardwareSpecNum;
					orthoHardware.ToothRange=teeth;
					OrthoHardwares.Insert(orthoHardware);
				}
			}
			RefreshMarks(EnumPdTable.OrthoHardware);
			FillOrthoDateIfNeeded(true);
			FillToothChart(false);
			FillGridOrtho();
		}

		private void butOrthoCopy_Click(object sender,EventArgs e) {
			using ApiSaveScope apiSaveScope=SavesOfChart();//READS-CHART
			if(!checkShowOrtho.Checked){
				MsgBox.Show(this,"First, check the box to Show Ortho grids.");
				return;
			}
			if(tabControlOrthoCategories.SelectedTab.Tag is OrthoChartTab){
				MsgBox.Show(this,"Please select the Hardware tab first.");
				return;
			}
			if(Pd.ListOrthoHardwares.Count==0){
				MsgBox.Show(this,"There are no existing hardware items to copy.");
				return;
			}
			if(_toothChartRelay.SelectedTeeth.Count>0) {
				MsgBox.Show(this,"Please deselect teeth in the tooth chart first. The copy is based on items in the grid below, not selected teeth in the tooth chart.");
				return;
			}
			if(comboOrthoDate.GetSelected<DateTime>()==DateTime.Today){
				MsgBox.Show(this,"You must select an exam date other than today before copying.");
				return;
			}
			List<OrthoHardware> listOrthoHardwaresToday=Pd.ListOrthoHardwares.FindAll(x=>x.DateExam==DateTime.Today);
			if(listOrthoHardwaresToday.Count>0) {
				if(!MsgBox.Show(this,MsgBoxButtons.OKCancel,"There are already hardware items for today's date.  Normally, there would be no existing items with today's date.  Continue anyway?")){
					return;
				}
			}
			bool isSelected=gridOrtho.SelectedIndices.Length>0;
			string question=OrthoHardwares.GetCopyQuestion(isSelected ? gridOrtho.SelectedIndices.Length : gridOrtho.ListGridRows.Count,comboOrthoDate.GetSelected<DateTime>(),isSelected);
			if(MessageBox.Show(this,question,"",MessageBoxButtons.OKCancel)!=DialogResult.OK) {
				return;
			}
			//because of how the date combo works, there are always guaranteed to be hardware items for the selected date.
			if(ClinicalCalls.IsOn()) {//MA-ROUTE-CHART: all of them in one save
				List<OrthoHardware> listOrthoHardwaresToCopy=gridOrtho.SelectedIndices.Length>0 ? gridOrtho.SelectedTags<OrthoHardware>() : gridOrtho.GetTags<OrthoHardware>();
				if(!ClinicalL.TrySave(() => OrthoSaves.CopyHardware(Pd.PatNum,listOrthoHardwaresToCopy))) {
					ModuleSelected(Pd.PatNum);//without an answer they may be there
					return;
				}
			}
			else if(gridOrtho.SelectedIndices.Length>0){
				for(int i=0;i<gridOrtho.SelectedIndices.Length;i++){
					OrthoHardware orthoHardware=(OrthoHardware)gridOrtho.ListGridRows[gridOrtho.SelectedIndices[i]].Tag;
					orthoHardware.DateExam=DateTime.Today;
					OrthoHardwares.Insert(orthoHardware);//creates new pk
				}
			}
			else{
				for(int i=0;i<gridOrtho.ListGridRows.Count;i++){
					OrthoHardware orthoHardware=(OrthoHardware)gridOrtho.ListGridRows[i].Tag;
					orthoHardware.DateExam=DateTime.Today;
					OrthoHardwares.Insert(orthoHardware);//creates new pk
				}
			}
			ModuleSelected(Pd.PatNum);
			MsgBox.Show(this,"Done.");
		}

		private void butHideOrtho_Click(object sender,EventArgs e) {
			HideOrUnhideOrthoHardware(true);
		}

		private void butUnhideOrtho_Click(object sender,EventArgs e) {
			HideOrUnhideOrthoHardware(false);
		}

		private void HideOrUnhideOrthoHardware(bool isHidden) {
			using ApiSaveScope apiSaveScope=SavesOfChart();//READS-CHART
			if(tabControlOrthoCategories.SelectedTab.Tag is OrthoChartTab){
				MsgBox.Show(this,"Please select items in the Hardware tab first.");
				return;
			}
			if(gridOrtho.SelectedIndices.Length==0) {
				MsgBox.Show(this,"Please select hardware items in the grid first.");
				return;
			}
			string prepend="Unhide";
			if(isHidden) {
				prepend="Hide";
			}
			if(!MsgBox.Show(this,MsgBoxButtons.OKCancel,prepend+" selected?")){
				return;
			}
			if(ClinicalCalls.IsOn() && !ClinicalL.TrySave(() => OrthoSaves.SetHardwareHidden(gridOrtho.SelectedTags<OrthoHardware>(),isHidden))) {//MA-ROUTE-CHART
				return;
			}
			for(int i=0;i<gridOrtho.SelectedIndices.Length;i++) {
				OrthoHardware orthoHardware=(OrthoHardware)gridOrtho.ListGridRows[gridOrtho.SelectedIndices[i]].Tag;
				orthoHardware.IsHidden=isHidden;
				if(!ClinicalCalls.IsOn()) {
					OrthoHardwares.Update(orthoHardware);
				}
			}
			FillGridOrthoHardware();
			FillToothChart(true);
		}

		private void butOrthoDelete_Click(object sender,EventArgs e) {
			using ApiSaveScope apiSaveScope=SavesOfChart();//READS-CHART
			if(!checkShowOrtho.Checked){
				MsgBox.Show(this,"First, check the box to Show Ortho grids.");
				return;
			}
			if(tabControlOrthoCategories.SelectedTab.Tag is OrthoChartTab){
				MsgBox.Show(this,"Please select items in the Hardware tab first.");
				return;
			}
			if(gridOrtho.SelectedIndices.Length==0) {
				MsgBox.Show(this,"Please select hardware items in the grid first.");
				return;
			}
			if(!MsgBox.Show(this,MsgBoxButtons.OKCancel,"Delete selected?")){
				return;
			}
			if(ClinicalCalls.IsOn()) {//MA-ROUTE-CHART: all of them in one save
				ClinicalL.TrySave(() => OrthoSaves.DeleteHardware(gridOrtho.SelectedTags<OrthoHardware>()));
			}
			for(int i=0;i<gridOrtho.SelectedIndices.Length && !ClinicalCalls.IsOn();i++){
				OrthoHardware orthoHardware=(OrthoHardware)gridOrtho.ListGridRows[gridOrtho.SelectedIndices[i]].Tag;
				OrthoHardwares.Delete(orthoHardware.OrthoHardwareNum);
			}
			ModuleSelected(Pd.PatNum);
		}

		private void butOrthoRx_Click(object sender,EventArgs e) {
			using ApiSaveScope apiSaveScope=SavesOfChart();//READS-CHART
			List<OrthoHardware> listOrthoHardwaresToday=Pd.ListOrthoHardwares.FindAll(x=>x.DateExam==DateTime.Today);
			if(Pd.ListOrthoHardwares.Count>0 && listOrthoHardwaresToday.Count==0) {
				if(!MsgBox.Show(this,MsgBoxButtons.OKCancel,"Normally, you would make a copy of a previous exam date before adding more hardware. Continue anyway?")){
					return;
				}
			}
			if(listOrthoHardwaresToday.Count>0 && comboOrthoDate.GetSelected<DateTime>() !=DateTime.Today) {
				if(!MsgBox.Show(this,MsgBoxButtons.OKCancel,"Normally, you would show today's exam date before adding more hardware. Continue anyway?")){
					return;
				}
			}
			FormOrthoRxSelect formOrthoRxSelect=new FormOrthoRxSelect();
			formOrthoRxSelect.ShowDialog();
			if(formOrthoRxSelect.DialogResult!=DialogResult.OK){
				return;
			}
			if(ClinicalCalls.IsOn()) {//MA-ROUTE-CHART: all of them in one save
				string textInvalidRouted="";
				ClinicalL.TrySave(() => textInvalidRouted=OrthoSaves.AddHardwareOfRxs(Pd.PatNum,formOrthoRxSelect.ListOrthoRxsSelected,x => OrthoHardwareSpecs.GetFirstOrDefault(y => y.OrthoHardwareSpecNum==x)));
				if(textInvalidRouted!="") {
					MsgBox.Show(textInvalidRouted);
				}
			}
			for(int i=0;i<formOrthoRxSelect.ListOrthoRxsSelected.Count && !ClinicalCalls.IsOn();i++){
				OrthoHardwareSpec orthoHardwareSpec=OrthoHardwareSpecs.GetFirstOrDefault(x=>x.OrthoHardwareSpecNum==formOrthoRxSelect.ListOrthoRxsSelected[i].OrthoHardwareSpecNum);
				if(orthoHardwareSpec is null){
					continue;
				}
				List<OrthoHardware> listOrthoHardwares=OrthoHardwares.MakeFromRx(Pd.PatNum,formOrthoRxSelect.ListOrthoRxsSelected[i],orthoHardwareSpec,out string textInvalid);
				for(int h=0;h<listOrthoHardwares.Count;h++) {
					OrthoHardwares.Insert(listOrthoHardwares[h]);
				}
				if(textInvalid!="") {
					MsgBox.Show(textInvalid);
				}
			}
			RefreshMarks(EnumPdTable.OrthoHardware);
			FillToothChart(false);
			FillGridOrtho();
		}

		private void checkOrthoMode_Click(object sender,EventArgs e) {
			//also see tabProc_MouseDown
			FillToothChart(false);
		}

		private void checkShowOrtho_Click(object sender,EventArgs e) {
			//also see tabProc_MouseDown
			LayoutControls();
			if(!checkShowOrtho.Checked){
				return;
			}
			FillOrthoTabs();
			FillOrthoChartRows();
			FillGridOrtho();
		}

		private void checkOrthoGraphics_Click(object sender,EventArgs e) {
			FillToothChart(retainSelection:true);
		}

		private void checkShowHidden_Click(object sender,EventArgs e) {
			FillGridOrtho();
			FillToothChart(false);
		}

		private void tabOrthoCategories_Click(object sender,EventArgs e) {
			//no need to get fresh data
			FillGridOrtho();
		}

		private void FillOrthoDateIfNeeded(bool forceRefresh=false){
			if(comboOrthoDate.Items.Count>0 && !forceRefresh){
				return;
			}
			DateTime dateShown=_isRedrawLight && comboOrthoDate.SelectedIndex>0 ? comboOrthoDate.GetSelected<DateTime>() : DateTime.MinValue;
			comboOrthoDate.Items.Clear();
			List<DateTime> listDateTimes=Pd.ListOrthoHardwares.Select(x=>x.DateExam).Distinct().OrderByDescending(x=>x).ToList();//most recent date is first
			if(listDateTimes.Count==0){
				comboOrthoDate.Items.Add(DateTime.Today.ToShortDateString(),DateTime.Today);
			}
			else{
				comboOrthoDate.Items.AddList(listDateTimes,x=>x.ToShortDateString());
			}
			comboOrthoDate.SetSelected(Math.Max(0,listDateTimes.IndexOf(dateShown)));
		}

		private void comboOrthoDate_SelectionChangeCommitted(object sender,EventArgs e) {
			FillGridOrthoHardware();
			FillToothChart(retainSelection:true);
		}

		///<summary></summary>
		private void FillOrthoTabs() {
			List<OrthoChartTab> listOrthoChartTabs=OrthoChartTabs.GetDeepCopy(isShort:true);
			object objectTabSelected=null;
			if(tabControlOrthoCategories.SelectedIndex >= 0) {
				objectTabSelected=tabControlOrthoCategories.SelectedTab.Tag;
			}
			tabControlOrthoCategories.TabPages.Clear();
			UI.TabPage tabPage=new UI.TabPage("Hardware");
			tabPage.Tag="Hardware";
			LayoutManager.Add(tabPage,tabControlOrthoCategories);
			if(objectTabSelected!=null && objectTabSelected.ToString()=="Hardware") {
				tabControlOrthoCategories.SelectedIndex=0;
			}
			for(int i=0;i<listOrthoChartTabs.Count;i++) {
				tabPage=new UI.TabPage(listOrthoChartTabs[i].TabName);
				tabPage.Tag=listOrthoChartTabs[i];
				LayoutManager.Add(tabPage,tabControlOrthoCategories);
				if(objectTabSelected!=null && objectTabSelected is OrthoChartTab orthoChartTab){
					if(listOrthoChartTabs[i].OrthoChartTabNum==orthoChartTab.OrthoChartTabNum) {
						tabControlOrthoCategories.SelectedIndex=i+1;
					}
				}
			}
			if(tabControlOrthoCategories.SelectedIndex==-1) {
				tabControlOrthoCategories.SelectedIndex=0;
			}
		}

		///<summary>Like the corresponding method in FormOrthoChart, this one does not get the data.</summary>
		private void FillGridOrtho() {
			if(tabControlOrthoCategories.SelectedIndex==-1) {
				return;//This happens when the tab pages are cleared (updating the selected index).
			}
			if(tabControlOrthoCategories.SelectedTab.Tag is OrthoChartTab){
				FillGridOrthoChart();
				return;
			}
			FillGridOrthoHardware();
		}

		private void FillGridOrthoHardware(){
			if(IsPatientNull()) {
				gridOrtho.BeginUpdate();
				gridOrtho.ListGridRows.Clear();
				gridOrtho.Columns.Clear();
				gridOrtho.EndUpdate();
				return;
			}
			Cursor=Cursors.WaitCursor;
			gridOrtho.SelectionMode=GridSelectionMode.MultiExtended;
			ContextMenuStrip contextMenu=new ContextMenuStrip();
			contextMenu.Items.Add("Delete",null,MenuItemOrthoDelete_Click);
			ContextMenuStrip contextMenuStripOld=gridOrtho.ContextMenuStrip;
			gridOrtho.ContextMenuStrip=contextMenu;
			gridOrtho.DoAddGridItemsToContextMenuStrip=true;//Copy Cell Text, Copy Rows and the links after Delete, as before
			DisposeContextMenuStripLater(contextMenuStripOld);
			gridOrtho.BeginUpdate();
			gridOrtho.Columns.Clear();
			GridColumn col=new GridColumn(Lan.g("TableOrtho","Date"),70);
			gridOrtho.Columns.Add(col);
			col=new GridColumn(Lan.g("TableOrtho","Type"),70);
			gridOrtho.Columns.Add(col);
			col=new GridColumn(Lan.g("TableOrtho","Teeth"),70);
			gridOrtho.Columns.Add(col);
			col=new GridColumn(Lan.g("TableOrtho","Description"),250);
			gridOrtho.Columns.Add(col);
			col=new GridColumn(Lan.g("TableOrtho","Note"),300);
			gridOrtho.Columns.Add(col);
			gridOrtho.ListGridRows.Clear();
			List<OrthoHardwareSpec> listOrthoHardwareSpecs=OrthoHardwareSpecs.GetDeepCopy();
			ToothNumberingNomenclature toothNumberingNomenclature=(ToothNumberingNomenclature)PrefC.GetInt(PrefName.UseInternationalToothNumbers);
			if(toothNumberingNomenclature==ToothNumberingNomenclature.Universal){
				toothNumberingNomenclature=ToothNumberingNomenclature.Palmer;
			}
			FillOrthoDateIfNeeded();
			List<OrthoHardware> listOrthoHardwares=Pd.ListOrthoHardwares.FindAll(x=>x.DateExam==comboOrthoDate.GetSelected<DateTime>());
			for(int i=0;i<listOrthoHardwares.Count;i++){
				if(!checkShowHidden.Checked && listOrthoHardwares[i].IsHidden) {
					continue;
				}
				GridRow row=new GridRow();
				row.Cells.Add(listOrthoHardwares[i].DateExam.ToShortDateString());
				row.Cells.Add(listOrthoHardwares[i].OrthoHardwareType.ToString());
				switch(listOrthoHardwares[i].OrthoHardwareType){
					case EnumOrthoHardwareType.Bracket:
						row.Cells.Add(Tooth.Display(listOrthoHardwares[i].ToothRange,toothNumberingNomenclature));
						break;
					case EnumOrthoHardwareType.Elastic:
						row.Cells.Add(Tooth.DisplayOrthoCommas(listOrthoHardwares[i].ToothRange,toothNumberingNomenclature));
						break;
					case EnumOrthoHardwareType.Wire:
						row.Cells.Add(Tooth.DisplayOrthoDash(listOrthoHardwares[i].ToothRange,toothNumberingNomenclature));
						break;
				}
				OrthoHardwareSpec orthoHardwareSpec=listOrthoHardwareSpecs.Find(x=>x.OrthoHardwareSpecNum==listOrthoHardwares[i].OrthoHardwareSpecNum);
				row.Cells.Add(orthoHardwareSpec?.Description??"");//null when the specification no longer exists
				string noteBuilder="";
				if(listOrthoHardwares[i].IsHidden) {
					noteBuilder=Lan.g(this,"(Hidden)");
				}
				if(!string.IsNullOrWhiteSpace(listOrthoHardwares[i].Note)) {
					if(!string.IsNullOrWhiteSpace(noteBuilder)) {
						noteBuilder+=" - ";
					}
					noteBuilder+=listOrthoHardwares[i].Note;
				}
				row.Cells.Add(noteBuilder);
				row.Tag=listOrthoHardwares[i];
				gridOrtho.ListGridRows.Add(row);
			}
			gridOrtho.EndUpdate();
			Cursor=Cursors.Default;
		}

		private void FillGridOrthoChart(){
			if(IsPatientNull()) {
				gridOrtho.BeginUpdate();
				gridOrtho.ListGridRows.Clear();
				gridOrtho.Columns.Clear();
				gridOrtho.EndUpdate();
				return;
			}
			Cursor=Cursors.WaitCursor;
			gridOrtho.SelectionMode=GridSelectionMode.None;
			//Get all the corresponding fields from the OrthoChartTabLink table that are associated with the currently selected ortho tab.
			OrthoChartTab orthoChartTab=(OrthoChartTab)tabControlOrthoCategories.SelectedTab.Tag;
			List<DisplayField> listDisplayFieldsAll=DisplayFields.GetForCategory(DisplayFieldCategory.OrthoChart);
			List<string> listDisplayFieldNames=new List<string>();
			for(int i=0;i<listDisplayFieldsAll.Count;i++) {
				listDisplayFieldNames.Add(listDisplayFieldsAll[i].Description);
			}
			List<DisplayField> listDisplayFields=//GetDisplayFieldsForCurrentTab();
				OrthoChartTabLinks.GetWhere(x => x.OrthoChartTabNum==orthoChartTab.OrthoChartTabNum)//Determines the number of items that will be returned
				.OrderBy(x => x.ItemOrder)//Each tab is ordered based on the ortho tab link entry
				.Select(x => listDisplayFieldsAll.FirstOrDefault(y => y.DisplayFieldNum==x.DisplayFieldNum))//Project all corresponding display fields in order
				.Where(x => x!=null)//Can happen when there is an OrthoChartTabLink in the database pointing to an invalid display field.
				.ToList();//Casts the projection to a list of display fields
			int sigColIdx=-1;
			int gridMainScrollValue=gridOrtho.ScrollValue;
			gridOrtho.BeginUpdate();
			//Set the title of the grid to the title of the currently selected ortho chart tab.  This is so that medical users don't see Ortho Chart.
			gridOrtho.Title=orthoChartTab.TabName;
			gridOrtho.Columns.Clear();
			GridColumn col;
			//First column will always be the date.  gridMain_CellLeave() depends on this fact.
			col=new GridColumn(Lan.g(this,"Date"),135);
			gridOrtho.Columns.Add(col);
			for(int i=0;i<listDisplayFields.Count;i++) {
				string columnHeader=listDisplayFields[i].Description;
				if(listDisplayFields[i].DescriptionOverride!=""){
					columnHeader=listDisplayFields[i].DescriptionOverride;
				}
				int colWidth=listDisplayFields[i].ColumnWidth;
				OrthoChartTabLink orthoChartTabLink=OrthoChartTabLinks.GetWhere(x => x.OrthoChartTabNum==orthoChartTab.OrthoChartTabNum 
					&& x.DisplayFieldNum==listDisplayFields[i].DisplayFieldNum).FirstOrDefault();
				if(orthoChartTabLink?.ColumnWidthOverride>0) {
					colWidth=orthoChartTabLink.ColumnWidthOverride;
				}
				if(!string.IsNullOrEmpty(listDisplayFields[i].PickList)) {
					List<string> listComboOptions=listDisplayFields[i].PickList.Split(new string[] { "\r\n" },StringSplitOptions.None).ToList();
					col=new GridColumn(columnHeader,colWidth){ListDisplayStrings=listComboOptions };
				}
				else {
					col=new GridColumn(columnHeader,colWidth,true);
					if(listDisplayFields[i].InternalName=="Signature") {
						sigColIdx=gridOrtho.Columns.Count;
						col.IsEditable=false;
					}
					if(listDisplayFields[i].InternalName=="Provider") {
						col.IsEditable=false;
					}
				}
				col.Tag=listDisplayFields[i].Description;
				gridOrtho.Columns.Add(col);
			}
			gridOrtho.ListGridRows.Clear();
			GridRow row;
			DateTime dateTimeFrom=DateTime.MinValue;
			DateTime dateTimeTo=DateTime.MinValue;
			if(dateTimeTo==DateTime.MinValue) {//Happens on load, when we add a row and reset grid, and when we choose 'All Dates' in the date range picker.
				dateTimeTo=DateTime.MaxValue;
			}
			SignatureBoxWrapper signatureBoxWrapper=new SignatureBoxWrapper();
			signatureBoxWrapper.SignatureMode=SignatureBoxWrapper.SigMode.OrthoChart;
			Pd.ListOrthoChartRows=Pd.ListOrthoChartRows.OrderBy(x=>x.DateTimeService).ToList();
			for(int r=0;r<Pd.ListOrthoChartRows.Count;r++){
				if(!Pd.ListOrthoChartRows[r].DateTimeService.Date.Between(dateTimeFrom,dateTimeTo) ){
					continue;
				}
				if(Pd.ListOrthoChartRows[r].ListOrthoCharts.Count>0){ 
					if(!Pd.ListOrthoChartRows[r].ListOrthoCharts.Any(x => listDisplayFieldNames.Contains(x.FieldName))){
						continue;
					}
				}
				row=new GridRow();
				//Show Date only by default.
				string dateTimeService=Pd.ListOrthoChartRows[r].DateTimeService.ToShortDateString();
				if(Pd.ListOrthoChartRows[r].DateTimeService.TimeOfDay!=TimeSpan.Zero) {
					//Show DateTime if not midnight
					dateTimeService=Pd.ListOrthoChartRows[r].DateTimeService.ToString();
				}
				row.Cells.Add(dateTimeService);
				for(int i=0;i<listDisplayFields.Count;i++) {
					string cellValue="";
					if(listDisplayFields[i].InternalName=="Signature") {
						//handled separately
					}
					else if(listDisplayFields[i].InternalName=="Provider"){
						cellValue=Providers.GetAbbr(Pd.ListOrthoChartRows[r].ProvNum);
					}
					else{
						OrthoChart orthoChart=Pd.ListOrthoCharts.Find(x => x.OrthoChartRowNum==Pd.ListOrthoChartRows[r].OrthoChartRowNum 
							&& x.FieldName==listDisplayFields[i].Description);
						if(orthoChart!=null) {
							cellValue=orthoChart.FieldValue;
						}
					}
					if(!string.IsNullOrEmpty(listDisplayFields[i].PickList)) {
						List<string> listComboOptions=listDisplayFields[i].PickList.Split(new string[] { "\r\n" },StringSplitOptions.None).ToList();
						GridCell gridCell=new GridCell(cellValue);
						gridCell.ComboSelectedIndex=listComboOptions.FindIndex(x => x==cellValue);
						row.Cells.Add(gridCell);
						continue;
					}
					row.Cells.Add(cellValue);
				}
				FormOrthoChart.OrthoSignature orthoSignature=new FormOrthoChart.OrthoSignature(Pd.ListOrthoChartRows[r].Signature);
				string sigColumnName="";
				DisplayField displayFieldSig=listDisplayFields.Find(x => x.InternalName=="Signature");
				if(displayFieldSig!=null){
					sigColumnName=displayFieldSig.Description;
				}
				List<OrthoChart> listOrthoCharts=Pd.ListOrthoCharts.FindAll(x => x.OrthoChartRowNum==Pd.ListOrthoChartRows[r].OrthoChartRowNum && x.FieldValue!="" && x.FieldName!=sigColumnName);
				DateTime dateTime=Pd.ListOrthoChartRows[r].DateTimeService;
				string keyData=OrthoCharts.GetKeyDataForSignatureHash(Pd.Patient,listOrthoCharts,dateTime);
				signatureBoxWrapper.FillSignature(orthoSignature.IsTopaz,keyData,orthoSignature.SigString);
				if(orthoSignature.SigString!="") {
					if(!signatureBoxWrapper.IsValid) {
						//This ortho chart may have been signed when we were using the patient name in the hash. Try hashing the signature with the patient name.
						keyData=OrthoCharts.GetKeyDataForSignatureHash(Pd.Patient,listOrthoCharts
							.FindAll(x => x.FieldValue!="" && x.FieldName!=sigColumnName),dateTime,doUsePatName:true);
						signatureBoxWrapper.FillSignature(orthoSignature.IsTopaz,keyData,orthoSignature.SigString);
					}
					if(signatureBoxWrapper.IsValid) {
						row.ColorBackG=Color.FromArgb(220,255,225);//pale green
						if(sigColIdx > 0) {//User might be viewing a tab that does not have the signature column.  Greater than 0 because index 0 is a Date column.
							row.Cells[sigColIdx].Text=Lan.g(this,"Signed");
						}
					}
					else {
						row.ColorBackG=Color.FromArgb(255,220,220);//pale pink
						if(sigColIdx > 0) {//User might be viewing a tab that does not have the signature column.  Greater than 0 because index 0 is a Date column.
							row.Cells[sigColIdx].Text=Lan.g(this,"Invalid");
						}
					}
				}
				if(!row.Cells.Skip(1).All(x => string.IsNullOrWhiteSpace(x.Text))) {
					//Skip the first cell in row(Date field). If at least one of the other cells has a value, then add the row.
					gridOrtho.ListGridRows.Add(row);
				}
			}
			gridOrtho.EndUpdate();
			signatureBoxWrapper?.Dispose();
			if(gridMainScrollValue==0) {
				gridOrtho.ScrollToEnd();
				Cursor=Cursors.Default;
				return;
			}
			gridOrtho.ScrollValue=gridMainScrollValue;
			gridMainScrollValue=0;
			Cursor=Cursors.Default;
		}

		private void gridOrtho_DoubleClick(object sender,EventArgs e) {
			//Patient was nulled.
			if(IsPatientNull()) {
				return;
			}
			//this is not a CellDoubleClick. They can click in the area below the rows.
			int idx=tabControlOrthoCategories.SelectedIndex;
			if(idx==0){
				return;//clicks in the hardware grid use CellDoubleClick
			}
			FormOrthoChart.ShowNonModal(FindForm(),GetPatientWhole(),idx-1,OrthoChartSaved);//25.3: no longer blocks the program.
		}

		private void gridOrtho_CellDoubleClick(object sender,ODGridClickEventArgs e) {
			using ApiSaveScope apiSaveScope=SavesOfChart();//READS-CHART
			int idx=tabControlOrthoCategories.SelectedIndex;
			if(idx>0){
				return;//tabs other than the hardware grid use DoubleClick
			}
			using FormOrthoHardwareEdit formOrthoHardwareEdit=new FormOrthoHardwareEdit();
			formOrthoHardwareEdit.OrthoHardwareCur=(OrthoHardware)gridOrtho.ListGridRows[e.Row].Tag;
			formOrthoHardwareEdit.ShowDialog();
			ModuleSelected(Pd.PatNum);
		}

		private void MenuItemOrthoDelete_Click(object sender,EventArgs e) {
			using ApiSaveScope apiSaveScope=SavesOfChart();//READS-CHART
			if(!MsgBox.Show(this,MsgBoxButtons.OKCancel,"Delete?")){
				return;
			}
			if(ClinicalCalls.IsOn()) {//MA-ROUTE-CHART: all of them in one save
				ClinicalL.TrySave(() => OrthoSaves.DeleteHardware(gridOrtho.SelectedTags<OrthoHardware>()));
			}
			for(int i=0;i<gridOrtho.SelectedIndices.Length && !ClinicalCalls.IsOn();i++){
				OrthoHardware orthoHardware=(OrthoHardware)gridOrtho.ListGridRows[gridOrtho.SelectedIndices[i]].Tag;
				OrthoHardwares.Delete(orthoHardware.OrthoHardwareNum);
			}
			ModuleSelected(Pd.PatNum);
		}
		#endregion Methods - Private - Tab Ortho

		#region Classes - Nested
		///<summary>Class that holds a DataRow along with the index of the table it is a part of.</summary>
		private class DataRowWithIdx {
			public DataRow DataRow;
			public int Index;

			public DataRowWithIdx(DataRow dataRow,int index) {
				DataRow=dataRow;
				Index=index;
			}
		}

		///<summary>Each item can be either a Doc or a Mount</summary>
		private class ImageInfo{
			public long DocNum;
			public long MountNum;
			public DateTime DateCreated;
		}
		#endregion Classes - Nested

	}//end class

	#region Class - ODDataRowComparer
	/// <summary>Compares two given DataRows by their associated row types and PK column.</summary>
	public class ODDataRowComparer : IEqualityComparer<DataRow> {
		public bool Equals(DataRow dataRowX,DataRow dataRowY) {
			ProgNotesRowType progNotesRowTypeX=ChartModules.GetRowType(dataRowX,out long rowXPK);
			ProgNotesRowType progNotesRowTypeY=ChartModules.GetRowType(dataRowY,out long rowYPK);
			return (progNotesRowTypeX==progNotesRowTypeY && rowXPK==rowYPK);
		}

		public int GetHashCode(DataRow dataRowObj) {
			return 0;
		}
	}
	#endregion Class - ODDataRowComparer
}