/*=============================================================================================================
Open Dental 
Copyright 2003-2023  Jordan Sparks, DMD.  http://www.opendental.com

This program is free software; you can redistribute it and/or modify it under the terms of the
GNU Db Public License as published by the Free Software Foundation; either version 2 of the License,
or (at your option) any later version.

This program is distributed in the hope that it will be useful, but without any warranty. See the GNU Db Public License
for more details, available at http://www.opensource.org/licenses/gpl-license.php

Any changes to this program must follow the guidelines of the GPL license if a modified version is to be
redistributed.
===============================================================================================================*/

using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Printing;
using System.Data;
using System.Diagnostics;
using System.Collections;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Media;
using Microsoft.Win32;
using System.Net;
using System.Net.Sockets;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Permissions;
using System.Security.Policy;
using System.Security.Principal;
using System.Threading;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.Clinical;
using OpenPmsDentalBusiness.Api.Ledger;
using OpenPmsDentalBusiness.Api.ImagesArea;
using OpenPmsDentalBusiness.Api.TasksArea;
using OpenPmsDentalBusiness.Api.Workflow;
using OpenPmsDentalBusiness.UI;
using CodeBase;
using DataConnectionBase;
using System.Security.AccessControl;
using System.Xml;
using System.Xml.XPath;
using System.Xml.Serialization;
using SparksToothChart;
//using OpenPmsDental.SmartCards;
using OpenPmsDental.UI;
using System.ServiceProcess;
using System.Linq;
using OpenPmsDental.Bridges;
using ServiceManager;
using OpenDentalImaging;
using StartWithoutDatabase=OpenPmsDentalBusiness.Api.StartWithoutDatabase;
using PatientEditReads=OpenPmsDentalBusiness.Api.PatientsArea.PatientEditReads;
using ReleaseCombinations=OpenPmsDentalBusiness.Api.ReleaseCombinations;

namespace OpenPmsDental{
	///<summary></summary>
	public partial class FormOpenDental:FormODBase {
		#region Fields - Public
		///<summary>This is used to determine how Open Dental closed.  If this is set to anything but 0 then some kind of error occurred and Open Dental was forced to close.  Currently only used when updating Open Dental silently.</summary>
		public static int ExitCode=0;
		///<summary>Class for holding command line args passed in when program starts.</summary>
		public CommandLineArgs CommandLineArgs_;
		///<summary>True if there is already a different instance of OD running.  This prevents attempting to start the listener.</summary>
		public bool IsSecondInstance;
		#endregion Fields - Public

		#region Fields - Private Static
		///<summary>This is the singleton instance of the FormOpenDental. This allows us to have S_ methods that are public static and can be called from anywhere in the program to update FormOpenDental.</summary>
		private static FormOpenDental _formOpenDentalSingleton;
		///<summary>Todo: look into this dict of dicts.</summary>
		private static Dictionary<long,Dictionary<long,DateTime>> _dictionaryBlockedAutomations;
		///<summary>Task Popups use this upper limit of open FormTaskEdit instances to determine if a task should popup.  More than 115 open FormTaskEdit has been observed to crash the program.  See task #1481164.</summary>
		private static int _popupPressureReliefLimit=20;//20 is chosen arbitrarily.  We could implement a preference for this, with a max of 115.
		private static bool _isTreatPlanSortByTooth;
		///<summary>In most cases, CurPatNum should be used instead of _CurPatNum.</summary>
		private static long _patNumCur;
		#endregion Fields - Private Static

		#region Fields - Private
		///<summary>When user logs out, this keeps track of where they were for when they log back in.</summary>
		private EnumModuleType _moduleTypeLast;
		private Bitmap _bitmapIcon;
		///<summary>A list of button definitions for this computer.  These button defs display in the lightSignalGrid1 control.</summary>
		private SigButDef[] _arraySigButDefs;
		private bool _isMouseDownOnSplitter;
		private Point _pointSplitterOriginalLocation;
		private Point _pointOriginalMouse;
		///<summary>This list will only contain events for this computer where the users clicked to disable a popup for a specified period of time.  So it won't typically have many items in it.</summary>
		private List<PopupEvent> _listPopupEvents;
		private FormAlerts _formAlerts;
		private FormTerminalManager _formTerminalManager;
		private Form _formRecentlyOpenForLogoff;
		///<summary>When auto log off is in use, we don't want to log off user if they are in the FormLogOn window.  Mostly a problem when using web service because CurUser is not null.</summary>
		private bool _isFormLogOnLastActive;
		private FormCertifications _formCertifications;
		private FormCreditRecurringCharges _formCreditRecurringCharges;
		private long _patNumPrevious;
		private DateTime _datePopupDelay;
		///<summary>A secondary cache only used to determine if preferences related to the redrawing of the Chart module have been changed (the relay's
		///snapshot of the chart settings).</summary>
		private ToothChartSettingsSnapshot _toothChartSettingsSnapshot=new ToothChartSettingsSnapshot();
		///<summary>A secondary cache only used to determine if preferences related to the redrawing of the non-modal task list have been changed.</summary>
		private Dictionary<string,object> _dictionaryTaskListPrefsCache=new Dictionary<string,object>();
		///<summary>A specific reference to the "Task" button. This special reference helps us refresh the notification text on the button after the user changes.</summary>
		private ODToolBarButton _toolBarButtonTask;
		/// <summary>Command line can pass in show=... "Popup", "Popups", "ApptsForPatient", or "SearchPatient".  Stored here as lowercase.</summary>
		private string _strCmdLineShow="";
		private FormUserQuery _formUserQuery;
		private OpenPmsDentalGraph.FormDashboardEditTab _formDashboardEditTab;
		///<summary>Tracks the reminder tasks for the currently logged in user.  Is null until the first signal refresh.  Includes new and viewed tasks.</summary>
		private List<Task> _listTasksReminders=null;
		///<summary>Gets initialized or refreshed when searching for archived task lists to exclude from reminders</summary>
		private Dictionary<long,TaskList> _dictionaryAllTaskLists;
		///<summary>Tracks reminder tasks that were not allowed to popup because we had too many FormTaskEdit windows open already.</summary>
		private List<Task> _listTasksRemindersOverLimit=null;
		///<summary>CATCHUP-PROG (docs/specs/catch-up-program.md, section 3): how far the reminders have been checked, so one that came due while the
		///computer was idle pops up once when it is active again, and none pops up twice for the same due time.</summary>
		private readonly TaskReminderCatchUp _taskReminderCatchUp=new TaskReminderCatchUp();
		///<summary>Tracks the normal (non-reminder) tasks for the currently logged in user.  Is null until the first signal refresh.</summary>
		private List<long> _listTaskNumsNormal=null;
		///<summary>Tracks the UserNum of the user for which the _listReminderTaskNums and _listOtherTaskNums belong to so we can compensate for different users logging off/on.</summary>
		private long _userNumTasks=0;
		///<summary>The date the appointment module reminders tab was last refreshed.</summary>
		private DateTime _dateReminderRefresh=DateTime.MinValue;
		///<summary>The alerts of the current user and clinic.</summary>
		private AlertLines _alertLines=AlertLines.None;
		private FormXWebTransactions _formXWebTransactions;
		private FormLoginFailed _formLoginFailed=null;
		///<summary>We will send a maximum of 1 exception to HQ that occurs when processing signals.</summary>
		private Exception _exceptionSignalsTick;
		///<summary>This will be set to true if regular signal processing has been paused due to inactivity, or if a user is logged out.  When signal processing resumes, the current Application.ProductVersion will be compared to the db value of PrefName.ProgramVersion and if these two versions don't match, the user will get a message box informing them that OD will have to shutdown and the user will have to relaunch to correct the version mismatch.  We will also check the UpdateInProgressOnComputerName and CorruptedDatabase prefs.</summary>
		private bool _onlyProcessHighPrioritySignals=false;
		///<summary>This is the location of the splitter at 96dpi. That way, it can be reliably and consistently redrawn, regardless of the current dpi.  Either X or Y will be ignored.  For example, if it's docked to the bottom, then only Y will be used.</summary>
		private PointF _pointFPanelSplitter96dpi;
		private FormCareCreditTransactions _formCareCreditTransactions;
		///<summary>This is used for checking for shutdown signals while inactive, see SignalsTickWhileInactive()</summary>
		private DateTime _dateTimeSignalShutdownLastChecked=DateTime.MinValue;
		///<summary>SPEED step 2: the start has not asked yet whether indexes are switched off. See CheckIndexesInBackground().</summary>
		private bool _isIndexCheckDue;
		///<summary>Only instance of Dynamic Pay Plan Overcharge window.</summary>
		private FormRpDPPOvercharged _formRpDPPOvercharged;
		///<summary>There is one instance of this object. References are passed to each module. This object is never initialized other than this one spot. This abbreviation is approved because this will be very heavily used and needs to not take up space.</summary>
		private PatientData _pd=new PatientData();
		#endregion Fields - Private

		///<summary>The pictures of the main toolbar's ImageList by index (UI-9b-1, docs/port-notes/UI-9b.md): the purposes of today's ImageIndex
		///pictures in their order, as icons (ToolBarOD.SetImageListIcons), so a plug-in's button set by ImageIndex (FormOpenDental.LayoutToolBar_end)
		///still shows the same purpose. The window's own buttons take an EnumIcons; program links add their pictures after these by key.</summary>
		public static readonly EnumIcons[] ArrayIconsImageList=new EnumIcons[] {
			EnumIcons.PatSelect,EnumIcons.CommLog,EnumIcons.Email,EnumIcons.TaskList,EnumIcons.Label,EnumIcons.Text
		};

		#region Constructor
		///<summary></summary>
		public FormOpenDental(string[] cla){
			_formOpenDentalSingleton=this;
			Logger.DoVerboseLogging=PrefC.IsVerboseLoggingSession;
			Logger.LogToPath("Ctor",LogPath.Startup,LogPhase.Start);
			CommandLineArgs_=new CommandLineArgs(cla);
			FormSplash formSplash=new FormSplash();
			if(CommandLineArgs_.ArrayCommandLineArgs.Length==0) {
				formSplash.Show();
			}
			InitializeComponent();
			InitializeLayoutManager();
			if(LayoutManagerForms.IsTestingMode()){//For rapid testing, we need it to start center screen, not max.
				/*
				WindowState=FormWindowState.Normal;
				Size=new Size(1400, 900);
				Rectangle rectangleWorkingArea=System.Windows.Forms.Screen.FromHandle(Handle).WorkingArea;
				Location=new Point(
					rectangleWorkingArea.X+rectangleWorkingArea.Width/2-Width/2,
					rectangleWorkingArea.Y+rectangleWorkingArea.Height/2-Height/2
					);*/
			}
			_fontTitle=new Font("Segoe",13);
			SystemEvents.SessionSwitch+=new SessionSwitchEventHandler(SystemEvents_SessionSwitch);
			SystemEvents.PowerModeChanged+=Visits_PowerModeChanged;//SCRIBE-8b: as a locked computer
			//toolbar		
			ToolBarMain=new ToolBarOD();
			ToolBarMain.Name="ToolBarMain";
			ToolBarMain.Location=new Point(51,0);
			ToolBarMain.Size=new Size(931,25);
			ToolBarMain.Dock=DockStyle.Top;
			ToolBarMain.SetImageListIcons(ArrayIconsImageList);//UI-9b-1: the list of icons (program links and plug-ins add to it)
			ToolBarMain.ButtonClick+=new ODToolBarButtonClickEventHandler(toolBarMain_ButtonClick);
			LayoutManager.Add(ToolBarMain,this);
			//module bar
			moduleBar=new ModuleBar();
			moduleBar.Location=new Point(0,0);
			moduleBar.Size=new Size(51,626);
			moduleBar.Dock=DockStyle.Left;
			moduleBar.ButtonClicked+=new ButtonClickedEventHandler(moduleBar_ButtonClicked);
			moduleBar.SlotsChanged+=moduleBar_SlotsChanged;
			LayoutManager.Add(moduleBar,this);
			InitializeNoticeLine();//READS-L5: under the menu bar, over the module bar and the toolbar (FormOpenDentalEvents.cs)
			menuMain.SendToBack();//so it has top dock priority
			//MAIN MODULE CONTROLS
			splitContainer.ColorBorder=BackColor;//the border was only visible in design mode so that we could see it.
			//contrAppt
			controlAppt=new ControlAppt() { Visible=false };
			controlAppt.Dock=DockStyle.Fill;
			LayoutManager.Add(controlAppt,splitContainer.Panel1);
			//contrFamily
			controlFamily=new ControlFamily() { Visible=false };
			controlFamily.Dock=DockStyle.Fill;
			LayoutManager.Add(controlFamily,splitContainer.Panel1);
			//contrFamilyEcw
			controlFamilyEcw=new ControlFamilyEcw() { Visible=false };
			controlFamilyEcw.Dock=DockStyle.Fill;//FB-4d: was controlFamily, which put Family's own docking back after the layout manager took it, so
			//Family filled the whole module area over a module shown on the right side
			LayoutManager.Add(controlFamilyEcw,splitContainer.Panel1);
			//contrAccount
			controlAccount=new ControlAccount() { Visible=false };
			controlAccount.Dock=DockStyle.Fill;
			LayoutManager.Add(controlAccount,splitContainer.Panel1);
			//contrTreat
			controlTreat=new ControlTreat() { Visible=false };
			controlTreat.Dock=DockStyle.Fill;
			LayoutManager.Add(controlTreat,splitContainer.Panel1);
			//contrChart
			controlChart=new ControlChart();
			controlChart.Visible=false;
			controlChart.Dock=DockStyle.Fill;
			controlChart.EventImageClick += ControlChart_ImageClick;
			controlChart.Pd=_pd;
			LayoutManager.Add(controlChart,splitContainer.Panel1);
			PatientWindows_Start();//FB-2d: windows beside the program
			ModuleWindows_Start();//FB-2c: modules in their own windows
			//contrImages
			//Moved down to Load because it needs a pref to decide which one to load.
			//contrManage
			controlManage=new ControlManage() { Visible=false };
			controlManage.Dock=DockStyle.Fill;
			LayoutManager.Add(controlManage,splitContainer.Panel1);
			InitializeCrm();//CRM-1: the CRM module, hidden until a sign-in's check says it is there (FormOpenDentalCrm.cs)
			InitializeDictation();//SCRIBE-1c: dictation into notes, off until a sign-in's check says it is there (FormOpenDentalDictation.cs)
			userControlDashboard=new UserControlDashboard();
			//userControlDashboard.Anchor=AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Bottom;
			userControlDashboard.Dock=DockStyle.Fill;
			userControlDashboard.Size=new Size(splitContainer.Panel2.Width,splitContainer.Panel2.Height);
			userControlDashboard.AutoScroll=true;
			LayoutManager.Add(userControlDashboard,splitContainer.Panel2);
			userControlTasks1=new UserControlTasks() { Visible=false };
			LayoutManager.Add(userControlTasks1,this);
			panelSplitter.ContextMenuStrip=menuSplitter;
			menuItemDockBottom.Checked=true;
			DataValid.EventInvalid+=(sender,e)=>DataValid_BecameInvalid(e);
			GlobalFormOpenDental.EventLockODForMountAcquire+=(sender,isEnabled)=>LockODForMountAcquire(isEnabled);
			GlobalFormOpenDental.EventRefreshCurrentModule+=(sender,isClinicRefresh)=>RefreshCurrentModule(isClinicRefresh:isClinicRefresh);
			GlobalFormOpenDental.EventModuleSelected+=(sender,e)=>GotoModule_ModuleSelected(e);
			GlobalFormOpenDental.EventPatientSelected+=(sender,e)=>Contr_PatientSelected(e);
			GlobalFormOpenDental.SendTextMessage=toolButTxtMsg_Click;
			GlobalFormOpenDental.IsCrmTextingAvailable=IsCrmTextingAvailable;
			GlobalFormOpenDental.GoToModule=GotoModule_ModuleSelected;
			FormLauncher.EventLaunch+=FormLauncherHelper.Launch;
			//Hook up the signal processing event to the timerSignal.
			timerSignals.Tick+=timerSignals_Tick;
			Logger.LogToPath("Ctor",LogPath.Startup,LogPhase.End);
			//Plugins.HookAddCode(this,"FormOpenDental.Constructor_end");//Can't do this because no plugins loaded.
			formSplash.Close();
		}
		#endregion Constructor

		#region Properties
		///<summary>PatNum for currently loaded patient.</summary>
		[Browsable(false)]
		public static long PatNumCur {
			get {
				return _patNumCur;
			}
			set {
				if(value==_patNumCur) {
					return;
				}
				_patNumCur=value;
				CrashReport.Note("Patient selected: PatNum "+value);//FB-1: the number only, for a crash report
				PatientSelectedAudit.LogIfEnabled(value);//Patient Selected audit entry (25.4), when the office turned it on.
				ODEvent.Fire(ODEventType.Patient,value);
			}
		}

		///<summary>Dictionary of AutomationNums mapped to a dictionary of patNums and dateTimes. The dateTime is the time that the given automation for a specific patient should be blocked until. Dictionary removes any entries whos blocked until dateTime is greater than DateTime.Now before returning.  Currently only used when triggered Automation.AutoAction == AutomationAction.PopUp</summary>
		[Browsable(false)]
		public static Dictionary<long,Dictionary<long,DateTime>> DicBlockedAutomations {
			get {
				if(_dictionaryBlockedAutomations==null){
					_dictionaryBlockedAutomations=new Dictionary<long,Dictionary<long,DateTime>>();
					return _dictionaryBlockedAutomations;
				}
				List<long> listAutoNums=_dictionaryBlockedAutomations.Keys.ToList();
				List<long> listPatNums;
				for(int i=0;i<listAutoNums.Count;i++) {//Key is an AutomationNum
					listPatNums=_dictionaryBlockedAutomations[listAutoNums[i]].Keys.ToList();
					for(int j=0;j<listPatNums.Count;j++) {//Key is a patNum for current AutomationNum key.
						if(_dictionaryBlockedAutomations[listAutoNums[i]][listPatNums[j]]>DateTime.Now) {//Disable time has not expired yet.
							continue;
						}
						_dictionaryBlockedAutomations[listAutoNums[i]].Remove(listPatNums[j]);//Remove automation for current user since block time has expired.
						//Since we removed an entry from the lower level dictionary we need to check if there are still entries in the top level dictionary. 
					}
					if(_dictionaryBlockedAutomations[listAutoNums[i]].Count()==0) {//Top level dictionary no longer contains entries for current automationNum.
						_dictionaryBlockedAutomations.Remove(listAutoNums[i]);
					}
				}
				return _dictionaryBlockedAutomations;
			}
		}

		///<summary>Loads this value from PrefName.TreatPlanSortByTooth on startup.  The user can change this value without changing the pref from the treatplan module.
		///It moves the rows only: the estimates go by the preference.</summary>
		[Browsable(false)]
		public static bool IsTreatPlanSortByTooth {
			get {
				return _isTreatPlanSortByTooth;
			}
			set {
				_isTreatPlanSortByTooth=value;
				PrefC.IsTreatPlanSortByTooth=value;
			}
		}

		///<summary>List of tab titles for the TabProc control. Used to get accurate preview in sheet layout design view. Returns a list of one item called "Tab" if something goes wrong.</summary>
		[Browsable(false)]
		public static List<string> S_Contr_TabProcPageTitles { 
			get { 
				return _formOpenDentalSingleton.controlChart.GetListTabProcPageTitles(); 
			} 
		}
		#endregion Properties

		#region Methods - Event Handlers - Form
		private void FormOpenDental_Load(object sender,System.EventArgs e) {
			//We want the main window to show prior to the DataConnection dialog, so there's nothing much to do here.
			//LayoutToolBar();//It would be nice to see the toolbar, but it would take a little fiddling.
			Logger.LogToPath("LayoutMenu",LogPath.Startup,LogPhase.Start);
			LayoutMenu();
			Logger.LogToPath("LayoutMenu",LogPath.Startup,LogPhase.End);
			Logger.LogToPath("LayoutFormBoundsAndFonts",LogPath.Startup,LogPhase.Start);
			LayoutManager.LayoutFormBoundsAndFonts(this);
			Logger.LogToPath("LayoutFormBoundsAndFonts",LogPath.Startup,LogPhase.End);
			string appDir=Application.StartupPath;
			if(File.Exists(Path.Combine(appDir,"NoD2D.txt"))){
				IconLibrary.OnlyGDI=true;
			}
			EscClosesWindow=false;
			//Inventory tracking: the Materials used panel opens by itself after the user completes procedures, from any window.
			MaterialsUsedL.Start(this);
			//CRM-3a: this workstation's softphone, when it is on in its local settings (softphone.xml); needs no database.
			StartSoftphone();
		}

		private void FormOpenDental_Shown(object sender,EventArgs e) {
			Logger.LogToPath("FormOpenDentalShown",LogPath.Startup,LogPhase.Start);
			_drawingHandles.Watch();//DRAWING-HANDLES
			FormOpenDentalShown();
			Logger.LogToPath("FormOpenDentalShown",LogPath.Startup,LogPhase.End);
		}

		///<summary>For as long as the program runs.</summary>
		private readonly DrawingHandles _drawingHandles=new DrawingHandles();

		public void FormOpenDentalShown() {
			//In order for the "Automatically show the touch keyboard in windowed apps when there's no keyboard attached to your device" Windows setting
			//to work we have to invoke the following line.  Surrounded in a try catch because the user can simply put the OS into tablet mode.
			//Affects WPF RichTextBoxes accross the entire program.
			ODException.SwallowAnyException(() => {
				System.Windows.Automation.AutomationElement.FromHandle(this.Handle);//Just invoking this method wakes up something deep within Windows...
			});
			//Flag the userod cache as NOT allowed to cache any items for security purposes.
			Userods.SetIsCacheAllowed(false);
			//TopMost=true;
			//Application.DoEvents();
			//TopMost=false;
			//Activate();
			//This will be increased to 4 hours below but only after the convert script has succeeded.
			DataConnection.ConnectionRetryTimeoutSeconds=(int)TimeSpan.FromMinutes(1).TotalSeconds;
			//Have the auto retry timeout monitor throw an exception after the timeout specified above.
			//If left false, then the application would fall into an infinite wait and we can't afford to have that happen at this point.
			//This will get set to false down below after we register for the DataConnectionLost event which will display the Data Connection Lost window.
			DataConnection.DoThrowOnAutoRetryTimeout=true;
			AllNeutral();
			string odUser=CommandLineArgs_.UserName??"";
			string odPassHash=CommandLineArgs_.PassHash??"";
			bool isSilentUpdate=(CommandLineArgs_.IsSilentUpdate??"").Contains("true");
			string odPassword=CommandLineArgs_.OdPassword??"";
			string odPassObfuscated=CommandLineArgs_.OdPassObfuscated??"";
			if(odPassword=="" && odPassObfuscated!="") {
				Secrets.Decrypt(odPassObfuscated,out odPassword);
			}
			string serverName=CommandLineArgs_.ServerName??"";
			string databaseName=CommandLineArgs_.DatabaseName??"";
			string mySqlUser=CommandLineArgs_.MySqlUser??"";
			string mySqlPassword=CommandLineArgs_.MySqlPassword??"";
			string mySqlPassHash=CommandLineArgs_.MySqlPassHash??"";
			string mySqlPassObfuscated=CommandLineArgs_.MySqlPassObfuscated??"";
			if(mySqlPassword=="" && mySqlPassObfuscated!="") {
				Secrets.Decrypt(mySqlPassObfuscated,out mySqlPassword);
			}
			bool useDynamicMode=(CommandLineArgs_.UseDynamicMode??"").Contains("true");
			string domainUser=CommandLineArgs_.DomainUser??"";
			string webServiceUri=CommandLineArgs_.WebServiceUri??"";
			string clinicNumCLA=CommandLineArgs_.ClinicNum??"";
			YN webServiceIsEcw=YN.Unknown;
			if(!CommandLineArgs_.WebServiceIsEcw.IsNullOrEmpty()) {
				if(CommandLineArgs_.WebServiceIsEcw=="true") {
					webServiceIsEcw=YN.Yes;
				}
				else {
					webServiceIsEcw=YN.No;
				}
			}
			YN noShow=YN.Unknown;
			if(webServiceUri!="") {//a web service was specified
				if(odUser!="" && odPassword!="") {//and both a username and password were specified
					noShow=YN.Yes;
				}
			}
			else if(databaseName!="") {
				noShow=YN.Yes;
			}
			//Users that want to silently update MUST pass in the following command line args.
			//A MySQL password only for a server on this computer: for a server over the network the password stored on this computer is used
			//and one on the command line is refused (docs/specs/db-connection-security.md).
			if(isSilentUpdate && (odUser.Trim()==""
					|| (odPassword.Trim()=="" && odPassHash.Trim()=="")
					|| serverName.Trim()==""
					|| databaseName.Trim()==""
					|| mySqlUser.Trim()==""
					|| (mySqlPassword.Trim()=="" && mySqlPassHash.Trim()=="" && DbConnectionSecurity.IsLoopbackServer(serverName)))) {
				ExitCode=104;//Required command line arguments have not been set for silent updating
				Environment.Exit(ExitCode);
				return;
			}
			Version versionOd=Assembly.GetAssembly(typeof(FormOpenDental)).GetName().Version;
			Version versionObBus=Assembly.GetAssembly(typeof(Db)).GetName().Version;
			if(versionOd!=versionObBus) {
				if(isSilentUpdate) {
					ExitCode=105;//File versions do not match
				}
				else {//Not a silent update.  Show a warning message.
							//No MsgBox or Lan.g() here, because we don't want to access the database if there is a version conflict.
					MessageBox.Show("Mismatched program file versions. Please run the Open PMS - Dental setup file again on this computer.");
				}
				Environment.Exit(ExitCode);
				return;
			}
			string problemOfRelease=ReleaseCombinations.GetProblemOfRelease();//THE-SWITCH: before anything is asked or written
			if(problemOfRelease!="") {
				ExitCode=ReleaseCombinations.EXIT_CODE;
				if(!isSilentUpdate) {
					MessageBox.Show(problemOfRelease,"Open PMS - Dental");//No translation: there is no connection yet.
				}
				Environment.Exit(ExitCode);
				return;
			}
			if(!isSilentUpdate) {
				StartWorkstation();//READS-L5: before anybody signs in
			}
			FormSplash formSplash=new FormSplash();
			//Today's start: the connection, the plug-ins, the preferences with the version checks, and what happens when the connection is lost. False: the program ends.
			bool ConnectToDatabase() {
				ChooseDatabaseInfo chooseDatabaseInfo=new ChooseDatabaseInfo();
				try {
					chooseDatabaseInfo=ChooseDatabaseInfo.GetChooseDatabaseInfoFromConfig(webServiceUri,webServiceIsEcw,odUser,serverName,databaseName
						,mySqlUser,mySqlPassword,mySqlPassHash,noShow,odPassword,useDynamicMode,odPassHash);
				}
				catch(ODException ode) {
					if(isSilentUpdate) {
						//Technically the only way GetChooseDatabaseInfoFromConfig() can throw an exception when silent updating is if DatabaseName wasn't set.
						ExitCode=104;//Required command line arguments have not been set for silent updating
					}
					else {
						MessageBox.Show(ode.Message);
					}
					Environment.Exit(ExitCode);
					return false;
				}
				//Choose Database is for local testing and debugging only (owner decision Q6 of 2026-11-02). A Release build connects with this computer's
				//settings, which only the connection settings tool writes, and names the problem when it cannot.
				bool canChooseDatabase=ODBuild.IsDebug();
				if(chooseDatabaseInfo.ConfigProblem!="") {
					if(isSilentUpdate) {
						ExitCode=106;//Connection to specified database has failed
						Environment.Exit(ExitCode);
						return false;
					}
					MessageBox.Show(chooseDatabaseInfo.ConfigProblem,"Open PMS - Dental");//No translation: there is no database connection yet.
					if(!canChooseDatabase) {
						Environment.Exit(ExitCode);
						return false;
					}
					chooseDatabaseInfo.NoShow=YN.No;//Debug: correct the settings in Choose Database.
				}
				if(!canChooseDatabase) {
					chooseDatabaseInfo.NoShow=YN.Yes;
				}
				//Hook up MT connection lost event. Nothing prior to this point fires LostConnection events.
				MiddleTierConnectionEvent.Fired+=MiddleTierConnection_ConnectionLost;
				RemotingClient.HasAutomaticConnectionLostRetry=true;
				ChooseDatabaseInfo chooseDatabaseInfo2=null;
				while(true) {//Most users will loop through once.  If user tries to connect to a db with replication failure, they will loop through again.
					using FormChooseDatabase formChooseDatabase=new FormChooseDatabase(chooseDatabaseInfo);
					if(chooseDatabaseInfo.NoShow==YN.Yes) {
						try {
							Logger.LogToPath("CentralConnections.TryToConnect",LogPath.Startup,LogPhase.Start);
							CentralConnections.TryToConnect(chooseDatabaseInfo.CentralConnectionCur,chooseDatabaseInfo.DatabaseType,
								chooseDatabaseInfo.ConnectionString,noShowOnStartup: (chooseDatabaseInfo.NoShow==YN.Yes),chooseDatabaseInfo.ListAdminCompNames,
								isCommandLineArgs: (CommandLineArgs_.ArrayCommandLineArgs.Length!=0),useDynamicMode: chooseDatabaseInfo.UseDynamicMode);
							Logger.LogToPath("CentralConnections.TryToConnect",LogPath.Startup,LogPhase.End);
						}
						catch(Exception ex) {
							if(isSilentUpdate) {
								ExitCode=106;//Connection to specified database has failed
								Environment.Exit(ExitCode);
								return false;
							}
							if(!canChooseDatabase) {
								MessageBox.Show(GetConnectionFailedMessage(chooseDatabaseInfo,ex),"Open PMS - Dental");
								Environment.Exit(ExitCode);
								return false;
							}
							if(ex is DbConnectionRefusedException) {
								MessageBox.Show(ex.Message,"Open PMS - Dental");//Debug: say why before Choose Database opens.
							}
							//The current connection settings are invalid so simply show the choose database window for the user to correct them.
							formChooseDatabase.ShowDialog();
							if(formChooseDatabase.DialogResult==DialogResult.Cancel) {
								Environment.Exit(ExitCode);
								return false;
							}
							chooseDatabaseInfo2=formChooseDatabase.ChooseDatabaseInfo_;
						}
					}
					else {
						formChooseDatabase.ShowDialog();
						if(formChooseDatabase.DialogResult==DialogResult.Cancel) {
							Environment.Exit(ExitCode);
							return false;
						}
						chooseDatabaseInfo2=formChooseDatabase.ChooseDatabaseInfo_;
					}
					Cursor=Cursors.WaitCursor;
					try {
						Logger.LogToPath("Plugins.LoadAllPlugins",LogPath.Startup,LogPhase.Start);
						PluginLoader.LoadAllPlugins(this);//moved up from near RefreshLocalData(invalidTypes). New position might cause problems.
					}
					catch(Exception e){
						//Do nothing since this will likely only fail if a column is added to the program table, 
						//due to this method getting called before the update script.  If the plugins do not load, then the simple solution is to restart OD.
						Logger.LogToPath("Plugins.LoadAllPlugins failed: "+e.Message,LogPath.Startup,LogPhase.Unspecified);
					}
					finally {
						Logger.LogToPath("Plugins.LoadAllPlugins",LogPath.Startup,LogPhase.End);
					}
					if(CommandLineArgs_.ArrayCommandLineArgs.Length==0) {//eCW doesn't load splash screen
						formSplash.Show(this);
					}
					//If there is no model and they are trying to run dynamic mode via command line arguments, use the model from the 
					//command line args/config file for use in PrefL to launch the appropriate version.
					if(chooseDatabaseInfo2==null && chooseDatabaseInfo.NoShow==YN.Yes && chooseDatabaseInfo.UseDynamicMode) {
						chooseDatabaseInfo2=chooseDatabaseInfo;
					}
					if(!PrefsStartup(isSilentUpdate,chooseDatabaseInfo2,isIndexCheckLater:true)) {//In Release, refreshes the Pref cache if conversion successful.
						Cursor=Cursors.Default;
						formSplash.Close();
						if(ExitCode==0) {
							//PrefsStartup failed and ExitCode is still 0 which means an unexpected error must have occurred.
							//Set the exit code to 999 which will represent an Unknown Error
							ExitCode=999;
						}
						Environment.Exit(ExitCode);
						return false;
					}
					if(isSilentUpdate) {
						//The db was successfully updated so there is nothing else that needs to be done after this point.
						Application.Exit();//Exits with ExitCode=0
						return false;
					}
					if(ReplicationServers.GetServerId()!=0 && ReplicationServers.GetServerId()==PrefC.GetLong(PrefName.ReplicationFailureAtServer_id)) {
						MsgBox.Show(this,"This database is temporarily unavailable.  Please connect instead to your alternate database at the other location.");
						if(!canChooseDatabase) {
							//Release has no Choose Database to pick the alternate database in: the connection settings tool changes it.
							formSplash.Close();
							Environment.Exit(ExitCode);
							return false;
						}
						chooseDatabaseInfo.NoShow=YN.No;//This ensures they will get a choose db window next time through the loop.
						ReplicationServers.SetServerId(-1);
						formSplash.Close();
						formSplash=new FormSplash();//force the splash screen to show again.
						continue;
					}
					break;
				}
				if(Programs.UsingEcwTightOrFullMode()) {
					formSplash.Close();
				}
				//Setting the time that we want to wait when the database connection has been lost.
				//We don't want a LostConnection event to fire when updating because of Silent Updating which would fail due to window pop-ups from this event.
				//When the event is triggered a "connection lost" window will display allowing the user to attempt reconnecting to the database
				//and then resume what they were doing.  The purpose of this is to prevent UE's from happening with poor connections or temporary outages.
				DataConnection.ConnectionRetryTimeoutSeconds=(int)TimeSpan.FromHours(4).TotalSeconds;
				DataConnectionEvent.Fired+=DataConnection_ConnectionLost;//Hook up the connection lost event. Nothing prior to this point will have LostConnection events fired.
				DataConnection.DoThrowOnAutoRetryTimeout=false;//Depend on the Connection Lost window after the timeout has been reached.
				DataConnection.CrashedTableTimeoutSeconds=TimeSpan.FromMinutes(1).TotalSeconds;
				DataConnection.DataReaderNullTimeoutSeconds=TimeSpan.FromMinutes(1).TotalSeconds;
				CrashedTableEvent.Fired+=CrashedTable_Detected;
				DataReaderNullEvent.Fired+=DataReaderNull_Detected;
				ODEvent.Fired+=DataConnection_CredentialsFailedAfterLogin;
				ODEvent.IsCredentialsFailedAfterLogin_EventSubscribed=true;
				return true;
			}
			bool isWithoutDatabase=!isSilentUpdate && StartWithoutDatabase.IsOn;//RD-9
			if(isWithoutDatabase ? !PrepareWithoutDatabase(formSplash) : !ConnectToDatabase()) {
				return;
			}
			//READS-L5: the OpenPMS API gives its lists to somebody who is signed in, so what is made from them comes after the sign-in then.
			bool isListsAfterSignIn=OpenPmsDentalBusiness.Api.ApiLists.IsOn();
			if(!isListsAfterSignIn) {
				MakeFromLists(isListsRead:false);
			}
			//Spawn a thread so that attempting to start services on this computer does not hinder the loading time of Open Dental.
			//This is placed before login on pupose so it will run even when the user does not login properly.
			BeginODServiceStarterThread();
			formSplash.Close();
			//We are about to start signal processing high priority signals for the first time so set the initial refresh timestamp.
			//Low priority signal processing doesn't start until a user logs in.
			if(!isWithoutDatabase) {//else the event stream brings them
				Signalods.DateTHighPrioritySignalLastRefreshed=MiscData.GetNowDateTime();
			}
			if(!isListsAfterSignIn) {
				StartTimerSignals();
			}
			Logger.LogToPath("LogOnOpenDentalUser",LogPath.Startup,LogPhase.Start);
			LogOnOpenDentalUser(odUser,odPassword,domainUser);
			Logger.LogToPath("LogOnOpenDentalUser",LogPath.Startup,LogPhase.End);
			//At this point a user has successfully logged in.  Flag the userod cache as safe to cache data.
			Userods.SetIsCacheAllowed(true);
			if(isListsAfterSignIn) {
				if(!Security.IsUserLoggedIn) {
					return;//Cancelled: the program is closing.
				}
				StartApiStreamSoon();
				if(!WaitForListsOfUser() || !CheckPracticeWithLists()) {
					return;
				}
				MakeFromLists(isListsRead:true);
				StartTimerSignals();
				FetchPlugInsSoon();
			}
			if(Security.IsAuthorized(EnumPermType.UpdateInstall,true)) {
				PrefL.PublishAfterSignIn();
			}
			//If clinics are enabled, we will set the public ClinicNum variable
			//If the user is restricted to a clinic(s), and the computerpref clinic is not one of the user's restricted clinics, the user's clinic will be selected
			//If the user is not restricted, or if the user is restricted but has access to the computerpref clinic, the computerpref clinic will be selected
			//The ClinicNum will determine which view is loaded, either from the computerpref table or from the userodapptview table
			if(PrefC.HasClinicsEnabled && Security.CurUser!=null) {//If block must be run before StartCacheFillForFees() so correct clinic filtration occurs.
				if(clinicNumCLA!=""){
					Clinics.LoadClinicNumForUser(clinicNumCLA);
				}
				else{
					Clinics.LoadClinicNumForUser();
				}
				RefreshMenuClinics();
			}
			BeginODDashboardStarterThread();
			if(!isListsAfterSignIn) {//else MakeFromLists did, with the user there already (CLICKS)
				Logger.LogToPath("FillSignalButtons",LogPath.Startup,LogPhase.Unspecified);
				FillSignalButtons();
			}
			bool hasConnected=true;
			string storageErrMsg="";
			OpenPmsDentalBusiness.Api.ImagesArea.PracticeStoreState practiceStoreState=PrefC.AtoZfolderUsed==DataStorageType.InDatabase
				? OpenPmsDentalBusiness.Api.ImagesArea.PracticeStoreState.NotServed : OpenPmsDentalBusiness.Api.ImagesArea.PracticeStore.GetState();
			if(practiceStoreState!=OpenPmsDentalBusiness.Api.ImagesArea.PracticeStoreState.NotServed) {//READS-FILES: this computer needs neither the folder nor the cloud store
				storageErrMsg=OpenPmsDentalBusiness.Api.ImagesArea.PracticeStore.GetMessageAtStart(practiceStoreState);
				hasConnected=storageErrMsg=="";
				if(PrefC.AtoZfolderUsed==DataStorageType.SftpAtoZ) {
					OpenPmsDentalStorage.Sftp.Download.CleanupStashes(false);//as below: files of patients that an earlier run left on this computer
				}
			}
			else if(PrefC.AtoZfolderUsed==DataStorageType.LocalAtoZ) {
				Logger.LogToPath("GetPreferredAtoZpath",LogPath.Startup,LogPhase.Unspecified);
				string prefImagePath=ImageStore.GetPreferredAtoZpath();
				if(prefImagePath==null || !Directory.Exists(prefImagePath)) {//AtoZ folder not found
																																		 //Cache.Refresh(InvalidType.Security);
					using FormPath formPath=new FormPath();
					formPath.IsStartingUp=true;
					formPath.ShowDialog();
					if(formPath.DialogResult!=DialogResult.OK) {
						MsgBox.Show(this,"Invalid A to Z path.  Closing program.");
						Application.Exit();
					}
				}
			}
			else if(PrefC.AtoZfolderUsed==DataStorageType.DropboxAtoZ) {
				hasConnected=VendorDirect.DropboxStartupCheck.Run(out storageErrMsg);
			}
			else if(PrefC.AtoZfolderUsed==DataStorageType.SftpAtoZ) {
				storageErrMsg="The SFTP data path for your A to Z Images Folder is not available and this may cause functionality issues or slowness " +
					"as long as it is not available.";
				Program program=Programs.GetCur(ProgramName.SFTP);
				if(program==null) {//Should never happen.
					hasConnected=false;//If an error occurs, DataStorageType does not connect
				}
				List<ProgramProperty> listProgramProperties=ProgramProperties.GetForProgram(program.ProgramNum);
				ProgramProperty programPropertyPath=listProgramProperties.Find(x => x.PropertyDesc==ODSftp.PropertyDescs.AtoZPath);
				ProgramProperty programPropertyHost=listProgramProperties.Find(x => x.PropertyDesc==ODSftp.PropertyDescs.SftpHostname);
				ProgramProperty programPropertyUsername=listProgramProperties.Find(x => x.PropertyDesc==ODSftp.PropertyDescs.UserName);
				ProgramProperty programPropertyPassword=listProgramProperties.Find(x => x.PropertyDesc==ODSftp.PropertyDescs.Password);
				if(programPropertyPath==null || programPropertyHost==null || programPropertyUsername==null || programPropertyPassword==null
					|| !programPropertyPassword.IsValueTold())//READS-SETUP: the files go through the server then, so this computer can't reach them by itself
				{
					hasConnected=false;//If an error occurs, DataStorageType does not connect
				}
				else {
					string decryptedPassword;
					Secrets.DecryptSftp(programPropertyPassword.PropertyValue,out decryptedPassword); //Password is encrypted when stored, so	we have to decrypt it in order to get the plaintext.
					try {
						hasConnected=OpenPmsDentalStorage.Sftp.FileExists(programPropertyHost.PropertyValue,programPropertyUsername.PropertyValue,decryptedPassword,
							SshHostKeys.Store,ODFileUtils.CombinePaths(programPropertyPath.PropertyValue,"A",'/'),doThrowHostKeyRefusal:true);
					}
					catch(Exception ex) {
						hasConnected=false;//If an error occurs, DataStorageType does not connect
						string refusalMessage=OpenPmsDentalStorage.SshHostKeyCheck.GetRefusalMessage(ex);
						if(refusalMessage!=null) {
							storageErrMsg=refusalMessage;//The server's host key is not the stored one: say so, with both keys.
						}
					}
				}
				OpenPmsDentalStorage.Sftp.Download.CleanupStashes(false);//Cleanup stashes which are no longer in use. No need to cleanup stash for current instance yet.
			}
			if(!hasConnected) {//It does not successfully connect to Dropbox or Sftp, showing an error message.
				MsgBox.Show(storageErrMsg);
			}
			IsTreatPlanSortByTooth=PrefC.GetBool(PrefName.TreatPlanSortByTooth); //not a great place for this, but we don't have a better alternative.
			if(userControlTasks1.Visible) {
				Logger.LogToPath("userControlTasks1.InitializeOnStartup",LogPath.Startup,LogPhase.Unspecified);
				userControlTasks1.InitializeOnStartup();
			}
			moduleBar.SelectedIndex=Security.GetModule(0);//for eCW, this fails silently.
			Logger.LogToPath("Programs.UsingEcwTightOrFullMode",LogPath.Startup,LogPhase.Unspecified);
			if(Programs.UsingEcwTightOrFullMode()
				|| (HL7Defs.IsExistingHL7Enabled() && !HL7Defs.GetOneDeepEnabled().ShowAppts)) {
				moduleBar.SelectedModule=EnumModuleType.Chart;
				LayoutControls();
			}
			moduleBar.Invalidate();
			Logger.LogToPath("LayoutToolBar",LogPath.Startup,LogPhase.Unspecified);
			LayoutToolBar();
			Logger.LogToPath("RefreshMenuReports",LogPath.Startup,LogPhase.Unspecified);
			RefreshMenuReports();
			RefreshMenuFrontDesk();
			Cursor=Cursors.Default;
			if(moduleBar.SelectedModule==EnumModuleType.None) {
				MsgBox.Show(this,"You do not have permission to use any modules.");
			}
			Logger.LogToPath("Bridges",LogPath.Startup,LogPhase.Unspecified);
			Bridges.Trojan.StartupCheck();
			Bridges.ICat.StartFileWatcher();
			Bridges.TigerView.StartFileWatcher();
			_menuItemXChargeReconcile.Available=false;
			//Setup > eForms is available in Release builds too (Open Dental 24.4). eForms are filled on a workstation in the office.
			TurnOffHqSupplementalBackups();
			Logger.LogToPath("BackupReminder",LogPath.Startup,LogPhase.Unspecified);
			//Users can have strange values in their preference table which can cause unhandled exceptions when the parsed date is manipulated.
			//Manipulate DateTime.Today instead since it should always yield a reasonable DateTime for manipulation.
			bool isBackupReminderNeeded=PrefC.GetDate(PrefName.BackupReminderLastDateRun) < DateTime.Today.AddMonths(-1);//Remind users every month.
			if(!ODBuild.IsTrial() && isBackupReminderNeeded) {
				FrmBackupReminder frmBackupReminder=new FrmBackupReminder();
				frmBackupReminder.ShowDialog();
				if(frmBackupReminder.IsDialogOK) {
					if(!OpenPmsDentalBusiness.Api.PreferencesArea.PreferenceSave.KeepUntilSignIn(PrefName.BackupReminderLastDateRun,POut.DateT(DateTime.Today,false))) {//MA-ROUTE-PREFS
						Prefs.UpdateDateT(PrefName.BackupReminderLastDateRun,DateTime.Today);
					}
				}
				else {
					Application.Exit();
					return;
				}
			}
			Logger.LogToPath("FillPatientButton",LogPath.Startup,LogPhase.Unspecified);
			FillPatientButton(null);
			ProcessCommandLine();
			ODException.SwallowAnyException(() => {
				Logger.LogToPath("UpdateHeartBeat",LogPath.Startup,LogPhase.Unspecified);
				if(_workstationHeartbeat==null) {//READS-L5: else sent since the program's start
					Computers.UpdateHeartBeat(ODEnvironment.MachineName,true);
				}
			});
			Text=PatientL.GetMainTitle(Patients.GetPat(PatNumCur),Clinics.ClinicNum);
			Security.DateTimeLastActivity=DateTime.Now;
			//Certificate stores for emails need to be created on all computers since any of the computers are able to potentially send encrypted email.
			//If this fails, prrobably a permission issue creating the stores. Nothing we can do except explain in the manual.
			ODException.SwallowAnyException(() => {
				Logger.LogToPath("CreateCertificateStoresIfNeeded",LogPath.Startup,LogPhase.Unspecified);
				EmailMessages.CreateCertificateStoresIfNeeded();
			});
			Patient patient=Patients.GetPat(PatNumCur);
			if(patient!=null && (_strCmdLineShow=="popup" || _strCmdLineShow=="popups") && moduleBar.SelectedModule!=EnumModuleType.None) {
				using FormPopupsForFam formPopupsForFam=new FormPopupsForFam(_listPopupEvents);
				formPopupsForFam.PatientCur=patient;
				formPopupsForFam.ShowDialog();
			}
			bool isApptModuleSelected=false;
			if(moduleBar.SelectedModule==EnumModuleType.Appointments) {
				isApptModuleSelected=true;
			}
			if(PatNumCur!=0 && _strCmdLineShow=="apptsforpatient" && isApptModuleSelected) {
				controlAppt.DisplayOtherDlg(false);
			}
			if(_strCmdLineShow=="searchpatient") {
				FrmPatientSelect frmPatientSelect=new FrmPatientSelect();
				frmPatientSelect.CanAddPatients=true;
				frmPatientSelect.ShowDialog();
				if(frmPatientSelect.IsDialogOK) {
					PatNumCur=frmPatientSelect.PatNumSelected;
					patient=Patients.GetPat(PatNumCur);
					if(controlChart.Visible) {
						controlChart.ModuleSelectedErx(PatNumCur);
					}
					else {
						RefreshCurrentModule();
					}
					FillPatientButton(patient);
				}
			}
			_menuItemDefaultCCProcs.Available=false;
			Logger.LogToPath("LanguageAndRegion",LogPath.Startup,LogPhase.Unspecified);
			if(PrefC.GetString(PrefName.LanguageAndRegion)!=CultureInfo.CurrentCulture.Name && !ComputerPrefs.LocalComputer.NoShowLanguage) {
				StringBuilder stringBuilder=new StringBuilder();
				stringBuilder.AppendLine(Lans.g(this,"Warning, having mismatched language settings between the workstation and server may cause the program to behave in unexpected ways"));
				stringBuilder.AppendLine(Lans.g(this,"Database setting: ")+ PrefC.GetString(PrefName.LanguageAndRegion)??"");
				stringBuilder.AppendLine(Lans.g(this,"Computer setting: ")+CultureInfo.CurrentCulture.Name);
				stringBuilder.AppendLine(Lans.g(this,"Would you like to view the language and region setup window?"));
				if(MessageBox.Show(stringBuilder.ToString(),"",MessageBoxButtons.YesNo)==DialogResult.Yes){
					using FormLanguageAndRegion formLanguageAndRegion=new FormLanguageAndRegion();
					formLanguageAndRegion.ShowDialog();
				}
			}
			Logger.LogToPath("CurrencyDecimalDigits",LogPath.Startup,LogPhase.Unspecified);
			if(CultureInfo.CurrentCulture.NumberFormat.CurrencyDecimalDigits != 2 //We want our users to have their currency decimal setting set to 2.
				&& !ComputerPrefs.LocalComputer.NoShowDecimal) {
				FrmDecimalSettings frmDecimalSettings=new FrmDecimalSettings();
				frmDecimalSettings.ShowDialog();
			}
			_menuItemReactivation.Available=PrefC.GetBool(PrefName.ShowFeatureReactivations);
			Logger.LogToPath("UpdateLocalComputerOS",LogPath.Startup,LogPhase.Unspecified);
			ComputerPrefs.UpdateLocalComputerOS();
			Tasks.NavTaskDelegate=S_TaskNumLoad;
			Logger.LogToPath("SignalLastRefreshed",LogPath.Startup,LogPhase.Unspecified);
			//We are about to start signal processing regular priority signals for the first time so set the initial refresh timestamp.
			//High priority signal processing was started earlier
			Signalods.DateTRegularPrioritySignalLastRefreshed=MiscData.GetNowDateTime();
			Signalods.DateTApptSignalLastRefreshed=Signalods.DateTRegularPrioritySignalLastRefreshed;
			SetTimersAndThreads(true);//Safe to start timers since this method call is on the main thread.
			ImagesWaitingL.TellAtSignIn(this);
			StartCrm();//CRM-1: whether the CRM is there for this user, decided on a background thread (sign-in never waits for the API)
			StartDictation();//SCRIBE-1c: the same for dictation
			_=CheckIndexesInBackground();
			BeginInvoke((Action)ModuleWindows_Restore);//FB-2c (5.8): the user's module windows open again
			Logger.LogToPath("MainBorderColors",LogPath.Startup,LogPhase.Unspecified);
			List<Def> listDefsMisColors=Defs.GetDefsForCategory(DefCat.MiscColors);
			SetBorderColor(DefCatMiscColors.MainBorder,listDefsMisColors[(int)DefCatMiscColors.MainBorder].ItemColor);
			SetBorderColor(DefCatMiscColors.MainBorderOutline,listDefsMisColors[(int)DefCatMiscColors.MainBorderOutline].ItemColor);
			SetBorderColor(DefCatMiscColors.MainBorderText,listDefsMisColors[(int)DefCatMiscColors.MainBorderText].ItemColor);
			Logger.LogToPath("LayoutManager",LogPath.Startup,LogPhase.Unspecified);
			LayoutManager.LayoutFormBoundsAndFonts(this);
			LayoutControls();
			if(CommandLineArgs_.ArrayCommandLineArgs.Contains("--runLoadSimulation")) {
				StartLoadSimulation();
			}
			//The Open Dental license agreement signature prompt (and the upload of the signature to Open Dental HQ) has been removed.
			//Open Dental's local REST API (an HttpListener on port 30222, served by the proprietary ODApi.dll) has been removed.
			Plugins.HookAddCode(this,"FormOpenDental.Load_end");
		}

		protected override void OnResize(EventArgs e){
			//FormOpenDental_Resize wouldn't work because base needs to come first
			//Also, don't forget that this is not the only code that runs on resize.  See FormODBase.OnResize.
			base.OnResize(e);
			LayoutControls();
			if(Plugins.PluginsAreLoaded) {
				Plugins.HookAddCode(this,"FormOpenDental.FormOpenDental_Resize_end");
			}
		}

		protected override void OnResizeEnd(EventArgs e){
			//This does not fire for a normal resize.
			base.OnResizeEnd(e);
			//todo: Need to differentiate between normal resizing handled by LayoutManager
			//vs layouts required by dpi change, startup, module change, etc.
			//Also, we have to be more careful about laying out visible module and also layout out newly selected module.
			//Using "Update" isn't really the solution because that's a MS layout rather than a LayoutManager or manual layout.
			//This all works right now, but it's a little rough.
			LayoutControls();//for dpi change when dragging
			//FB-2c: a module window lays out its own module
			if(ModuleWindows_IsShownInMain(controlAppt)){
				controlAppt.LayoutControls();
			}
			if(ModuleWindows_IsShownInMain(controlFamily)){
				controlFamily.Update();
			}
			if(controlFamilyEcw.Visible) {
				controlFamilyEcw.Update();
			}
			if(ModuleWindows_IsShownInMain(controlAccount)){
				controlAccount.LayoutPanelsAndRefreshMainGrids();
			}
			if(ModuleWindows_IsShownInMain(controlTreat)){
				controlTreat.Update();
			}
			if(ModuleWindows_IsShownInMain(controlChart)){
				controlChart.LayoutControls();
			}
			if(controlImages!=null && ModuleWindows_IsShownInMain(controlImages)){
				controlImages.LayoutControls();
			}
			if(ModuleWindows_IsShownInMain(controlManage)){
				controlManage.Update();
			}
			ModuleRight_Apply();//5.11: the right side shown, resized or hidden for the new width
		}

		/// <summary>Sends function key presses to the appointment module and chart module</summary>
		private void FormOpenDental_KeyDown(object sender, System.Windows.Forms.KeyEventArgs e) {
			//This suppresses the base windows functionality for giving focus to the main menu on F10. See Job 8289
			if(e.KeyCode==Keys.F10) {
				e.SuppressKeyPress=true;
			}
			//FB-2c: a module in its own window gets its keys from its window (ModuleWindows_KeyDown)
			if(ModuleWindows_IsShownInMain(controlAppt) && e.KeyCode>=Keys.F1 && e.KeyCode<=Keys.F12){
				controlAppt.FunctionKeyPress(e.KeyCode);
				return;
			}
			if(ModuleWindows_IsShownInMain(controlChart) && e.KeyCode>=Keys.F1 && e.KeyCode<=Keys.F12) {
				controlChart.FunctionKeyPressContrChart(e.KeyCode);
				return;
			}
			//Ctrl-Alt-R is supposed to show referral window, but it doesn't work on some computers.
			//so we're also going to use Ctrl-X to show the referral window.
			if(PatNumCur!=0
				&& (e.Modifiers==(Keys.Alt|Keys.Control) && e.KeyCode==Keys.R)
					|| (e.Modifiers==Keys.Control && e.KeyCode==Keys.X))
			{
				FrmReferralsPatient frmReferralsPatient=new FrmReferralsPatient();
				frmReferralsPatient.PatNum=PatNumCur;
				frmReferralsPatient.ShowDialog();
			}
			if(controlImages!=null) {//ensure field is present and not null before triggering key down
				if(ModuleWindows_IsShownInMain(controlImages)) {
					controlImages.ControlImages_KeyDown(e.KeyCode);//for video capture trigger
				}
			}
			if(e.Modifiers==Keys.Control && e.KeyCode==Keys.P) {
				toolButPatient_Click();
			}
			Plugins.HookAddCode(this,"FormOpenDental_KeyDown_end",e);
		}
		#endregion Methods - Event Handlers - Form

		#region Methods - Event Handlers - Misc
		private void ControlChart_ImageClick(object sender, EventArgsImageClick e){
			if(controlImages!=null){
				controlImages.LaunchFloaterFromChart(e.PatNum,e.DocNum,e.MountNum,controlChart.Pd?.Patient);
			}
		}

		private void toolButPatient_Click() {
			string textClip="";
			// Grab curent patient and save it so we can compare it to our search from clipboard
			long prevPatNum=PatNumCur;
			try {
				textClip=System.Windows.Clipboard.GetText().Trim().ToLower();
			}
			catch {
				//do nothing
			}
			if(Regex.IsMatch(textClip,@"^patnum:\d+$")) { //very restrictive specific match for "PatNum:##"
				long patNum=PIn.Long(textClip.Substring(7));
				if(patNum!=prevPatNum) { // if not same then we are doing a fresh search and should just look for the patnum
					if (TrySetPatient(patNum)) { //don't show the patient select form and just load the patient we found
						return;
					}
				}
			}
			// if the patnum was the same as last time then we have already tried this search once, so show FrmPatientSelect
			FrmPatientSelect frmPatientSelect = new FrmPatientSelect();
			frmPatientSelect.CanAddPatients=true;
			frmPatientSelect.ShowDialog(); //if there is no match, open the form as it normally would
			if(!frmPatientSelect.IsDialogOK) {
				return;
			}
			if(!OpenPmsDentalBusiness.Api.PatientsArea.PatientRows.IsOn()) {
				TrySetPatient(frmPatientSelect.PatNumSelected);
			}
			else if(frmPatientSelect.PatNumSelected!=0 && PatientWindows_TryLeave(frmPatientSelect.PatNumSelected)) {//CLICKS
				SetPatientOfList(frmPatientSelect.PatNumSelected);
				Plugins.HookAddCode(this,"FormOpenDental.OnPatient_Click_end"); //historical name
			}
		}

		private bool TrySetPatient(long patNum) {
			// we know the patnum passed in isn't a duplicate search,
			// but now we need to validate that we actually have that patnum in the db
			Patient patient=Patients.GetPat(patNum);
			if (patient==null || patient.PatNum==0) { //if not valid
				return false;
			}
			if(!PatientWindows_TryLeave(patNum)) {//FB-2d: Cancel in a window's question keeps this patient.
				return true;
			}
			// if we found a valid patnum/patient, set all the variables up and load it as normal
			PatNumCur=patNum;
			if(controlChart.Visible) {
				userControlTasks1.RefreshPatTicketsIfNeeded();//This is a special case. Normally it's called in RefreshCurrentModule
				controlChart.ModuleSelectedErx(patNum);
			}
			else {
				RefreshCurrentModule();
			}
			FillPatientButton(patient); // this doesn't care if it gets passed null
			Plugins.HookAddCode(this,"FormOpenDental.OnPatient_Click_end"); //historical name
			return true;
		}

		#endregion Methods - Event Handlers - Misc

		#region Methods - Private
		private void LockODForMountAcquire(bool isEnabled){
			//We compare using names for WPF compatibility.
			//FormOpenDental is included in the following list since it's not modal.
			List<Form> listForms=Application.OpenForms.Cast<Form>().Where(f=>!f.Modal && f.Name != typeof(FormImageFloat).Name).ToList();
			controlImages.Enabled=isEnabled;
			for(int i=0;i<listForms.Count();i++){
				listForms[i].Enabled=isEnabled;
			}
		}


		///<summary></summary>
		private void ProcessCommandLine() {
			//if(!Programs.UsingEcwTight() && args.Length==0){
			if(!Programs.UsingEcwTightOrFullMode() && CommandLineArgs_.ArrayCommandLineArgs.Length==0){//May have to modify to accept from other sw.
				SetModuleSelected();
				return;
			}
			/*string descript="";
			for(int i=0;i<args.Length;i++) {
				if(i>0) {
					descript+="\r\n";
				}
				descript+=args[i];
			}
			MessageBox.Show(descript);*/
			/*
			PatNum (the integer primary key)
			ChartNumber (alphanumeric)
			SSN (exactly nine digits. If required, we can gracefully handle dashes, but that is not yet implemented)
			UserName
			Password*/
			long patNum=0;
			if(!CommandLineArgs_.PatNum.IsNullOrEmpty()) {
				try {
					patNum=Convert.ToInt64(CommandLineArgs_.PatNum);
				}
				catch { }
			}
			string chartNumber=CommandLineArgs_.ChartNumber??"";
			string ssn=CommandLineArgs_.SSN??"";
			string userName=CommandLineArgs_.UserName??"";
			string passHash=CommandLineArgs_.PassHash??"";
			string aptNum=CommandLineArgs_.AptNum??"";
			string ecwConfigPath=CommandLineArgs_.EcwConfigPath??"";
			long userId=0;
			if(!CommandLineArgs_.UserId.IsNullOrEmpty()) {
				try {
					userId=Convert.ToInt64(CommandLineArgs_.UserId);
				}
				catch { }
			}
			string jSessionId=CommandLineArgs_.JSESSIONID??"";
			string jSessionIdSSO=CommandLineArgs_.JSESSIONIDSSO??"";
			string lbSessionId=CommandLineArgs_.LBSESSIONID??"";
			Dictionary<string,EnumModuleType> dictionaryModuleTypes=new Dictionary<string,EnumModuleType>();
			dictionaryModuleTypes.Add("appt",EnumModuleType.Appointments);
			dictionaryModuleTypes.Add("family",EnumModuleType.Family);
			dictionaryModuleTypes.Add("account",EnumModuleType.Account);
			dictionaryModuleTypes.Add("txplan",EnumModuleType.TreatPlan);
			dictionaryModuleTypes.Add("treatplan",EnumModuleType.TreatPlan);
			dictionaryModuleTypes.Add("chart",EnumModuleType.Chart);
			dictionaryModuleTypes.Add("images",EnumModuleType.Imaging);
			dictionaryModuleTypes.Add("manage",EnumModuleType.Manage);
			EnumModuleType moduleTypeStarting=EnumModuleType.None;
			if(!CommandLineArgs_.Module.IsNullOrEmpty() && dictionaryModuleTypes.ContainsKey(CommandLineArgs_.Module)) {
				moduleTypeStarting=dictionaryModuleTypes[CommandLineArgs_.Module];
			}
			_strCmdLineShow=CommandLineArgs_.Show??"";
			if(ProgramProperties.GetPropVal(Programs.GetProgramNum(ProgramName.eClinicalWorks),"IsLBSessionIdExcluded")=="1" //if check box in Program Links is checked
				&& lbSessionId=="" //if lbSessionId not previously set
				&& CommandLineArgs_.ArrayCommandLineArgs.Length > 0 //there is at least one argument passed in
				&& !CommandLineArgs_.ArrayCommandLineArgs[CommandLineArgs_.ArrayCommandLineArgs.Length-1].StartsWith("LBSESSIONID="))//if there is an argument that is the last argument that is not called "LBSESSIONID", then use that argument, including the "name=" part
			{
				//An example of this is command line includes LBSESSIONID= icookie=ECWAPP3ECFH. The space makes icookie a separate parameter. We want to set lbSessionId="icookie=ECWAPP3ECFH". 
				//We are not guaranteed that the parameter is always going to be named icookie, in fact it will be different on each load balancer depending on the setup of the LB.  
				//Therefore, we cannot look for parameter name, but Aislinn from eCW guaranteed that it would be the last parameter every time during our (Cameron and Aislinn's) conversation on 3/5/2014.
				//jsalmon - This is very much a hack but the customer is very large and needs this change ASAP.  Nathan has suggested that we create a ticket with eCW to complain about this and make them fix it.
				lbSessionId=CommandLineArgs_.ArrayCommandLineArgs[CommandLineArgs_.ArrayCommandLineArgs.Length-1].Trim('"');
			}
			#region eCW bridge
			Bridges.ECW.AptNum=PIn.Long(aptNum);
			Bridges.ECW.EcwConfigPath=ecwConfigPath;
			Bridges.ECW.UserId=userId;
			Bridges.ECW.JSessionId=jSessionId;
			Bridges.ECW.JSessionIdSSO=jSessionIdSSO;
			Bridges.ECW.LBSessionId=lbSessionId;
			#endregion
			#region UserName and PassHash
			//Only consider username and password here when not in Middle Tier mode.
			//If credentials were passed in the command line arguments for Middle Tier, they were already considered in the Choose Database window.
			//RD-9: nor without a database: LogOnWithoutDatabase had the name, and no user is made of it.
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientDirect && !StartWithoutDatabase.IsOn) {
				//Users are allowed to use eCW tight integration without command line.  They can manually launch Open Dental.
				//We always want to trigger login window for eCW tight, even if no username was passed in.
				if((Programs.UsingEcwTightOrFullMode() && Security.CurUser==null)
					//Or if a username was passed in and it's different from the current user
					|| (userName!="" && (Security.CurUser==null || Security.CurUser.UserName != userName)))
				{
					//Use the username and passhash that was passed in to determine which user to log in
					//log out------------------------------------
					ModuleWindows_PutBackAll();//FB-2c (5.10)
					_moduleTypeLast=moduleBar.SelectedModule;
					moduleBar.SelectedModule=EnumModuleType.None;
					moduleBar.Invalidate();
					UnselectActive();
					AllNeutral();
					Userod userod=Userods.GetUserByName(userName,true);
					if(userod==null) {
						if(Programs.UsingEcwTightOrFullMode() && userName!="") {
							if(userName!=userName.TrimEnd()) {
								MsgBox.Show(this,"User Name cannot end with white space.");
								return;
							}
							userod=new Userod();
							userod.UserName=userName;
							userod.SetPassword(Authentication.GenerateLoginDetailsMD5(passHash,true));
							//MA-ROUTE-SECURITY: stays the program's own until that bridge has a design: nobody is signed in yet.
							using IDisposable keptDirect=OpenPmsDentalBusiness.Api.SecurityArea.SecurityCalls.KeepDirect(OpenPmsDentalBusiness.Api.SecurityArea.SecurityDirect.EClinicalWorks);
							//This can fail if duplicate username because of capitalization differences.
							Userods.Insert(userod,new List<long> { PIn.Long(ProgramProperties.GetPropVal(ProgramName.eClinicalWorks,"DefaultUserGroup")) });
							DataValid.SetInvalid(InvalidType.Security);
						}
						else {//not using eCW in tight integration mode
							//So present logon screen
							ShowLogOn();
							if(Security.CurUser==null) {
								return;//Cancelled: the program is closing.
							}
							userod=Security.CurUser.Copy();
						}
					}
					//Can't use Userods.CheckPassword, because we only have the hashed password.
					if(passHash=="" || passHash!=userod.PasswordHash || !Programs.UsingEcwTightOrFullMode()) {//password not accepted, none passed in, or not using eCW
						//So present logon screen
						ShowLogOn();
						if(Security.CurUser==null) {
							return;//Cancelled: the program is closing.
						}
					}
					else {//password accepted and using eCW tight.
						//this part usually happens in the logon window
						Security.CurUser=userod.Copy();
						AccessLog.SignInOrOut(Lan.g(this,"User:")+" "+Security.CurUser.UserName+" "+Lan.g(this,"has logged on via command line."));
					}
					moduleBar.SelectedIndex=Security.GetModule(moduleBar.IndexOf(_moduleTypeLast));
					moduleBar.Invalidate();
					SetModuleSelected();
					Patient patient=Patients.GetPat(PatNumCur);//pat could be null
					Text=PatientL.GetMainTitle(patient,Clinics.ClinicNum);//handles pat==null by not displaying pat name in title bar
					if(userControlTasks1.Visible) {
						userControlTasks1.InitializeOnStartup();
					}
					if(moduleBar.SelectedModule==EnumModuleType.None) {
						MsgBox.Show(this,"You do not have permission to use any modules.");
					}
				}
			}
			#endregion
			#region Module
			if(moduleTypeStarting!=EnumModuleType.None && moduleBar.IndexOf(moduleTypeStarting)==Security.GetModule(moduleBar.IndexOf(moduleTypeStarting))) {
				UnselectActive();
				AllNeutral();//Sets all controls to false.  Needed to set the new module as selected.
				moduleBar.SelectedModule=moduleTypeStarting;
				moduleBar.Invalidate();
			}
			SetModuleSelected();
			#endregion
			#region PatNum
			if(patNum!=0) {
				Patient patient=Patients.GetPat(patNum);
				if(patient==null) {
					PatNumCur=0;
					RefreshCurrentModule();
					FillPatientButton(null);
				}
				else {
					PatNumCur=patNum;
					RefreshCurrentModule();
					FillPatientButton(patient);
				}
			}
			#endregion
			#region ChartNumber
			else if(chartNumber!="") {
				Patient patient=Patients.GetPatByChartNumber(chartNumber);
				if(patient==null) {
					//todo: decide action
					PatNumCur=0;
					RefreshCurrentModule();
					FillPatientButton(null);
				}
				else {
					PatNumCur=patient.PatNum;
					RefreshCurrentModule();
					FillPatientButton(patient);
				}
			}
			#endregion
			#region SSN
			else if(ssn!="") {
				Patient patient=Patients.GetPatBySSN(ssn);
				if(patient==null) {
					//todo: decide action
					PatNumCur=0;
					RefreshCurrentModule();
					FillPatientButton(null);
				}
				else {
					PatNumCur=patient.PatNum;
					RefreshCurrentModule();
					FillPatientButton(patient);
				}
			}
			#endregion
			else {
				FillPatientButton(null);
			}
		}

		///<summary>The part of the start that is made from the lists: the tool bars, the module bar, the menu and Imaging. isListsRead (READS-L5): they came with the sign-in; else they are read here, before it.</summary>
		private void MakeFromLists(bool isListsRead) {
			Logger.LogToPath("RefreshLocalData Prefs",LogPath.Startup,LogPhase.Unspecified);
			if(isListsRead) {
				RefreshLocalDataPostCleanup(InvalidType.Prefs);
			}
			else {
				RefreshLocalData(InvalidType.Prefs);
			}
			//SIGNAL-PURGE (owner, 2026-12-16): the weekly purge of old signals and messages (Signalods.ClearOldSignals) ran here; the OpenPMS
			//API's workflow job SignalPurge does it now, so no start-up waits for it.
			//We no longer do this shotgun approach because it can slow the loading time.
			//RefreshLocalData(InvalidType.AllLocal);
			List<InvalidType> listInvalidTypes=new List<InvalidType>();
			//invalidTypes.Add(InvalidType.Prefs);//Preferences were refreshed above.
			listInvalidTypes.Add(InvalidType.Defs);
			listInvalidTypes.Add(InvalidType.Providers);//obviously heavily used
			listInvalidTypes.Add(InvalidType.Programs);//already done above, but needs to be done explicitly to trigger the PostCleanup 
			listInvalidTypes.Add(InvalidType.ToolButsAndMounts);//so program buttons will show in all the toolbars
			if(Programs.UsingEcwTightMode()) {
				lightSignalGrid1.Visible=false;
			}
			else {
				listInvalidTypes.Add(InvalidType.SigMessages);//so when mouse moves over light buttons, it won't crash
			}
			Logger.LogToPath("RefreshLocalData invalidTypes",LogPath.Startup,LogPhase.Unspecified);
			if(isListsRead) {
				RefreshLocalDataPostCleanup(listInvalidTypes.ToArray());
			}
			else {
				RefreshLocalData(listInvalidTypes.ToArray());
			}
			if(!isListsRead || Programs.UsingEcwTightMode()) {//else RefreshLocalDataPostCleanup did, with the messages (CLICKS)
				Logger.LogToPath("FillSignalButtons",LogPath.Startup,LogPhase.Unspecified);
				FillSignalButtons();
			}
			controlManage.InitializeOnStartup();//so that when a signal is received, it can handle it.
			//Images module.  It is created here, after the preferences have loaded, rather than in the constructor with the other modules.
			Logger.LogToPath("ControlImagesJ Init",LogPath.Startup,LogPhase.Start);
			controlImages=new ControlImages() { Visible=false };
			controlImages.Dock=DockStyle.Fill;
			controlImages.EventKeyDown+=(sender,e)=>FormOpenDental_KeyDown(sender,e);
			//controlImagesJ.Font=LayoutManager.ScaleFontODZoom(Font);//no
			//controlImagesJ and all children are still at 96 dpi, so we need to add them unscaled.
			//Finally, toward the end of this method, LayoutFormBoundsAndFonts gets run to actually make the fonts bigger.
			LayoutManager.AddUnscaled(controlImages,splitContainer.Panel1);
			Logger.LogToPath("ControlImagesJ Init",LogPath.Startup,LogPhase.End);
			//Lan.Refresh();//automatically skips if current culture is en-US
			//LanguageForeigns.Refresh(CultureInfo.CurrentCulture);//automatically skips if current culture is en-US			
			moduleBar.RefreshButtons();
			Lan.C("MainMenu",menuMain);
			if(CultureInfo.CurrentCulture.Name=="en-US") {
				_menuItemTranslation.Available=false;
			}
			if(Environment.OSVersion.Platform==PlatformID.Unix) {//Create A to Z unsupported on Unix for now.
				_menuItemCreateAtoZ.Available=false;
			}
			if(!PrefC.GetBool(PrefName.ProcLockingIsAllowed)) {
				_menuItemProcLockTool.Available=false;
			}
			//If in testing mode, show the testing mode overrides editor
			_menuItemEditTestModeOverrides.Available=Introspection.IsTestingMode;
			//If on a Middle Tier client, show the Payload Monitor
			_menuItemPayloadMonitor.Available=(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT);
			//Query Monitor does not capture queries from a Middle Tier client, only show Query Monitor menu item when directly connected to the database.
			_menuItemQueryMonitor.Available=(RemotingClient.MiddleTierRole==MiddleTierRole.ClientDirect) && FormUserQuery.AreQueriesOffered();
		}

		private void StartTimerSignals() {
			if(PrefC.GetInt(PrefName.ProcessSigsIntervalInSecs)>0){
				///If interval is set to 0 it will throw an exception.
				timerSignals.Interval=PrefC.GetInt(PrefName.ProcessSigsIntervalInSecs)*1000;
				timerSignals.Start();
			}
		}

		private bool PrefsStartup() {
			//Default usePreviousVersions to false as this is only called after Open Dental is already fully functional. No versions will have changed
			//by the time this is called.
			return PrefsStartup(false,null);
		}

		///<summary>Returns false if it can't complete a conversion, find datapath, or validate registration key. A silent update will have no UI elements appear. model stores all the info used within the choose database window. Stores all information entered within the window. isIndexCheckLater: at the program's start; the check for switched off indexes may wait until the program shows
		///(CheckIndexesInBackground), and _isIndexCheckDue says so.</summary>
		private bool PrefsStartup(bool isSilentUpdate,ChooseDatabaseInfo chooseDatabaseInfo,bool isIndexCheckLater=false){
			try {
				Cache.Refresh(InvalidType.Prefs);
			}
			catch(Exception ex) {
				if(isSilentUpdate) {
					ExitCode=100;//Database could not be accessed for cache refresh
					Environment.Exit(ExitCode);
					return false;
				}
				MessageBox.Show(ex.Message);
				return false;//shuts program down.
			}
			bool doVersionsMatch=CheckProgramVersionsReportandReadOnly(isSilentUpdate);
			if(!doVersionsMatch) {
				return false;
			}
			//Fork version guard (backlog Risk R1). Runs before anything writes to the database (index re-enabling, the MySQL version backup and
			//repair, any conversion), in Debug builds too. It only reads the version preferences and fork markers.
			//READS-L5: the OpenPMS API may have said it all already: then the database is not asked, and there is nothing to convert, to pull or to publish.
			bool isGatePassed=!isSilentUpdate && IsProgramGatePassed();
			ForkDbState forkDbState=isGatePassed ? null : ForkVersions.ReadState();
			if(!isGatePassed && !PrefL.CheckForkVersionGuard(this,isSilentUpdate,forkDbState)) {
				if(isSilentUpdate) {
					Environment.Exit(ExitCode);
				}
				return false;
			}
			//Check to see if this is a backup that needs it's indexes re-enabled. The question opens every table: half a second after the server started. So the start
			//asks it in the background (SPEED step 2, row 8), except before an update of the database, whose steps should find the indexes working.
			_isIndexCheckDue=isIndexCheckLater && !isSilentUpdate && (isGatePassed || (forkDbState.IsForkMarked && !ForkVersionGuard.Evaluate(forkDbState).HasPendingMigrations));
			if(!_isIndexCheckDue) {
				Shared.EnableIndexesIfNeeded(isSilentUpdate);
			}
			//The preference cache has been filled from the local database connection at this point.
			//It is now safe to have all cache classes check for a read-only server and use it if set up correctly.
			PrefC.HasReadOnlyServer=() => {
				//Only look for a read-only server when the preference cache has been filled.
				if(Prefs.DictIsNull()) {
					return false;//Another workstation could have changed the preference cache.
				}
				//Users can 'turn off' the read-only server within the UI at any time they choose to so check the preferences every time.
				if(!Prefs.GetContainsKey(nameof(PrefName.ReadOnlyServerCompName))
					|| !Prefs.GetContainsKey(nameof(PrefName.ReadOnlyServerURI)))
				{
					return false;//Both preferences don't exist in the cache.
				}
				if(string.IsNullOrEmpty(PrefC.ReadOnlyServer.Server) && string.IsNullOrEmpty(PrefC.ReadOnlyServer.URI)) {
					return false;//Both preferences are blank and thus are not set up.
				}
				return true;//One of the preferences is set to some value and needs to be considered.
			};
			if(!PrefL.CheckMySqlVersion(isSilentUpdate,out string mySqlVersion)){
				return false;
			}
			if(DataConnection.DBtype==DatabaseType.MySql) {
				try {
					MiscData.SetSqlMode();
				}
				catch {
					if(isSilentUpdate) {
						ExitCode=111;//Global SQL mode could not be set
						Environment.Exit(ExitCode);
						return false;
					}
					//The program still stops (owner decision of 2026-11-02); the message names the option-file fix of the server guide.
					MessageBox.Show(MiscData.GetSetSqlModeFailedMessage());
					return false;
				}
				string updateComputerName=PrefC.GetStringSilent(PrefName.UpdateInProgressOnComputerName);
				string updateComputerNameRR=CheckUpdateInProgressReportandRead(isSilentUpdate);
				//The update could have been initiated from an older version of the program (prior to v21.3) via a Remote Desktop (RDP) session.
				//Starting in v21.3, ODEnvironment.MachineName returns what is commonly referred to as the client name instead of the machine name.
				//Allow access to the program when either of these names match for backwards compatibility purposes.
				string clientNameUpper=ODEnvironment.MachineName.ToUpper();
				string machineNameUpper=Environment.MachineName.ToUpper();
				if((updateComputerName!="" && !updateComputerName.ToUpper().In(clientNameUpper,machineNameUpper)) || (!string.IsNullOrEmpty(updateComputerNameRR) && !updateComputerNameRR.ToUpper().In(clientNameUpper,machineNameUpper))) {
					if(isSilentUpdate) {
						ExitCode=120;//Computer trying to access DB during update
						Environment.Exit(ExitCode);
						return false;
					}
					string compNameToDisplay=updateComputerName==""?updateComputerNameRR:updateComputerName;
					using FormUpdateInProgress formUpdateInProgress=new FormUpdateInProgress(compNameToDisplay);
					DialogResult dialogResult=formUpdateInProgress.ShowDialog();
					if(dialogResult!=DialogResult.OK) {
						return false;//Either the user canceled out of the window or clicked the override button which 
					}
				}
			}
			//if RemotingRole.ClientWeb, version will have already been checked at login, so no danger here.
			//ClientWeb version can be older than this version, but that will be caught in a moment.
			string dbVersionOld = PrefC.GetString(PrefName.DataBaseVersion);
			if(isSilentUpdate) {
				if(!PrefL.ConvertDB(true,this,false,out forkDbState)) {//refreshes Prefs if converted successfully.
					if(ExitCode==0) {//Unknown error occurred
						ExitCode=200;//Convert Database has failed during execution (Unknown Error)
					}
					Environment.Exit(ExitCode);
					return false;
				}
			}
			else if(!isGatePassed) {
				if(!PrefL.ConvertDB(false,this,chooseDatabaseInfo?.UseDynamicMode??false,out forkDbState)) {//refreshes Prefs if converted successfully.
					return false;
				}
			}
			//Again after conversion: the legacy chain may have brought an older database to 24.3.63, where the guard can now ask for adoption.
			//forkDbState: as ConvertDB has just read it, or null when it converted something; then the guard reads it.
			if(!isGatePassed && !PrefL.CheckForkVersionGuard(this,isSilentUpdate,forkDbState)) {
				if(isSilentUpdate) {
					Environment.Exit(ExitCode);
				}
				return false;
			}
			string canadaRefusal=ClaimsLegacySetting.GetCanadaRefusal(ClaimsLegacySetting.TryGetOwner(),CultureInfo.CurrentCulture.Name);//LEGACY-SEND
			if(canadaRefusal!="" && !isSilentUpdate) {
				MsgBox.Show(canadaRefusal);
				return false;
			}
			string problemOfClaims=ReleaseCombinations.GetProblemOfClaims(ClaimsLegacySetting.TryGetOwner());//THE-SWITCH: the steps that are to end it have run
			if(problemOfClaims!="") {
				ExitCode=ReleaseCombinations.EXIT_CODE;
				if(isSilentUpdate) {
					Environment.Exit(ExitCode);
					return false;
				}
				MsgBox.Show(problemOfClaims);
				return false;
			}
			if(!isSilentUpdate) {
				PrefL.MySqlVersion55Remind(mySqlVersion);
			}
			if(!isGatePassed && !PrefL.CheckProgramVersion(this,isSilentUpdate,chooseDatabaseInfo,CommandLineArgs_,forkDbState)) {
				return false;
			}
			if(dbVersionOld!=PrefC.GetString(PrefName.DataBaseVersion) && !isSilentUpdate) {
				MsgBox.Show("Database update successful");
			}
			ComputerPref computerPref =ComputerPrefs.LocalComputer;//just to trigger refresh. See notes in LayoutManagerForms.ScaleMy().
			//There is no registration key gate. Any key, including a blank one, is accepted.
			Lans.RefreshCache();//automatically skips if current culture is en-US
			LanguageForeigns.RefreshCache();//automatically skips if current culture is en-US
			//menuItemMergeDatabases.Visible=PrefC.GetBool(PrefName.RandomPrimaryKeys");
			return true;
		}

		///<summary>SPEED step 2, row 8: asks in the background whether this is a restored backup whose indexes are switched off (PrefsStartup left it open). Only when it is, the
		///progress window comes and switches them on, as at the start before.</summary>
		private async System.Threading.Tasks.Task CheckIndexesInBackground() {
			if(!_isIndexCheckDue) {
				return;
			}
			_isIndexCheckDue=false;
			try {
				List<string> listTableNames=await System.Threading.Tasks.Task.Run(() => MiscData.GetTablesDisabledIndexes());
				if(listTableNames.Count>0 && !IsDisposed) {
					Shared.EnableIndexes(listTableNames,isSilent:false);
				}
			}
			catch(Exception ex) {
				Logger.LogToPath("GetTablesDisabledIndexes failed: "+ex.GetType().Name,LogPath.Startup,LogPhase.Unspecified);//as before, nobody is told: the program works without
			}
		}

		private bool CheckProgramVersionsReportandReadOnly(bool isSilentUpdate) {
			string programVersionReadOnly="";
			string programVersionReport="";
			string programversion=PrefC.GetString(PrefName.ProgramVersion);
			string message="";
			if(!string.IsNullOrEmpty(PrefC.GetStringSilent(PrefName.ReadOnlyServerCompName))) {//Preference might not exist in old version
				string connectStrReadOnly="";
				if(PrefC.ReadOnlyServer.IsMiddleTier) {
					connectStrReadOnly=PrefC.ReadOnlyServer.URI;
				}
				else {
					//Here and below: a read-only or reporting server of its own connects as before the connection rule, with the server, user, password
					//and CA of its preferences (docs/specs/db-connection-security.md section 5.1).
					connectStrReadOnly=DataConnection.BuildPreferenceServerConnectionString(PrefC.ReadOnlyServer.Server, PrefC.ReadOnlyServer.Database,
						PrefC.ReadOnlyServer.MySqlUser,PrefC.ReadOnlyServer.MySqlPass,PrefC.ReadOnlyServer.SslCa);
				}
				try {
					programVersionReadOnly=DataConnection.GetProgramVersion(connectStrReadOnly);
					if(programVersionReadOnly!=programversion) {
						message+=$"Read Only version is {programVersionReadOnly}, which does not match local program version.\n";
					}
				}
				catch(Exception ex){
					if(!isSilentUpdate) {
						MsgBox.Show("Read Only Server: "+ex.Message);
					}
					return false;
				}
			}
			if(!string.IsNullOrEmpty(PrefC.GetStringSilent(PrefName.ReportingServerCompName))) {//Preference might not exist in old version
				string connectStrReport="";
				if(PrefC.ReportingServer.IsMiddleTier) {
					connectStrReport=PrefC.ReportingServer.URI;
				}
				else {
					string reportingSslCa=PrefC.GetStringSilent(PrefName.ReportingServerSslCa);
					connectStrReport=DataConnection.BuildPreferenceServerConnectionString(PrefC.ReportingServer.Server,PrefC.ReportingServer.Database,
						PrefC.ReportingServer.MySqlUser, PrefC.ReportingServer.MySqlPass,reportingSslCa);
				}
				try {
					programVersionReport=DataConnection.GetProgramVersion(connectStrReport);
					if(programVersionReport!=programversion) {
						message+=$"Report Server version is {programVersionReport}, which does not match the local program version.\n";
					}
				}
				catch(Exception ex) {
					if(!isSilentUpdate) {
						MsgBox.Show("Report Server: "+ex.Message);
					}
					return false;
				}
			}
			if((!string.IsNullOrEmpty(message))) {
				message+="Please fix this to run Open PMS - Dental properly.";
				if(!isSilentUpdate) {
					MsgBox.Show(message);
				}
				return false;
			}
			return true;
		}

		public static bool CheckCorruptedReportandRead() {
			bool isReportCorrupted=false;
			bool isReadOnlyCorrupted=false;
			string message="";
			if(!string.IsNullOrEmpty(PrefC.GetStringSilent(PrefName.ReadOnlyServerCompName))) {//Preference might not exist in old version
				string connectStrReadOnly="";
				if(PrefC.ReadOnlyServer.IsMiddleTier) {
					connectStrReadOnly=PrefC.ReadOnlyServer.URI;
				}
				else {
					connectStrReadOnly=DataConnection.BuildPreferenceServerConnectionString(PrefC.ReadOnlyServer.Server, PrefC.ReadOnlyServer.Database,
						PrefC.ReadOnlyServer.MySqlUser,PrefC.ReadOnlyServer.MySqlPass,PrefC.ReadOnlyServer.SslCa);
				}
				try {
					isReadOnlyCorrupted=DataConnection.GetCorruptedDatabasePref(connectStrReadOnly);
					if(isReadOnlyCorrupted) {
						message+="Read Only Server is corrupted.\n";
					}
				}
				catch(Exception ex) {
					MsgBox.Show("Read Only Server: "+ex.Message);
					isReadOnlyCorrupted=true;
				}
			}
			if(!string.IsNullOrEmpty(PrefC.GetStringSilent(PrefName.ReportingServerCompName))) {//Preference might not exist in old version
				string connectStrReport="";
				if(PrefC.ReportingServer.IsMiddleTier) {
					connectStrReport=PrefC.ReportingServer.URI;
				}
				else {
					connectStrReport=DataConnection.BuildPreferenceServerConnectionString(PrefC.ReportingServer.Server,PrefC.ReportingServer.Database,
						PrefC.ReportingServer.MySqlUser, PrefC.ReportingServer.MySqlPass,PrefC.ReportingServer.SslCa);
				}
				try {
					isReportCorrupted=DataConnection.GetCorruptedDatabasePref(connectStrReport);
					if(isReportCorrupted) {
						message+="Report Server is corrupted.";
					}
				}
				catch(Exception ex) {
					MsgBox.Show("Report Only Server: "+ex.Message);
					isReportCorrupted=true;
				}
			}
			if(!string.IsNullOrEmpty(message)) {
				return true;
			}
			return false;
		}

		private static string CheckUpdateInProgressReportandRead(bool isSilentUpdate) {
			string isReportUpdating="";
			string isReadOnlyUpdating="";
			if(!string.IsNullOrEmpty(PrefC.GetStringSilent(PrefName.ReadOnlyServerCompName))) {//Preference might not exist in old version
				string connectStrReadOnly="";
				if(PrefC.ReadOnlyServer.IsMiddleTier) {
					connectStrReadOnly=PrefC.ReadOnlyServer.URI;
				}
				else {
					connectStrReadOnly=DataConnection.BuildPreferenceServerConnectionString(PrefC.ReadOnlyServer.Server, PrefC.ReadOnlyServer.Database,
						PrefC.ReadOnlyServer.MySqlUser,PrefC.ReadOnlyServer.MySqlPass,PrefC.ReadOnlyServer.SslCa);
				}
				try {
					isReadOnlyUpdating=DataConnection.GetUpdateInProgressPref(connectStrReadOnly);
					if(!string.IsNullOrEmpty(isReadOnlyUpdating)) {
						return isReadOnlyUpdating;
					}
				}
				catch(Exception ex) {
					if(!isSilentUpdate) {
						MsgBox.Show("Read Only Server: "+ex.Message);
					}
				}
			}
			if(!string.IsNullOrEmpty(PrefC.GetStringSilent(PrefName.ReportingServerCompName))) {//Preference might not exist in old version
				string connectStrReport="";
				if(PrefC.ReportingServer.IsMiddleTier) {
					connectStrReport=PrefC.ReportingServer.URI;
				}
				else {
					connectStrReport=DataConnection.BuildPreferenceServerConnectionString(PrefC.ReportingServer.Server,PrefC.ReportingServer.Database,
						PrefC.ReportingServer.MySqlUser, PrefC.ReportingServer.MySqlPass,PrefC.ReportingServer.SslCa);
				}
				try {
					isReportUpdating=DataConnection.GetUpdateInProgressPref(connectStrReport);
					if(!string.IsNullOrEmpty(isReportUpdating)) {
						return isReportUpdating;
					}
				}
				catch(Exception ex) {
					if(!isSilentUpdate) {
						MsgBox.Show("Report Only Server: "+ex.Message);
					}
					return "";
				}
			}
			return "";
		}

		///<summary>Refreshes certain rarely used data from database.  Must supply the types of data to refresh as flags.  Also performs a few other tasks that must be done when local data is changed.</summary>
		private void RefreshLocalData(params InvalidType[] arrayITypes) {
			RefreshLocalData(true,arrayITypes);
		}
		
		///<summary>Refreshes certain rarely used data from database.  Must supply the types of data to refresh as flags.  Also performs a few other tasks that must be done when local data is changed.</summary>
		private void RefreshLocalData(bool doRefreshServerCache,params InvalidType[] arrayITypes) {
			if(arrayITypes==null || arrayITypes.Length==0) {
				return;//Just in case.
			}
			RefreshCaches(doRefreshServerCache,arrayITypes);
			//This method manipulates UI controls.  Calling from a thread throws a cross-threaded exception.
			this.InvokeIfRequired(() => RefreshLocalDataPostCleanup(arrayITypes));
		}

		///<summary>The preferences were read again: what they show in the title (the site, the number, the specialty) changes without choosing the patient again.</summary>
		private void SetTitleAnew() {
			if(Security.IsUserLoggedIn) {
				Text=PatientL.GetMainTitleAnew();
			}
		}

		///<summary>Performs a few tasks that must be done when local data is changed.</summary>
		private void RefreshLocalDataPostCleanup(params InvalidType[] arrayITypes) {//This is where the flickering and reset of windows happens
			bool isAll=arrayITypes.Contains(InvalidType.AllLocal);
			#region InvalidType.ConnectionStoreClear
			//The read-only server is in charge of refreshing caches.
			//It is important that connection store information be cleared in post cleanup in order to use the most accurate local data that was just updated.
			if(arrayITypes.Contains(InvalidType.ConnectionStoreClear) || isAll) {
				ConnectionStoreBase.ClearConnectionDictionary();
			}
			#endregion
			#region InvalidType.Prefs
			if(arrayITypes.Contains(InvalidType.Prefs) || isAll) {
				SetTitleAnew();
				if(PrefC.GetBool(PrefName.EasyHidePublicHealth)) {
					_menuItemSites.Available=false;
					_menuItemCounties.Available=false;
					_menuItemPublicHealthScreening.Available=false;
				}
				if(PrefC.GetBool(PrefName.EasyNoClinics)) {
					_menuItemClinics.Available=false;
					_menuItemClinicsMain.Available=false;
				}
				//See other solution @3401 for past commented out code.
				moduleBar.RefreshButtons();
				if(PrefC.GetBool(PrefName.EasyHideDentalSchools)) {
					_menuItemDentalSchoolClass.Available=false;
					_menuItemDentalSchoolCourses.Available=false;
					_menuItemDentalSchools.Available=false;
					_menuItemRequirementsNeeded.Available=false;
					_menuItemStudentRequirements.Available=false;
					_menuItemEvaluations.Available=false;
				}
				if(PrefC.GetBool(PrefName.EasyHideRepeatCharges)) {
					_menuItemRepeatingCharges.Available=false;
				}
				if(!PrefC.HasOnlinePaymentEnabled(out ProgramName progNameForPayments)) {
					_menuItemOnlinePayments.Available=false;
					_menuItemPatPortalTransactions.Available=false;
				}
				if(LedgerCalls.IsOn()) {//MA-ROUTE-LEDGER: Card Transactions has the cards of the desk too, and the unfinished saves of a practice that takes no cards
					_menuItemPatPortalTransactions.Available=true;
				}
				_menuItemFeeSchedGroups.Available=PrefC.GetBool(PrefName.ShowFeeSchedGroups);
				bool isLateChargeFeatureActive=PrefC.GetBool(PrefName.ShowFeatureLateCharges);
				if(isLateChargeFeatureActive) {
					_menuItemLateCharges.Available=true;
					_menuItemFinanceCharges.Available=false;
				}
				else {
					_menuItemLateCharges.Available=false;
					_menuItemFinanceCharges.Available=true;
				}
				CheckCustomReports();
				if(NeedsRedraw("ChartModule")) {
					controlChart.InitializeLocalData();
				}
				if(NeedsRedraw("TaskLists")) {
					if(PrefC.GetBool(PrefName.TaskListAlwaysShowsAtBottom)) {//Refreshing task list here may not be the best course of action.
						//separate if statement to prevent database call if not showing task list at bottom to begin with
						//ComputerPref computerPref = ComputerPrefs.GetForLocalComputer();
						if(ComputerPrefs.LocalComputer.TaskKeepListHidden) {
							userControlTasks1.Visible = false;
						}
						else if(this.WindowState!=FormWindowState.Minimized) {//task list show and window is not minimized.
							userControlTasks1.Visible = true;
							userControlTasks1.InitializeOnStartup();
							if(ComputerPrefs.LocalComputer.TaskDock == 0) {//bottom
								menuItemDockBottom.Checked = true;
								menuItemDockRight.Checked = false;
								panelSplitter.Cursor=Cursors.HSplit;
								panelSplitter.Height=7;
								int splitterNewY=LayoutManager.Scale(540);
								if(ComputerPrefs.LocalComputer.TaskY!=0) {
									splitterNewY=LayoutManager.Scale(ComputerPrefs.LocalComputer.TaskY);
									if(splitterNewY<LayoutManager.Scale(300)) {
										splitterNewY=LayoutManager.Scale(300);//keeps it from going too high
									}
									if(splitterNewY>ClientSize.Height-LayoutManager.Scale(50)) {
										splitterNewY=ClientSize.Height-panelSplitter.Height-LayoutManager.Scale(50);//keeps it from going off the bottom edge
									}
								}
								_pointFPanelSplitter96dpi=new PointF(0,LayoutManager.UnscaleF(splitterNewY));
								panelSplitter.Location=new Point(moduleBar.Width,LayoutManager.Scale(_pointFPanelSplitter96dpi.Y));
							}
							else {//right
								menuItemDockRight.Checked = true;
								menuItemDockBottom.Checked = false;
								panelSplitter.Cursor=Cursors.VSplit;
								panelSplitter.Width=7;
								int splitterNewX=LayoutManager.Scale(900);
								if(ComputerPrefs.LocalComputer.TaskX!=0) {
									splitterNewX=LayoutManager.Scale(ComputerPrefs.LocalComputer.TaskX);
									if(splitterNewX<LayoutManager.Scale(300)) {
										splitterNewX=LayoutManager.Scale(300);//keeps it from going too far to the left
									}
									if(splitterNewX>ClientSize.Width-LayoutManager.Scale(60)) {
										splitterNewX=ClientSize.Width-panelSplitter.Width-LayoutManager.Scale(60);//keeps it from going off the right edge
									}
								}
								_pointFPanelSplitter96dpi=new PointF(LayoutManager.UnscaleF(splitterNewX),0);
								panelSplitter.Location=new Point(LayoutManager.Scale(_pointFPanelSplitter96dpi.X),ToolBarMain.Height);
							}
						}
					}
					else {
						userControlTasks1.Visible = false;
					}
				}
				LayoutControls();
			}
			if(arrayITypes.Contains(InvalidType.Sheets) && userControlDashboard.IsInitialized) {
				LayoutControls();//The current dashboard may have changed.
				userControlDashboard.RefreshDashboard();
				ResizeDashboard();
				RefreshMenuDashboards();
			}
			if(arrayITypes.Contains(InvalidType.Security) || isAll) {
				RefreshMenuDashboards();
			}
			#endregion
			#region InvalidType.Signals
			if(arrayITypes.Contains(InvalidType.SigMessages) || isAll) {
				FillSignalButtons();
			}
			#endregion
			#region InvalidType.Programs
			if(arrayITypes.Contains(InvalidType.Programs) || isAll) {
				if(Programs.GetCur(ProgramName.PT).Enabled) {
					Bridges.PaperlessTechnology.InitializeFileWatcher();
				}
				_menuItemCareCreditTransactions.Available=Programs.GetCur(ProgramName.CareCredit).Enabled;
				//Rule 7: the Advertising menu (Postcards) shows only while the PostcardMania program link is enabled.
				_menuItemAdvertising.Available=VendorDirect.PostcardsMenu.IsAvailable();
			}
			#endregion
			#region InvalidType.Programs OR InvalidType.Prefs
			if(arrayITypes.Contains(InvalidType.Programs) || arrayITypes.Contains(InvalidType.Prefs) || isAll) {
				if(PrefC.GetBool(PrefName.EasyBasicModules)) {
					moduleBar.SetVisible(EnumModuleType.TreatPlan,false);
					moduleBar.SetVisible(EnumModuleType.Imaging,false);
					moduleBar.SetVisible(EnumModuleType.Manage,false);
				}
				else {
					moduleBar.SetVisible(EnumModuleType.TreatPlan,true);
					moduleBar.SetVisible(EnumModuleType.Imaging,true);
					moduleBar.SetVisible(EnumModuleType.Manage,true);
				}
				if(Programs.UsingEcwTightOrFullMode()) {//has nothing to do with HL7
					if(ProgramProperties.GetPropVal(ProgramName.eClinicalWorks,"ShowImagesModule")=="1") {
						moduleBar.SetVisible(EnumModuleType.Imaging,true);
					}
					else {
						moduleBar.SetVisible(EnumModuleType.Imaging,false);
					}
				}
				if(Programs.UsingEcwTightMode()) {//has nothing to do with HL7
					moduleBar.SetVisible(EnumModuleType.Manage,false);
				}
				if(Programs.UsingEcwTightOrFullMode()) {//old eCW interfaces
					if(Programs.UsingEcwTightMode()) {
						moduleBar.SetVisible(EnumModuleType.Appointments,false);
						moduleBar.SetVisible(EnumModuleType.Account,false);
					}
					else if(Programs.UsingEcwFullMode()) {
						//We might create a special Appt module for eCW full users so they can access Recall.
						moduleBar.SetVisible(EnumModuleType.Appointments,false);
					}
				}
				else if(HL7Defs.IsExistingHL7Enabled()) {//There may be a def enabled as well as the old program link enabled. In this case, do not look at the def for whether or not to show the appt and account modules, instead go by the eCW interface enabled.
					HL7Def hl7Def=HL7Defs.GetOneDeepEnabled();
					moduleBar.SetVisible(EnumModuleType.Appointments,hl7Def.ShowAppts);
					moduleBar.SetVisible(EnumModuleType.Account,hl7Def.ShowAccount);
				}
				else {//no def and not using eCW tight or full program link
					moduleBar.SetVisible(EnumModuleType.Appointments,true);
					moduleBar.SetVisible(EnumModuleType.Account,true);
				}
				moduleBar.Invalidate();
				ModuleWindows_PutBackHidden();//FB-2c (5.10): a module hidden while in its window goes back
			}
			#endregion
			#region InvalidType.ToolButsAndMounts
			if(arrayITypes.Contains(InvalidType.ToolButsAndMounts) || isAll) {
				controlAccount.LayoutToolBar();
				controlAppt.LayoutToolBar();
				if(controlChart.Visible) {
					//When the invalidated (running DBM) if we just layout the tool bar the buttons would be enabled, need to consider if no patient is selected.
					//The following line calls LayoutToolBar() and then does the toolbar enable/disable logic.
					controlChart.RefreshModuleScreen(false);//false because module is already selected.
				}
				else {
					controlChart.LayoutToolBar();
				}
				if(controlImages!=null){
					controlImages.LayoutToolBars();
				}
				controlFamily.LayoutToolBar();
				LayoutToolBar();//Ensures the main toolbar refreshes with the rest.
			}
			#endregion
			#region InvalidType.Views
			if(arrayITypes.Contains(InvalidType.Views) || isAll) {
				controlAppt.FillViews();
			}
			#endregion
			//TODO: If there are still issues with TP refreshing, include TP prefs in needsRedraw()
			controlTreat.InitializeLocalData();//easier to leave this here for now than to split it.
			_dictionaryTaskListPrefsCache.Clear();
			//Chart Drawing Prefs
			_toothChartSettingsSnapshot.Take();
			//Task list drawing prefs
			_dictionaryTaskListPrefsCache.Add("TaskDock",ComputerPrefs.LocalComputer.TaskDock);
			_dictionaryTaskListPrefsCache.Add("TaskY",ComputerPrefs.LocalComputer.TaskY);
			_dictionaryTaskListPrefsCache.Add("TaskX",ComputerPrefs.LocalComputer.TaskX);
			_dictionaryTaskListPrefsCache.Add(PrefName.TaskListAlwaysShowsAtBottom.ToString(),PrefC.GetBool(PrefName.TaskListAlwaysShowsAtBottom));
			_dictionaryTaskListPrefsCache.Add(PrefName.TasksUseRepeating.ToString(),PrefC.GetBool(PrefName.TasksUseRepeating));
			_dictionaryTaskListPrefsCache.Add(PrefName.TasksNewTrackedByUser.ToString(),PrefC.GetBool(PrefName.TasksNewTrackedByUser));
			_dictionaryTaskListPrefsCache.Add(PrefName.TasksShowOpenTickets.ToString(),PrefC.GetBool(PrefName.TasksShowOpenTickets));
			_dictionaryTaskListPrefsCache.Add("TaskKeepListHidden",ComputerPrefs.LocalComputer.TaskKeepListHidden);
			SetMenuQueries();
		}

		///<summary>Compares preferences related to sections of the program that require redraws and returns true if a redraw is necessary, false otherwise.  If anything goes wrong with checking the status of any preference this method will return true.</summary>
		private bool NeedsRedraw(string section) {
			try {
				switch(section) {
					case "ChartModule":
						if(_toothChartSettingsSnapshot.HasChanged()) {
							return true;
						}
						break;
					case "TaskLists":
						if(_dictionaryTaskListPrefsCache.Count==0
							|| ComputerPrefs.LocalComputer.TaskDock!=(int)_dictionaryTaskListPrefsCache["TaskDock"] //Checking for task list redrawing
							|| ComputerPrefs.LocalComputer.TaskY!=(int)_dictionaryTaskListPrefsCache["TaskY"]
							|| ComputerPrefs.LocalComputer.TaskX!=(int)_dictionaryTaskListPrefsCache["TaskX"]
							|| PrefC.GetBool(PrefName.TaskListAlwaysShowsAtBottom)!=(bool)_dictionaryTaskListPrefsCache["TaskListAlwaysShowsAtBottom"]
							|| PrefC.GetBool(PrefName.TasksUseRepeating)!=(bool)_dictionaryTaskListPrefsCache["TasksUseRepeating"]
							|| PrefC.GetBool(PrefName.TasksNewTrackedByUser)!=(bool)_dictionaryTaskListPrefsCache["TasksNewTrackedByUser"]
							|| PrefC.GetBool(PrefName.TasksShowOpenTickets)!=(bool)_dictionaryTaskListPrefsCache["TasksShowOpenTickets"]
							|| ComputerPrefs.LocalComputer.TaskKeepListHidden!=(bool)_dictionaryTaskListPrefsCache["TaskKeepListHidden"]) 
						{
							return true;
						}
						break;
					//case "TreatmentPlan":
					//	//If needed implement this section
					//	break;
				}//end switch
				return false;
			}
			catch {
				return true;//Should never happen.  Would most likely be caused by invalid preferences within the database.
			}
		}

		///<summary>Sets up the custom reports list in the main menu when certain requirements are met, or disables the custom reports menu item when those same conditions are not met. This function is called during initialization, and on the event that the A to Z folder usage has changed.</summary>
		private void CheckCustomReports(){
			_menuItemCustomReports.DropDown.Items.Clear();
			if(!FormUserQuery.AreQueriesOffered()) {
				_menuItemCustomReports.Available=false;//their files have SQL of their own
				return;
			}
			//Try to load custom reports, but only if using the A to Z folders.
			if(PrefC.AtoZfolderUsed==DataStorageType.LocalAtoZ) {
				try {
					string imagePath=ImageStore.GetPreferredAtoZpath();
					string reportFolderName=PrefC.GetString(PrefName.ReportFolderName);
					string reportDir=string.IsNullOrEmpty(reportFolderName) ? imagePath : StoredFiles.TryGetPathBelow(imagePath,reportFolderName,"The folder of the custom reports");
					if(Directory.Exists(reportDir)) {
						DirectoryInfo infoDir=new DirectoryInfo(reportDir);
						FileInfo[] filesRdl=infoDir.GetFiles("*.rdl");
						for(int i=0;i<filesRdl.Length;i++) {
							string itemName=Path.GetFileNameWithoutExtension(filesRdl[i].Name);
							_menuItemCustomReports.Add(itemName,new System.EventHandler(this.menuItemRDLReport_Click));
						}
					}
				}
				catch(Exception ex) {
					ex.DoNothing();
					MsgBox.Show(this,"Failed to retrieve custom reports.");
				}
			}
			if(_menuItemCustomReports.DropDown.Items.Count==0) {
				_menuItemCustomReports.Available=false;
			}
		}

		///<summary>Causes the toolbar to be laid out again.</summary>
		private void LayoutToolBar() {
			ToolBarMain.Buttons.Clear();
			if(!ToolBarMain.IsImageListIcons) {//as before UI-9b-1, every layout starts from the window's own list (a plug-in may have set another)
				ToolBarMain.SetImageListIcons(ArrayIconsImageList);
			}
			ODToolBarButton toolBarButton;
			toolBarButton=new ODToolBarButton(Lan.g(this,"Select Patient"),EnumIcons.PatSelect,"","Patient");
			toolBarButton.Style=ODToolBarButtonStyle.DropDownButton;
			toolBarButton.ContextMenuStripDropDown=menuPatient;
			ToolBarMain.Buttons.Add(toolBarButton);
			if(!Programs.UsingEcwTightMode()) {//eCW tight only gets Patient Select and Popups toolbar buttons
				toolBarButton=new ODToolBarButton(Lan.g(this,"Commlog"),EnumIcons.CommLog,Lan.g(this,"New Commlog Entry"),"Commlog");
				ToolBarMain.Buttons.Add(toolBarButton);
				toolBarButton=new ODToolBarButton(Lan.g(this,"E-mail"),EnumIcons.Email,Lan.g(this,"Send E-mail"),"Email");
				toolBarButton.Style=ODToolBarButtonStyle.DropDownButton;
				toolBarButton.ContextMenuStripDropDown=menuEmail;
				ToolBarMain.Buttons.Add(toolBarButton);
				//The Text button only appears when a texting integration is enabled (CallFire).
				if(IsTextingAvailable()) {
					toolBarButton=new ODToolBarButton(Lan.g(this,"Text"),EnumIcons.Text,Lan.g(this,"Send Text Message"),"Text");
					ToolBarMain.Buttons.Add(toolBarButton);
				}
				toolBarButton=new ODToolBarButton(Lan.g(this,"Letter"),-1,Lan.g(this,"Quick Letter"),"Letter");
				toolBarButton.Style=ODToolBarButtonStyle.DropDownButton;
				toolBarButton.ContextMenuStripDropDown=menuLetter;
				ToolBarMain.Buttons.Add(toolBarButton);
				toolBarButton=new ODToolBarButton(Lan.g(this,"Forms"),-1,"","Form");
				//button.Style=ODToolBarButtonStyle.DropDownButton;
				//button.DropDownMenu=menuForm;
				ToolBarMain.Buttons.Add(toolBarButton);
				if(_toolBarButtonTask==null) {
					_toolBarButtonTask=new ODToolBarButton(Lan.g(this,"Tasks"),EnumIcons.TaskList,Lan.g(this,"Open Tasks"),"Tasklist");
					_toolBarButtonTask.Style=ODToolBarButtonStyle.DropDownButton;
					_toolBarButtonTask.ContextMenuStripDropDown=menuTask;
				}
				ToolBarMain.Buttons.Add(_toolBarButtonTask);
				toolBarButton=new ODToolBarButton(Lan.g(this,"Label"),EnumIcons.Label,Lan.g(this,"Print Label"),"Label");
				toolBarButton.Style=ODToolBarButtonStyle.DropDownButton;
				toolBarButton.ContextMenuStripDropDown=menuLabel;
				ToolBarMain.Buttons.Add(toolBarButton);
			}
			ToolBarMain.Buttons.Add(new ODToolBarButton(Lan.g(this,"Popups"),-1,Lan.g(this,"Edit popups for this patient"),"Popups"));
			ProgramL.LoadToolBar(ToolBarMain,EnumToolBar.MainToolbar);
			//UI-ORG-1 (docs/specs/ui-organization.md, U4; owner, 2026-12-02, answer 2): the program's counts together, after Open Dental's buttons and the
			//program links' buttons, three at most; each shown from sign-in whenever this computer has an OpenPMS API address.
			AddCrmInboxButton();//CRM-1: the follow-up inbox's count (FormOpenDentalCrm.cs)
			AddDictationsButton();//SCRIBE-1c: the dictations waiting to be reviewed (FormOpenDentalDictation.cs)
			//ALERTS-ONE (consistency-fixes.md, section 4): the open workflow alerts are counted in Alerts (n), no longer here.
			Plugins.HookAddCode(this,"FormOpenDental.LayoutToolBar_end");
			ToolBarMain.Invalidate();
			UpdateToolbarButtons();
		}

		///<summary>Starts a thread that repeatedly gets a random patient and selects each module. Goes until the program is closed.</summary>
		private void StartLoadSimulation() {
			ODThread threadLoad=new ODThread(o => {
				void selectModule(int moduleBarIdx) {
					this.Invoke(() => {
						moduleBar.SelectedIndex=moduleBarIdx;
						SetModuleSelected(true);
						moduleBar_ButtonClicked(moduleBar,new ButtonClicked_EventArgs(null,false));
					});
					Thread.Sleep(1000);
				}
				while(true) {
					Patient patient=Patients.GetRandomPatient();
					this.Invoke(() => {
						PatNumCur=patient.PatNum;
						Text=PatientL.GetMainTitle(patient,Clinics.ClinicNum);
					});
					for(int i=0;i<=6;i++) {
						selectModule(i);
					}
				}
			});
			threadLoad.Name="LoadSimulation";
			threadLoad.Start();
		}

		///<summary>Enables toolbar buttons if a patient is selected, otherwise disables them.</summary>
		private void UpdateToolbarButtons() {
			if(PatNumCur==0) {//Only on startup or log out / log in.
				if(!Programs.UsingEcwTightMode()) {//eCW tight only gets Patient Select and Popups toolbar buttons
					//We need a drafts folder the user can view saved emails in before we allow the user to save email without a patient selected.
					ToolBarMain.Buttons["Email"].Enabled=false;
					ToolBarMain.Buttons["Commlog"].Enabled=false;
					ToolBarMain.Buttons["Letter"].Enabled=false;
					ToolBarMain.Buttons["Form"].Enabled=false;
					ToolBarMain.Buttons["Tasklist"].Enabled=true;
					ToolBarMain.Buttons["Label"].Enabled=false;
				}
				ToolBarMain.Buttons["Popups"].Enabled=false;
			}
			else {
				if(!Programs.UsingEcwTightMode()) {//eCW tight only gets Patient Select and Popups toolbar buttons
					ToolBarMain.Buttons["Commlog"].Enabled=true;
					ToolBarMain.Buttons["Email"].Enabled=true;
					ToolBarMain.Buttons["Letter"].Enabled=true;
					ToolBarMain.Buttons["Form"].Enabled=true;
					ToolBarMain.Buttons["Tasklist"].Enabled=true;
					ToolBarMain.Buttons["Label"].Enabled=true;
				}
				ToolBarMain.Buttons["Popups"].Enabled=true;
			}
			ToolBarMain.Invalidate();
		}

		#endregion Methods - Private
	
		#region Splitters
		private void panelSplitter_MouseDown(object sender,System.Windows.Forms.MouseEventArgs e) {
			_isMouseDownOnSplitter=true;
			_pointSplitterOriginalLocation=panelSplitter.Location;
			_pointOriginalMouse=new Point(panelSplitter.Left+e.X,panelSplitter.Top+e.Y);
		}

		private void panelSplitter_MouseMove(object sender,System.Windows.Forms.MouseEventArgs e) {
			if(!_isMouseDownOnSplitter){
				return;
			}
			if(menuItemDockBottom.Checked){
				int splitterNewY=_pointSplitterOriginalLocation.Y+(panelSplitter.Top+e.Y)-_pointOriginalMouse.Y;
				if(splitterNewY<LayoutManager.Scale(300)){
					splitterNewY=LayoutManager.Scale(300);//keeps it from going too high
				}
				if(splitterNewY>ClientSize.Height-LayoutManager.Scale(50)){
					splitterNewY=ClientSize.Height-panelSplitter.Height-LayoutManager.Scale(50);//keeps it from going off the bottom edge
				}
				//panelSplitter.Top=splitterNewY;
				_pointFPanelSplitter96dpi.Y=LayoutManager.UnscaleF(splitterNewY);
			}
			else{//docked right
				int splitterNewX=_pointSplitterOriginalLocation.X+(panelSplitter.Left+e.X)-_pointOriginalMouse.X;
				if(splitterNewX<LayoutManager.Scale(300)) {
					splitterNewX=LayoutManager.Scale(300);//keeps it from going too far to the left
				}
				if(splitterNewX>ClientSize.Width-LayoutManager.Scale(60)) {
					splitterNewX=ClientSize.Width-panelSplitter.Width-LayoutManager.Scale(60);//keeps it from going off the right edge
				}
				//panelSplitter.Left=splitterNewX;
				_pointFPanelSplitter96dpi.X=LayoutManager.UnscaleF(splitterNewX);
			}
			LayoutControls();
		}

		private void panelSplitter_MouseUp(object sender,System.Windows.Forms.MouseEventArgs e) {
			_isMouseDownOnSplitter=false;
			TaskDockSavePos();
			LayoutManager.LayoutFormBoundsAndFonts(this);
		}

		private void menuItemDockBottom_Click(object sender,EventArgs e) {
			menuItemDockBottom.Checked=true;
			menuItemDockRight.Checked=false;
			panelSplitter.Cursor=Cursors.HSplit;
			TaskDockSavePos();
			LayoutControls();
			LayoutManager.LayoutFormBoundsAndFonts(this);
		}

		private void menuItemDockRight_Click(object sender,EventArgs e) {
			if(IsDashboardVisible) {
				MsgBox.Show("Tasks cannot be docked to the right when Dashboards are in use.");
				return;
			}
			menuItemDockBottom.Checked=false;
			menuItemDockRight.Checked=true;
			//included now with layoutcontrols
			panelSplitter.Cursor=Cursors.VSplit;
			TaskDockSavePos();
			LayoutControls();
			LayoutManager.LayoutFormBoundsAndFonts(this);
		}

		///<summary>A module button took or gave up its slot (the CRM's, when the CRM becomes available or goes): the signal lights move with the buttons'
		///height (owner, 2026-12-02: "the left side bar has an issue: CRM is sometimes covered by Op1, Op2 etc"). On the UI thread.</summary>
		private void moduleBar_SlotsChanged(object sender,EventArgs e) {
			if(InvokeRequired) {
				BeginInvoke(new Action(() => moduleBar_SlotsChanged(sender,e)));
				return;
			}
			LayoutControls();
			if(_arraySigButDefs!=null) {
				FillSignalButtons(null);//the lights' height within the window from their new top (no database call)
			}
		}

		///<summary>This used to be called much more frequently when it was an actual layout event.</summary>
		private void LayoutControls(){
			if(WindowState==FormWindowState.Minimized) {
				return;
			}
			if(Width<200){
				Width=200;
			}
			if(moduleBar==null){
				return;
			}
			userControlDashboard.SuspendLayout();//Prevents scrollbar flicker
			_noticeLine?.LayOut(LayoutManager);
			//UI-12 slice 14: the signal grid a section gap (UiGrid.SECTION_GAP) under the module bar's buttons. Main's fixed 489 px stood 3 px under
			//the taller buttons of Open Dental's bar (65 px each); it stays the place while the bar has no buttons yet.
			int topSignals=moduleBar.GetTopUnderButtons(LayoutManager.Scale(489),LayoutManager.Scale(UiGrid.SECTION_GAP));
			LayoutManager.MoveLocation(lightSignalGrid1,new Point(0,topSignals));
			LayoutManager.MoveWidth(lightSignalGrid1,moduleBar.Width-1);
			//LayoutManager.SynchRecursive(userControlDashboard);
			Point pointPosition=new Point(moduleBar.Width,ToolBarMain.Bottom);
			int width=ClientSize.Width-pointPosition.X;
			int height=ClientSize.Height-pointPosition.Y;
			if(userControlTasks1.Visible) {
				if(menuItemDockBottom.Checked) {
					if(panelSplitter.Height>LayoutManager.Scale(9)) {//docking needs to be changed from right to bottom
						LayoutManager.MoveHeight(panelSplitter,LayoutManager.Scale(7));
						_pointFPanelSplitter96dpi=new Point(0,540);
					}
					LayoutManager.MoveLocation(panelSplitter,new Point(pointPosition.X,LayoutManager.Scale(_pointFPanelSplitter96dpi.Y)));
					LayoutManager.MoveWidth(panelSplitter,width);
					panelSplitter.Visible=true;
					LayoutManager.MoveLocation(userControlTasks1,new Point(pointPosition.X,panelSplitter.Bottom));
					LayoutManager.MoveWidth(userControlTasks1,width);
					LayoutManager.MoveHeight(userControlTasks1,ClientSize.Height-userControlTasks1.Top);
					height=ClientSize.Height-panelSplitter.Height-userControlTasks1.Height-pointPosition.Y;
				}
				else {//docked Right
					if(panelSplitter.Width>LayoutManager.Scale(9)) {//docking needs to be changed
						LayoutManager.MoveWidth(panelSplitter,LayoutManager.Scale(7));
						_pointFPanelSplitter96dpi=new Point(900,0);
					}
					LayoutManager.MoveLocation(panelSplitter,new Point(LayoutManager.Scale(_pointFPanelSplitter96dpi.X),pointPosition.Y));
					LayoutManager.MoveHeight(panelSplitter,height);
					panelSplitter.Visible=true;
					LayoutManager.Move(userControlTasks1,new Rectangle(panelSplitter.Right,pointPosition.Y,ClientSize.Width-panelSplitter.Right,height));
					width=ClientSize.Width-panelSplitter.Width-userControlTasks1.Width-pointPosition.X;
				}
				panelSplitter.BringToFront();
				panelSplitter.Invalidate();
				userControlTasks1.Refresh();//draw even if not resizing
			}
			else {
				panelSplitter.Visible=false;
			}
			LayoutManager.Move(splitContainer,new Rectangle(pointPosition.X,pointPosition.Y,width,height));
			if(userControlDashboard.IsInitialized && userControlDashboard.ListOpenWidgets.Count>0) {
				if(splitContainer.Panel2Collapsed) {
					splitContainer.Panel2Collapsed=false;//Make the Patient Dashboard visible.
				}
			}
			else {
				splitContainer.Panel2Collapsed=true;
			}
			ResizeDashboard();
			userControlDashboard.ResumeLayout();
			FillSignalButtons(null);//Refresh using cache only, do not run query, because this is fired a lot when resizing window or docked task control.
		}

		///<summary>Sets the splitter distance and Patient Dashboard height.  Width is not really up to the user.  They can drag the splitter, but it will quickly revert.</summary>
		private void ResizeDashboard() {
			int width=userControlDashboard.WidgetWidth;
			int widthScrollBar=0;
			if(userControlDashboard.VerticalScroll.Visible) {
				widthScrollBar=System.Windows.Forms.SystemInformation.VerticalScrollBarWidth;
			}
			splitContainer.SplitterDistance=Math.Max(splitContainer.Width-splitContainer.SplitterWidth-width
				-userControlDashboard.Margin.Left-widthScrollBar,0);
			LayoutManager.MoveSize(userControlDashboard,new Size(splitContainer.Panel2.Width,splitContainer.Panel2.Height));
		}

		private void splitContainer_SplitterMoved(object sender,EventArgs e) {
			if(userControlDashboard==null || splitContainer.Panel2Collapsed) {
				return;
			}
			if(controlAppt.Visible) {
				controlAppt.LayoutControls();
			}
		}

		///<summary>Every time user changes dock position, it will save automatically.</summary>
		private void TaskDockSavePos(){
			//ComputerPref computerPref = ComputerPrefs.GetForLocalComputer();
			if(menuItemDockBottom.Checked){
				ComputerPrefs.LocalComputer.TaskY =LayoutManager.Round(_pointFPanelSplitter96dpi.Y); //panelSplitter.Top;
				ComputerPrefs.LocalComputer.TaskDock = 0;
			}
			else{
				ComputerPrefs.LocalComputer.TaskX =LayoutManager.Round(_pointFPanelSplitter96dpi.X);  //panelSplitter.Left;
				ComputerPrefs.LocalComputer.TaskDock = 1;
			}
			ComputerPrefs.Update(ComputerPrefs.LocalComputer);
		}
		#endregion Splitters

		#region ToolBar
		private void toolBarMain_ButtonClick(object sender,ODToolBarButtonClickEventArgs e) {
			if(e.Button.Tag.GetType()==typeof(string)) {
				//standard predefined button
				switch(e.Button.Tag.ToString()) {
					case "Patient":
						toolButPatient_Click();
						break;
					case "Commlog":
						toolButCommlog_Click();
						break;
					case "Email":
						toolButEmail_Click();
						break;
					case "Text":
						if(!Security.IsAuthorized(EnumPermType.TextMessageSend)) {
							return;
						}
						toolButTxtMsg_Click(PatNumCur);
						break;
					case "Letter":
						toolButLetter_Click();
						break;
					case "Form":
						toolButForm_Click();
						break;
					case "Tasklist":
						toolButTasks_Click();
						break;
					case "Label":
						toolButLabel_Click();
						break;
					case "Popups":
						toolButPopups_Click();
						break;
					case "CrmInbox":
						toolButCrmInbox_Click();
						break;
					case "Dictations":
						toolButDictations_Click();
						break;
					//case "MouseWatcher":
					//	toolButMouseWatcher_Click();
					//	break;
				}
			}
			else if(e.Button.Tag.GetType()==typeof(Program)) {
				WpfControls.ProgramL.Execute(((Program)e.Button.Tag).ProgramNum,PatNumCur,() => Patients.GetPat(PatNumCur));
			}
		}

		///<Summary>Serves four functions.  1. Sends the new patient to the dropdown menu for select patient.  2. Changes which toolbar buttons are enabled.  3. Sets main form text.  4. Displays any popup.</Summary>
		private void FillPatientButton(Patient patient){
			if(patient==null) {
				patient=new Patient();
			}
			if(patient.PatStatus==PatientStatus.Archived && !Security.IsAuthorized(EnumPermType.ArchivedPatientSelect)) {
				PatNumCur=0;
				patient=new Patient();
			}
			Text=PatientL.GetMainTitle(patient, Clinics.ClinicNum);
			bool patChanged=PatientL.AddPatsToMenu(menuPatient,new EventHandler(menuPatient_Click),patient);
			if(patChanged){
				if(AutomationL.Trigger(EnumAutomationTrigger.PatientOpen,null,patient.PatNum)) {//if a trigger happened
					if(controlAppt.Visible) {
						controlAppt.MouseUpForced();
					}
				}
			}
			if(ToolBarMain.Buttons==null || ToolBarMain.Buttons.Count<2){//on startup.  js Not sure why it's checking count.
				return;
			}
			//Enables / disables toolbar buttons.
			UpdateToolbarButtons();
			ToolBarMain.Invalidate();
			if(_listPopupEvents==null){
				_listPopupEvents=new List<PopupEvent>();
			}
			if(Plugins.HookMethod(this,"FormOpenDental.FillPatientButton_popups",patient,_listPopupEvents,patChanged)) {
				return;
			}
			if(!patChanged) {
				return;
			}
			if(controlChart.Visible) {
				TryNonPatientPopup();
			}
			controlImages.CloseFloaters();
			//New patient selected.  Everything below here is for popups.
			//First, remove all expired popups from the event list.
			for(int i=_listPopupEvents.Count-1;i>=0;i--){//go backwards
				if(_listPopupEvents[i].DateTimeDisableUntil<DateTime.Now){//expired
					_listPopupEvents.RemoveAt(i);
				}
			}
			if(controlFamily.IsBringingPopups(patient.PatNum)) {//READS-S3
				controlFamily.WhenPopupsHere(ShowPopups);
				return;
			}
			if(controlAccount.IsBringingPopups(patient.PatNum)) {//READS-RD6
				controlAccount.WhenPopupsHere(ShowPopups);
				return;
			}
			if(controlTreat.IsBringingPopups(patient.PatNum)) {//READS-TP
				controlTreat.WhenPopupsHere(ShowPopups);
				return;
			}
			if(controlChart.IsBringingPopups(patient.PatNum)) {//READS-CHART
				controlChart.WhenPopupsHere(ShowPopups);
				return;
			}
			if(OpenPmsDentalBusiness.Api.PatientsArea.FamilyPopupList.IsOn) {//CLICKS
				_=ShowPopupsLater(patient);
				return;
			}
			ShowPopups(Popups.GetForPatient(patient));//get all possible 
		}

		private void ShowPopups(List<Popup> listPopups) {
			//Now, loop through all popups for the patient.
			for(int i=0;i<listPopups.Count;i++) {
				//skip any popups that are disabled because they are on the event list
				bool popupIsDisabled=false;
				for(int e=0;e<_listPopupEvents.Count;e++){
					if(listPopups[i].PopupNum==_listPopupEvents[e].PopupNum){
						popupIsDisabled=true;
						break;
					}
				}
				if(popupIsDisabled){
					continue;
				}
				//This popup is not disabled, so show it.
				//A future improvement would be to assemble all the popups that are to be shown and then show them all in one large window.
				//But for now, they will show in sequence.
				if(controlAppt.Visible) {
					controlAppt.MouseUpForced();
				}
				using FormPopupDisplay formPopupDisplay=new FormPopupDisplay();
				formPopupDisplay.PopupCur=listPopups[i];
				formPopupDisplay.ShowDialog();
				if(formPopupDisplay.MinutesDisabled>0){
					PopupEvent popupEvent=new PopupEvent();
					popupEvent.PopupNum=listPopups[i].PopupNum;
					popupEvent.DateTimeDisableUntil=DateTime.Now+CodeBase.ODTimeSpan.FromMinutes(formPopupDisplay.MinutesDisabled);
					popupEvent.DateTimeLastViewed=DateTime.Now;
					_listPopupEvents.Add(popupEvent);
					_listPopupEvents.Sort();
				}
			}
		}

		///<summary>Happens when any of the modules changes the current patient or when this main form changes the patient.  The calling module should refresh itself.  The current patNum is stored here in the parent form so that when switching modules, the parent form knows which patient to call up for that module.</summary>
		private void Contr_PatientSelected(PatientSelectedEventArgs e){
			PatNumCur=e.Patient_.PatNum;
			if(e.IsRefreshCurModule) {
				RefreshCurrentModule(e.HasForcedRefresh,e.IsApptRefreshDataPat);
			}
			userControlTasks1.RefreshPatTicketsIfNeeded();
			FillPatientButton(e.Patient_);
		}

		private void TryNonPatientPopup() {
			if(PatNumCur!=0 && _patNumPrevious!=PatNumCur) {
				_datePopupDelay=DateTime.Now;
				_patNumPrevious=PatNumCur;
			}
			if(!PrefC.GetBool(PrefName.ChartNonPatientWarn)) {
				return;
			}
			Patient patient=Patients.GetPat(PatNumCur);
			if(patient!=null 
						&& patient.PatStatus.ToString()=="NonPatient"
						&& _datePopupDelay<=DateTime.Now) {
				MsgBox.Show(this,"A patient with the status NonPatient is currently selected.");
				_datePopupDelay=DateTime.Now.AddMinutes(5);
			}
		}

		private void menuPatient_Click(object sender,System.EventArgs e) {
			Family family=_familyOfMenu??Patients.GetFamily(PatNumCur);//CLICKS: the one that the menu lists
			long patNumNew=PatientL.ButtonSelect(menuPatient,sender,family);
			if(!PatientWindows_TryLeave(patNumNew)) {//FB-2d: Cancel in a window's question keeps this patient.
				return;
			}
			if(OpenPmsDentalBusiness.Api.PatientsArea.PatientRows.IsOn() && patNumNew!=0) {//CLICKS
				SetPatientOfList(patNumNew);
				return;
			}
			PatNumCur=patNumNew;
			//new family now
			Patient patient=Patients.GetPat(PatNumCur);
			RefreshCurrentModule();
			FillPatientButton(patient);
		}

		private void menuPatient_Popup(object sender,CancelEventArgs e) {
			Family family=null;
			if(PatNumCur!=0) {
				family=Patients.GetFamily(PatNumCur);
			}
			_familyOfMenu=family;
			//Always refresh the patient menu to reflect any patient status changes.
			PatientL.AddFamilyToMenu(menuPatient,new EventHandler(menuPatient_Click),PatNumCur,family);
			//The menu is filled here, so it opens when it has items (a ContextMenuStrip without items starts its Opening cancelled).
			e.Cancel=!menuPatient.Items.Cast<ToolStripItem>().Any(x => x.Available);
		}

		private void toolButEmail_Click() {
			if(PatNumCur==0) {
				MsgBox.Show(this,"Please select a patient to send an email.");
				return;
			}
			if(!Security.IsAuthorized(EnumPermType.EmailSend)){
				return;
			}
			EmailMessage emailMessage=new EmailMessage();
			emailMessage.PatNum=PatNumCur;
			Patient patient=Patients.GetPat(PatNumCur);
			emailMessage.ToAddress=patient.Email;
			EmailAddress emailAddress=EmailAddresses.GetNewEmailDefault(Security.CurUser.UserNum,patient.ClinicNum);
			emailAddress=EmailAddresses.OverrideSenderAddressClinical(emailAddress,patient.ClinicNum);
			emailMessage.FromAddress=emailAddress.GetFrom();
			emailMessage.MsgType=EmailMessageSource.Manual;
			using FormEmailMessageEdit formEmailMessageEdit=new FormEmailMessageEdit(emailMessage,emailAddress);
			formEmailMessageEdit.IsNew=true;
			formEmailMessageEdit.ShowDialog();
			if(formEmailMessageEdit.DialogResult==DialogResult.OK) {
				RefreshCurrentModule();
			}
		}

		private void menuEmail_Popup(object sender,CancelEventArgs e) {
			menuEmail.Items.Clear();
			ToolStripMenuItem menuItem;
			menuItem=new ToolStripMenuItem(Lan.g(this,"Referrals:"));
			menuItem.Tag=null;
			menuEmail.Items.Add(menuItem);
			List<RefAttach> listRefAttachs=RefAttaches.Refresh(PatNumCur);
			string referralDescript=DisplayFields.GetForCategory(DisplayFieldCategory.PatientInformation)
				.FirstOrDefault(x => x.InternalName=="Referrals")?.Description;
			if(string.IsNullOrWhiteSpace(referralDescript)) {//either not displaying the Referral field or no description entered, default to 'Referral'
				referralDescript=Lan.g(this,"Referral");
			}
			Referral referral;
			string str;
			for(int i=0;i<listRefAttachs.Count;i++) {
				if(!Referrals.TryGetReferral(listRefAttachs[i].ReferralNum,out referral)) {
					continue;
				}
				if(listRefAttachs[i].RefType==ReferralType.RefFrom) {
					str=Lan.g(this,"From");
				}
				else if(listRefAttachs[i].RefType==ReferralType.RefTo) {
					str=Lan.g(this,"To");
				}
				else {
					str=referralDescript;
				}
				str+=" "+Referrals.GetNameFL(referral.ReferralNum)+" <";
				if(referral.EMail==""){
					str+=Lan.g(this,"no email");
				}
				else{
					str+=referral.EMail;
				}
				str+=">";
				menuItem=new ToolStripMenuItem(str,null,menuEmail_Click);
				menuItem.Tag=referral;
				menuEmail.Items.Add(menuItem);
			}
			e.Cancel=false;//filled here: a ContextMenuStrip without items starts its Opening cancelled
		}

		private void menuEmail_Click(object sender,System.EventArgs e) {
			if(((ToolStripMenuItem)sender).Tag==null){
				return;
			}
			LabelSingle labelSingle=new LabelSingle();
			if(((ToolStripMenuItem)sender).Tag.GetType()==typeof(Referral)) {
				Referral referral=(Referral)((ToolStripMenuItem)sender).Tag;
				if(referral.EMail==""){
					return;
					//MsgBox.Show(this,"");
				}
				EmailMessage emailMessage=new EmailMessage();
				emailMessage.PatNum=PatNumCur;
				Patient patient=Patients.GetPat(PatNumCur);
				emailMessage.ToAddress=referral.EMail;//pat.Email;
				EmailAddress emailAddress=EmailAddresses.GetByClinic(patient.ClinicNum);
				emailAddress=EmailAddresses.OverrideSenderAddressClinical(emailAddress,patient.ClinicNum);
				emailMessage.FromAddress=emailAddress.GetFrom();
				emailMessage.Subject=Lan.g(this,"RE: ")+patient.GetNameFL();
				emailMessage.MsgType=EmailMessageSource.Manual;
				using FormEmailMessageEdit formEmailMessageEdit=new FormEmailMessageEdit(emailMessage,emailAddress);
				formEmailMessageEdit.IsNew=true;
				formEmailMessageEdit.ShowDialog();
				if(formEmailMessageEdit.DialogResult==DialogResult.OK) {
					RefreshCurrentModule();
				}
			}
		}

		private void toolButCommlog_Click() {
			if(Plugins.HookMethod(this,"FormOpenDental.OnCommlog_Click",PatNumCur)) {
				return;
			}
			//FB-2d-2: beside the program; several new commlogs may be open. The module refreshes when it closes, if it still shows the patient.
			long patNumCommlog=PatNumCur;
			BesideProgramWindows.ShowCommlog(_patientWindows,GetNewCommlog(),isSaved => {
				if(isSaved && !IsDisposed && PatNumCur==patNumCommlog) {
					RefreshCurrentModule();
				}
			},doOmitDefaults:PrefC.GetBool(PrefName.EnterpriseCommlogOmitDefaults));
		}

		///<summary>This is a helper method to get a new commlog object for the commlog tool bar buttons.</summary>
		private Commlog GetNewCommlog() {
			Commlog commlog=new Commlog();
			commlog.PatNum=PatNumCur;
			commlog.CommDateTime=DateTime.Now;
			commlog.CommType=Commlogs.GetTypeAuto(CommItemTypeAuto.MISC);
			commlog.Mode_=CommItemMode.Phone;
			commlog.SentOrReceived=CommSentOrReceived.Received;
			commlog.UserNum=Security.CurUser.UserNum;
			commlog.IsNew=true;
			return commlog;
		}

		private void toolButLetter_Click() {
			FrmSheetPicker frmSheetPicker=new FrmSheetPicker();
			frmSheetPicker.SheetType=SheetTypeEnum.PatientLetter;
			frmSheetPicker.ShowDialog();
			if(!frmSheetPicker.IsDialogOK){
				return;
			}
			SheetDef sheetDef=frmSheetPicker.ListSheetDefsSelected[0];
			Sheet sheet=SheetUtil.CreateSheet(sheetDef,PatNumCur);
			SheetParameter.SetParameter(sheet,"PatNum",PatNumCur);
			if(SheetDefs.ContainsGrids(sheetDef,"ProcsWithFee","ProcsNoFee")) {
				using FormSheetProcSelect formSheetProcSelect=new FormSheetProcSelect();
				formSheetProcSelect.PatNum=PatNumCur;
				formSheetProcSelect.ShowDialog();
				if(formSheetProcSelect.DialogResult==DialogResult.OK) {
					SheetParameter.SetParameter(sheet,"ListProcNums",formSheetProcSelect.ListProcNumsSelected);
				}
			}
			if(!SheetUtilL.SetApptProcParamsForSheet(sheet,sheetDef,PatNumCur) || !FormOpenL.TryFill(sheet)) {
				return;
			}
			SheetUtil.CalculateHeights(sheet);
			FormSheetFillEdit.ShowForm(sheet,FormSheetFillEdit_FormClosing);
		}

		private void menuLetter_Popup(object sender,CancelEventArgs e) {
			menuLetter.Items.Clear();
			ToolStripMenuItem menuItem;
			menuItem=new ToolStripMenuItem(Lan.g(this,"Merge"),null,menuLetter_Click);
			menuItem.Tag="Merge";
			menuLetter.Items.Add(menuItem);
			//menuItem=new ToolStripMenuItem(Lan.g(this,"Stationery"),null,menuLetter_Click);
			//menuItem.Tag="Stationery";
			//menuLetter.Items.Add(menuItem);
			menuLetter.Items.Add("-");
			//Referrals---------------------------------------------------------------------------------------
			menuItem=new ToolStripMenuItem(Lan.g(this,"Referrals:"));
			menuItem.Tag=null;
			menuLetter.Items.Add(menuItem);
			string referralDescript=DisplayFields.GetForCategory(DisplayFieldCategory.PatientInformation)
				.FirstOrDefault(x => x.InternalName=="Referrals")?.Description;
			if(string.IsNullOrWhiteSpace(referralDescript)) {//either not displaying the Referral field or no description entered, default to 'Referral'
				referralDescript=Lan.g(this,"Referral");
			}
			List<RefAttach> listRefAttaches=RefAttaches.Refresh(PatNumCur);
			Referral referral;
			string str;
			for(int i=0;i<listRefAttaches.Count;i++) {
				if(!Referrals.TryGetReferral(listRefAttaches[i].ReferralNum,out referral)) {
					continue;
				}
				if(listRefAttaches[i].RefType==ReferralType.RefFrom) {
					str=Lan.g(this,"From");
				}
				else if(listRefAttaches[i].RefType==ReferralType.RefTo) {
					str=Lan.g(this,"To");
				}
				else {
					str=referralDescript;
				}
				str+=" "+Referrals.GetNameFL(referral.ReferralNum);
				menuItem=new ToolStripMenuItem(str,null,menuLetter_Click);
				menuItem.Tag=referral;
				menuLetter.Items.Add(menuItem);
			}
			e.Cancel=false;//filled here: a ContextMenuStrip without items starts its Opening cancelled
		}

		private void menuLetter_Click(object sender,System.EventArgs e) {
			if(((ToolStripMenuItem)sender).Tag==null) {
				return;
			}
			Patient patient=Patients.GetPat(PatNumCur);
			if(((ToolStripMenuItem)sender).Tag.GetType()==typeof(string)) {
				if(((ToolStripMenuItem)sender).Tag.ToString()=="Merge") {
					using FormLetterMerges formLetterMerges=new FormLetterMerges(patient);
					formLetterMerges.ShowDialog();
				}
				//if(((ToolStripMenuItem)sender).Tag.ToString()=="Stationery") {
				//	FormCommunications.PrintStationery(pat);
				//}
			}
			if(((ToolStripMenuItem)sender).Tag.GetType()==typeof(Referral)) {
				Referral referral=(Referral)((ToolStripMenuItem)sender).Tag;
				FrmSheetPicker frmSheetPicker=new FrmSheetPicker();
				frmSheetPicker.SheetType=SheetTypeEnum.ReferralLetter;
				frmSheetPicker.ShowDialog();
				if(!frmSheetPicker.IsDialogOK){
					return;
				}
				SheetDef sheetDef=frmSheetPicker.ListSheetDefsSelected[0];
				Sheet sheet=SheetUtil.CreateSheet(sheetDef,PatNumCur);
				SheetParameter.SetParameter(sheet,"PatNum",PatNumCur);
				SheetParameter.SetParameter(sheet,"ReferralNum",referral.ReferralNum);
				ToothChartFacts toothChartFacts=null;
				if(!FormOpenL.TryReadStored(() => toothChartFacts=OpenPmsDentalBusiness.Api.ImagesArea.LetterToothCharts.Read(sheetDef,PatNumCur))) {//READS-FORMS
					return;
				}
				OpenPmsDentalBusiness.Api.ImagesArea.LetterToothCharts.SetParameters(sheet,sheetDef,PatNumCur,sheet.DateTimeSheet,toothChartFacts,
					(listProcedures,facts) => SheetPrinting.GetToothChartHelper(PatNumCur,false,listProceduresFilteredOverride:listProcedures,toothChartFacts:facts));
				if(SheetDefs.ContainsGrids(sheetDef,"ProcsWithFee","ProcsNoFee")) {
					using FormSheetProcSelect formSheetProcSelect=new FormSheetProcSelect();
					formSheetProcSelect.PatNum=PatNumCur;
					formSheetProcSelect.ShowDialog();
					if(formSheetProcSelect.DialogResult==DialogResult.OK) {
						SheetParameter.SetParameter(sheet,"ListProcNums",formSheetProcSelect.ListProcNumsSelected);
					}
				}
				if(!SheetUtilL.SetApptProcParamsForSheet(sheet,sheetDef,PatNumCur) || !FormOpenL.TryFill(sheet)) {
					return;
				}
				SheetUtil.CalculateHeights(sheet);
				FormSheetFillEdit.ShowForm(sheet,FormSheetFillEdit_FormClosing);
			}
		}


		/// <summary>Event handler for closing FormSheetFillEdit when it is non-modal.</summary>
		private void FormSheetFillEdit_FormClosing(object sender,FormClosingEventArgs e) {
			if(((FormSheetFillEdit)sender).DialogResult==DialogResult.OK || ((FormSheetFillEdit)sender).DidChangeSheet) {
				RefreshCurrentModule();
			}
		}

		private void toolButForm_Click() {
			using FormPatientForms formPatientForms=new FormPatientForms();
			formPatientForms.PatNum=PatNumCur;
			formPatientForms.ShowDialog();
			//always refresh, especially to get the titlebar right after an import.
			Patient patient=Patients.GetPat(PatNumCur);
			RefreshCurrentModule(docNum:formPatientForms.DocNum);
			FillPatientButton(patient);
		}

		private void toolButTasks_Click(){
			using FormTaskListSelect formTaskListSelect=new FormTaskListSelect(TaskObjectType.Patient);
			formTaskListSelect.Location=new Point(50,50);
			formTaskListSelect.Text=Lan.g(formTaskListSelect,"Add Task")+" - "+formTaskListSelect.Text;
			formTaskListSelect.ShowDialog();
			if(formTaskListSelect.DialogResult!=DialogResult.OK) {
				return;
			}
			Task task=new Task();
			task.TaskListNum=-1;//don't show it in any list yet.
			Tasks.InsertForEdit(task);
			Task taskOld=task.Copy();
			task.KeyNum=PatNumCur;
			task.ObjectType=TaskObjectType.Patient;
			task.TaskListNum=formTaskListSelect.ListSelectedLists[0];
			task.UserNum=Security.CurUser.UserNum;
			FormTaskEdit formTaskEdit=new FormTaskEdit(task,taskOld);
			formTaskEdit.IsNew=true;
			formTaskEdit.Show();
		}

		private void menuTask_Popup(object sender,CancelEventArgs e) {
			menuItemTaskNewForUser.Text=Lan.g(this,"for")+" "+Security.CurUser.UserName;
			menuItemTaskReminders.Text=Lan.g(this,"Reminders");
			int reminderTaskNewCount=GetNewReminderTaskCount();
			if(reminderTaskNewCount > 0) {
				menuItemTaskReminders.Text+=" ("+reminderTaskNewCount+")";
			}
			if(PrefC.GetBool(PrefName.TasksUseRepeating)) {
				menuItemTaskReminders.Visible=false;
			}
			else { 
				menuItemTaskReminders.Visible=true;
			}
			int otherTaskCount=(_listTaskNumsNormal!=null)?_listTaskNumsNormal.Count:0;
			if(otherTaskCount > 0) {
				menuItemTaskNewForUser.Text+=" ("+otherTaskCount+")";
			}			
		}

		private void RefreshTasksNotification() {
			if(_toolBarButtonTask==null) {
				return;
			}
			Logger.LogToPath("",LogPath.Signals,LogPhase.Start);
			int otherTaskCount=(_listTaskNumsNormal!=null)?_listTaskNumsNormal.Count:0;
			int totalTaskCount=GetNewReminderTaskCount()+otherTaskCount;
			string notificationText="";
			if(totalTaskCount > 0) {
				notificationText=Math.Min(totalTaskCount,99).ToString();
			}
			if(notificationText!=_toolBarButtonTask.NotificationText) {
				_toolBarButtonTask.NotificationText=notificationText;
				ToolBarMain.Invalidate(_toolBarButtonTask.Bounds);//Cause the notification text on the Task button to update as soon as possible.
			}
			Logger.LogToPath("",LogPath.Signals,LogPhase.End);
		}

		private int GetNewReminderTaskCount() {
			if(_listTasksReminders==null) {
				return 0;
			}
			//Mimics how checkNew is set in FormTaskEdit.
			if(PrefC.GetBool(PrefName.TasksNewTrackedByUser)) {//Per definition of task.IsUnread.
				return _listTasksReminders.FindAll(x => x.IsUnread && x.DateTimeEntry<=DateTime.Now).Count;
			}
			return _listTasksReminders.FindAll(x => x.TaskStatus==TaskStatusEnum.New && x.DateTimeEntry<=DateTime.Now).Count;
		}

		private void menuItemTaskNewForUser_Click(object sender,EventArgs e) {
			controlManage.LaunchTaskWindow(UserControlTasksTab.ForUser);//Set the tab to the "for [User]" tab.
		}

		private void menuItemTaskReminders_Click(object sender,EventArgs e) {
			controlManage.LaunchTaskWindow(UserControlTasksTab.Reminders);//Set the tab to the "Reminders" tab
		}

		private delegate void ToolBarMainClick(long patNum);

		private void toolButLabel_Click() {
			//The reason we are using a delegate and BeginInvoke() is because of a Microsoft bug that causes the Print Dialog window to not be in focus			
			//when it comes from a toolbar click.
			//https://social.msdn.microsoft.com/Forums/windows/en-US/681a50b4-4ae3-407a-a747-87fb3eb427fd/first-mouse-click-after-showdialog-hits-the-parent-form?forum=winforms
			ToolBarMainClick toolClick=LabelSingle.PrintPat;
			this.BeginInvoke(toolClick,PatNumCur);
		}

		private void menuLabel_Popup(object sender,CancelEventArgs e) {
			menuLabel.Items.Clear();
			ToolStripMenuItem menuItem;
			List<SheetDef> listSheetDefsLabel=SheetDefs.GetCustomForType(SheetTypeEnum.LabelPatient);
			if(listSheetDefsLabel.Count==0){
				menuItem=new ToolStripMenuItem(Lan.g(this,"LName, FName, Address"),null,menuLabel_Click);
				menuItem.Tag="PatientLFAddress";
				menuLabel.Items.Add(menuItem);
				//CHART-PATNUM: Name, ChartNumber is not offered; Name, PatNum prints the patient number
				menuItem=new ToolStripMenuItem(Lan.g(this,"Name, PatNum"),null,menuLabel_Click);
				menuItem.Tag="PatientLFPatNum";
				menuLabel.Items.Add(menuItem);
				menuItem=new ToolStripMenuItem(Lan.g(this,"Radiograph"),null,menuLabel_Click);
				menuItem.Tag="PatRadiograph";
				menuLabel.Items.Add(menuItem);
			}
			else{
				for(int i=0;i<listSheetDefsLabel.Count;i++) {
					menuItem=new ToolStripMenuItem(listSheetDefsLabel[i].Description,null,menuLabel_Click);
					menuItem.Tag=listSheetDefsLabel[i];
					menuLabel.Items.Add(menuItem);
				}
			}
			menuLabel.Items.Add("-");
			//Carriers---------------------------------------------------------------------------------------
			Family family=Patients.GetFamily(PatNumCur);
			//Received multiple bug submissions where CurPatNum==0, even though this toolbar button should not be enabled when no patient is selected.
			if(family.ListPats!=null && family.ListPats.Length>0) {
				List <PatPlan> listPatPlans=PatPlans.Refresh(PatNumCur);
				List<InsSub> listInsSubs=InsSubs.RefreshForFam(family);
				List<InsPlan> listInsPlans=InsPlans.RefreshForSubList(listInsSubs);
				Carrier carrier;
				InsPlan insPlan;
				InsSub insSub;
				for(int i=0;i<listPatPlans.Count;i++) {
					insSub=InsSubs.GetSub(listPatPlans[i].InsSubNum,listInsSubs);
					insPlan=InsPlans.GetPlan(insSub.PlanNum,listInsPlans);
					carrier=Carriers.GetCarrier(insPlan.CarrierNum);
					menuItem=new ToolStripMenuItem(carrier.CarrierName,null,menuLabel_Click);
					menuItem.Tag=carrier;
					menuLabel.Items.Add(menuItem);
				}
				menuLabel.Items.Add("-");
			}
			//Referrals---------------------------------------------------------------------------------------
			menuItem=new ToolStripMenuItem(Lan.g(this,"Referrals:"));
			menuItem.Tag=null;
			menuLabel.Items.Add(menuItem);
			string referralDescript=DisplayFields.GetForCategory(DisplayFieldCategory.PatientInformation)
				.FirstOrDefault(x => x.InternalName=="Referrals")?.Description;
			if(string.IsNullOrWhiteSpace(referralDescript)) {//either not displaying the Referral field or no description entered, default to 'Referral'
				referralDescript=Lan.g(this,"Referral");
			}
			List<RefAttach> listRefAttaches=RefAttaches.Refresh(PatNumCur);
			Referral referral;
			string str;
			for(int i=0;i<listRefAttaches.Count;i++){
				if(!Referrals.TryGetReferral(listRefAttaches[i].ReferralNum,out referral)) {
					continue;
				}
				if(listRefAttaches[i].RefType==ReferralType.RefFrom) {
					str=Lan.g(this,"From");
				}
				else if(listRefAttaches[i].RefType==ReferralType.RefTo) {
					str=Lan.g(this,"To");
				}
				else {
					str=referralDescript;
				}
				str+=" "+Referrals.GetNameFL(referral.ReferralNum);
				menuItem=new ToolStripMenuItem(str,null,menuLabel_Click);
				menuItem.Tag=referral;
				menuLabel.Items.Add(menuItem);
			}
			e.Cancel=false;//filled here: a ContextMenuStrip without items starts its Opening cancelled
		}

		private void menuLabel_Click(object sender,System.EventArgs e) {
			if(((ToolStripMenuItem)sender).Tag==null) {
				return;
			}
			//LabelSingle label=new LabelSingle();
			if(((ToolStripMenuItem)sender).Tag.GetType()==typeof(string)){
				if(((ToolStripMenuItem)sender).Tag.ToString()=="PatientLFAddress"){
					LabelSingle.PrintPatientLFAddress(PatNumCur);
				}
				if(((ToolStripMenuItem)sender).Tag.ToString()=="PatientLFChartNumber") {
					LabelSingle.PrintPatientLFChartNumber(PatNumCur);
				}
				if(((ToolStripMenuItem)sender).Tag.ToString()=="PatientLFPatNum") {
					LabelSingle.PrintPatientLFPatNum(PatNumCur);
				}
				if(((ToolStripMenuItem)sender).Tag.ToString()=="PatRadiograph") {
					LabelSingle.PrintPatRadiograph(PatNumCur);
				}
			}
			else if(((ToolStripMenuItem)sender).Tag.GetType()==typeof(SheetDef)){
				LabelSingle.PrintCustomPatient(PatNumCur,(SheetDef)((ToolStripMenuItem)sender).Tag);
			}
			else if(((ToolStripMenuItem)sender).Tag.GetType()==typeof(Carrier)){
				Carrier carrier=(Carrier)((ToolStripMenuItem)sender).Tag;
				LabelSingle.PrintCarrier(carrier.CarrierNum);
			}
			else if(((ToolStripMenuItem)sender).Tag.GetType()==typeof(Referral)) {
				Referral referral=(Referral)((ToolStripMenuItem)sender).Tag;
				LabelSingle.PrintReferral(referral.ReferralNum);
			}
		}

		private void toolButPopups_Click() {
			using FormPopupsForFam formPopupsForFam=new FormPopupsForFam(_listPopupEvents);
			formPopupsForFam.PatientCur=OpenPmsDentalBusiness.Api.PatientsArea.FamilyPopupList.IsOn ? new Patient { PatNum=PatNumCur } : Patients.GetPat(PatNumCur);//READS-CLINICAL
			formPopupsForFam.ShowDialog();
		}

		//private void toolButMouseWatcher_Click() {
		//	if(MouseWatcher.IsRunning) {
		//		MouseWatcher.Stop();
		//		ToolBarMain.Buttons["MouseWatcher"].IsRed=false;
		//	}
		//	else {
		//		MouseWatcher.Start(forceStart:true);
		//		ToolBarMain.Buttons["MouseWatcher"].IsRed=true;
		//	}
		//}
		#endregion ToolBar

		#region SMS Text Messaging
		///<summary>Called from the text message button and the right click context menu for an appointment. Returns true if the message was sent successfully.</summary>
		private bool toolButTxtMsg_Click(long patNum,string startingText="") {
			if(IsCrmTextingAvailable()) {
				return OpenCrmPatientText(patNum,startingText);//CRM-2: the patient's Communication window with Send a text (FormOpenDentalCrm.cs)
			}
			if(patNum==0) {
				using FormTxtMsgEdit formTxtMsgEdit=new FormTxtMsgEdit();
				formTxtMsgEdit.Message=startingText;
				formTxtMsgEdit.PatNum=0;
				formTxtMsgEdit.ShowDialog();
				if(formTxtMsgEdit.DialogResult==DialogResult.OK) {
					RefreshCurrentModule();
					return true;
				}
				return false;
			}
			if(!Security.IsAuthorized(EnumPermType.TextMessageSend)) {//before the question, so nothing is changed for a text that cannot be sent
				return false;
			}
			Patient patient=Patients.GetPat(patNum);
			bool updateTextYN=false;
			if(patient.TxtMsgOk==YN.No){
				if(MsgBox.Show(this,MsgBoxButtons.YesNo,"This patient is marked to not receive text messages. "
					+"Would you like to mark this patient as okay to receive text messages?")) 
				{
					updateTextYN=true;
				}
				else {
					return false;
				}
			}
			if(patient.TxtMsgOk==YN.Unknown && PrefC.GetBool(PrefName.TextMsgOkStatusTreatAsNo)){
				if(MsgBox.Show(this,MsgBoxButtons.YesNo,"This patient might not want to receive text messages. "
					+"Would you like to mark this patient as okay to receive text messages?")) 
				{
					updateTextYN=true;
				}
				else {
					return false;
				}
			}
			if(updateTextYN) {
				if(!Security.IsAuthorized(EnumPermType.PatientEdit)) {//as PatientL.CheckPatientTextingAllowed
					return false;
				}
				Patient patientOld=patient.Copy();
				patient.TxtMsgOk=YN.Yes;
				if(!SetupListsL.TrySave(() => Patients.Update(patient,patientOld),patient,patientOld)) {
					return false;
				}
				Patients.InsertAddressChangeSecurityLogEntry(patientOld,patient);// track change in securitylog for TxtOK Field
			}
			using FormTxtMsgEdit formTxtMsgEdit2=new FormTxtMsgEdit();
			formTxtMsgEdit2.Message=startingText;
			formTxtMsgEdit2.PatNum=patNum;
			formTxtMsgEdit2.WirelessPhone=patient.WirelessPhone;
			formTxtMsgEdit2.YNTxtMsgOk=patient.TxtMsgOk;
			formTxtMsgEdit2.ShowDialog();
			if(formTxtMsgEdit2.DialogResult==DialogResult.OK) {
				RefreshCurrentModule();
				return true;
			}
			return false;
		}

		#endregion SMS Text Messaging

		#region Clinics
		private void RefreshMenuClinics() {
			_menuItemClinicsMain.DropDown.Items.Clear();
			List<Clinic> listClinics=Clinics.GetForUserod(Security.CurUser);
			if(listClinics.Count<30) { //This number of clinics will fit in a 990x735 form.
				MenuItemOD menuItem;
				if(!Security.CurUser.ClinicIsRestricted) {
					menuItem=new MenuItemOD(Lan.g(this,"Headquarters"),menuClinic_Click);
					menuItem.Tag=new Clinic();//Having a ClinicNum of 0 will make OD act like 'Headquarters'.  This allows the user to see unassigned appt views, all operatories, etc.
					if(Clinics.ClinicNum==0) {
						menuItem.Checked=true;
					}
					
					_menuItemClinicsMain.Add(menuItem);
					_menuItemClinicsMain.AddSeparator();
				}
				for(int i=0;i<listClinics.Count;i++) {
					menuItem=new MenuItemOD(listClinics[i].Abbr,menuClinic_Click);
					menuItem.Tag=listClinics[i];
					if(Clinics.ClinicNum==listClinics[i].ClinicNum) {
						menuItem.Checked=true;
					}
					_menuItemClinicsMain.Add(menuItem);
				}
			}
			else {//too many clinics to put in a menu drop down
				_menuItemClinicsMain.Click-=menuClick_OpenPickList;
				_menuItemClinicsMain.Click+=menuClick_OpenPickList;
			}
			RefreshLocalData(InvalidType.Views,//fills apptviews, sets the view, and then calls ContrAppt.ModuleSelected
				InvalidType.ToolButsAndMounts);//because program link buttons can be shown/hidden by clinic
			if(!controlAppt.Visible) {
				RefreshCurrentModule();//calls ModuleSelected of the current module, don't do this if ContrAppt2 is visible since it was just done above
			}
			moduleBar.RefreshButtons();
			CheckAlerts();
		}

		private void menuClick_OpenPickList(object sender,EventArgs e) {
			using FormClinics formClinics=new FormClinics();
			formClinics.IsSelectionMode=true;
			if(!Security.CurUser.ClinicIsRestricted) {
				formClinics.DoIncludeHQInList=true;
			}
			formClinics.ShowDialog();
			if(formClinics.DialogResult!=DialogResult.OK) {
				return;
			}
			if(formClinics.ClinicNumSelected==0) {//'Headquarters' was selected.
				RefreshCurrentClinic(new Clinic());
				return;
			}
			Clinic clinic=Clinics.GetFirstOrDefault(x => x.ClinicNum==formClinics.ClinicNumSelected);
			if(clinic!=null) { //Should never be null because the clinic should always be in the list
				RefreshCurrentClinic(clinic);
			}
			CheckAlerts();
		}

		///<summary>This is will set Clinics.ClinicNum and refresh the current module.</summary>
		private void menuClinic_Click(object sender,System.EventArgs e) {
			if(sender.GetType()!=typeof(MenuItemOD) && ((MenuItemOD)sender).Tag!=null) {
				return;
			}
			Clinic clinic=(Clinic)((MenuItemOD)sender).Tag;
			RefreshCurrentClinic(clinic);
		}

		///<summary>This is used to set Clinics.ClinicNum and refreshes the current module.</summary>
		private void RefreshCurrentClinic(Clinic clinic) {
			bool isChangingClinic=(Clinics.ClinicNum!=clinic.ClinicNum);
			Clinics.SetClinicNum(clinic.ClinicNum);
			Text=PatientL.GetMainTitle(Patients.GetPat(PatNumCur),Clinics.ClinicNum);
			if(PrefC.GetBool(PrefName.AppointmentClinicTimeReset)) {
				controlAppt.ModuleSelected(DateTime.Today);
				//this actually refreshes the module, which is possibly different behavior than before the overhaul.
				//Alternatively, we might check to see of that module is selected first.
			}
			RefreshMenuClinics();
			if(isChangingClinic) {
				_listTaskNumsNormal=null;//Will cause task preprocessing to run again.
				_listTasksReminders=null;//Will cause task preprocessing to run again.
				UserControlTasks.ResetGlobalTaskFilterTypesToDefaultAllInstances();
				UserControlTasks.RefreshTasksForAllInstances(null);//Refresh tasks so any filter changes are applied immediately.
				//In the future this may need to be enhanced to also consider refreshing other clinic specific features
				RefreshMenuReports();
				LayoutToolBar();
				FillPatientButton(Patients.GetPat(PatNumCur));//Need to do this also for disabling of buttons when no pat is selected.
			}
		}
		#endregion Clinics

		#region Signals
		///<summary>This is called when any local data becomes outdated.  It's purpose is to tell the other computers to update certain local data.</summary>
		private void DataValid_BecameInvalid(OpenPmsDental.ValidEventArgs e) {
			string suffix=Lan.g(nameof(Cache),"Refreshing Caches")+": ";
			ODEvent.Fire(ODEventType.Cache,suffix);
			if(e.OnlyLocal) {//Currently used after doing a restore from FormBackup so that the local cache is forcefully updated.
				ODEvent.Fire(ODEventType.Cache,suffix+Lan.g(nameof(Cache),"PrefsStartup"));
				if(!PrefsStartup()){//??
					return;
				}
				ODEvent.Fire(ODEventType.Cache,suffix+Lan.g(nameof(Cache),"AllLocal"));
				RefreshLocalData(InvalidType.AllLocal);//does local computer only
				return;
			}
			if(!e.ITypes.Contains(InvalidType.Appointment) //local refresh for dates is handled within ContrAppt, not here
				&& !e.ITypes.Contains(InvalidType.Task)//Tasks are not "cached" data.
				&& !e.ITypes.Contains(InvalidType.TaskPopup))
			{
				RefreshLocalData(e.ITypes);//does local computer
			}
			if(e.ITypes.Contains(InvalidType.Task) || e.ITypes.Contains(InvalidType.TaskPopup)) {
				Plugins.HookAddCode(this,"FormOpenDental.DataValid_BecameInvalid_taskInvalidTypes");
				if(controlChart?.Visible??false) {
					ODEvent.Fire(ODEventType.Cache,suffix+Lan.g(nameof(Cache),"Chart Module"));
					controlChart.ModuleSelected(PatNumCur);
				}
				return;//All task signals should already be sent. Sending more Task signals here would cause unnecessary refreshes.
			}
			if(e.IsSignalSent || OpenPmsDentalBusiness.Api.EventSignals.IsOn()) {//MA-ROUTE-2: the OpenPMS API signals what it saved.
				return;
			}
			ODEvent.Fire(ODEventType.Cache,suffix+Lan.g(nameof(Cache),"Inserting Signals"));
			for(int i=0;i<e.ITypes.Length;i++) {
				if(OpenPmsDentalBusiness.Api.SetupLists.SetupListSignals.IsSentByApi(e.ITypes[i])) {//MA-ROUTE-1: this computer alone reads the list again
					continue;
				}
				Signalod signalod=new Signalod();
				signalod.IType=e.ITypes[i];
				switch(e.ITypes[i]) {
					case InvalidType.Task:
					case InvalidType.TaskPopup:
						signalod.FKey=e.TaskNum;
						signalod.FKeyType=KeyType.Task;
						break;
					case InvalidType.UserOdPrefs:
						signalod.FKey=Security.CurUser?.UserNum??0;
						signalod.FKeyType=KeyType.UserOd;
						break;
				}
				Signalods.Insert(signalod);
			}
		}

		///<summary>Manipulates the current lightSignalGrid1 control based on the SigMessages passed in. Pass in a null list in order to simply refresh the lightSignalGrid1 control in its current state (no database call).</summary>
		private void FillSignalButtons(List<SigMessage> listSigMessages) {
			if(!DoFillSignalButtons()) {
				return;
			}
			if(_arraySigButDefs==null) {
				_arraySigButDefs=SigButDefs.GetByComputer(ODEnvironment.MachineName);
			}
			int maxButton=_arraySigButDefs.Select(x => x.ButtonIndex).DefaultIfEmpty(-1).Max()+1;
			int lightGridHeightOld=lightSignalGrid1.Height;
			int lightGridHeightNew=Math.Min(maxButton*LayoutManager.Scale(25)+1,PanelClient.Height-lightSignalGrid1.Location.Y);
			if(lightGridHeightOld!=lightGridHeightNew) {
				lightSignalGrid1.Visible=false;//"erases" light signal grid that has been drawn on FormOpenDental
				LayoutManager.MoveHeight(lightSignalGrid1,lightGridHeightNew);
				lightSignalGrid1.Visible=true;//re-draws light signal grid to the correct size.
			}
			if(listSigMessages==null) {
				return;//No new SigMessages to process.
			}
			_dateTimeSigMessageShown=listSigMessages.Select(x => x.MessageDateTime).Append(_dateTimeSigMessageShown).Max();
			SigButDef sigButDef;
			int row;
			Color color;
			bool hadErrorPainting=false;
			for(int i=0;i<listSigMessages.Count;i++) {
				if(listSigMessages[i].AckDateTime.Year > 1880) {//process ack
					int buttonIndex=lightSignalGrid1.ProcessAck(listSigMessages[i].SigMessageNum);
					if(buttonIndex!=-1) {
						sigButDef=SigButDefs.GetByIndex(buttonIndex,_arraySigButDefs);
						if(sigButDef!=null) {
							try {
								PaintOnIcon(sigButDef.SynchIcon,Color.White);
							}
							catch(Exception ex) {
								ex.DoNothing();
								hadErrorPainting=true;
							}
						}
					}
				}
				else {//process normal message
					row=0;
					color=Color.White;
					List<SigElementDef> listSigElementDefs=SigElementDefs.GetDefsForSigMessage(listSigMessages[i]);
					for(int j=0;j<listSigElementDefs.Count;j++) {
						if(listSigElementDefs[j].LightRow!=0) {
							row=listSigElementDefs[j].LightRow;
						}
						if(listSigElementDefs[j].LightColor.ToArgb()!=Color.White.ToArgb()) {
							color=listSigElementDefs[j].LightColor;
						}
					}
					if(row!=0 && color!=Color.White) {
						lightSignalGrid1.SetButtonActive(row-1,color,listSigMessages[i]);
						sigButDef=SigButDefs.GetByIndex(row-1,_arraySigButDefs);
						if(sigButDef!=null) {
							try {
								PaintOnIcon(sigButDef.SynchIcon,color);
							}
							catch(Exception ex) {
								ex.DoNothing();
								hadErrorPainting=true;
							}
						}
					}
				}
			}
			if(hadErrorPainting) {
				MessageBox.Show("Error painting on program icon.  Probably too many non-ack'd messages.");
			}
		}

		///<summary>Refreshes the entire lightSignalGrid1 control to the current state according to the database. This is typically used when the program is first starting up or when a signal is processed for a change to the SigButDef cache.</summary>
		private void FillSignalButtons() {
			if(!DoFillSignalButtons()) {
				return;
			}
			List<SigMessage> listSigMessages;
			try {
				listSigMessages=SigMessages.RefreshCurrentButState();//Get the current SigMessages from the database.
			}
			catch(OpenPmsDentalBusiness.Api.ApiException ex) {//a light comes on with the next message
				OpenPmsDentalBusiness.Api.ApiLog.Write("The lights could not be read: "+ex.ToLogLine());
				return;
			}
			FillSignalButtonsAnew(listSigMessages);
		}

		///<summary>listSigMessages: all that are not acknowledged.</summary>
		private void FillSignalButtonsAnew(List<SigMessage> listSigMessages) {
			if(!DoFillSignalButtons()) {
				return;
			}
			_arraySigButDefs=SigButDefs.GetByComputer(ODEnvironment.MachineName);
			lightSignalGrid1.SetButtons(_arraySigButDefs);
			lightSignalGrid1.Visible=(_arraySigButDefs.Length > 0);
			FillSignalButtons(listSigMessages);
		}

		private bool DoFillSignalButtons() {
			if(!Security.IsUserLoggedIn) {
				return false;
			}
			if(!lightSignalGrid1.Visible && Programs.UsingEcwTightOrFullMode()) {//for faster eCW loading
				return false;
			}
			return true;
		}

		///<summary>Pass in the cellNum as 1-based.</summary>
		private void PaintOnIcon(int cellNum,Color color){
			Graphics g;
			if(_bitmapIcon==null){
				_bitmapIcon=new Bitmap(16,16);
				g=Graphics.FromImage(_bitmapIcon);
				g.FillRectangle(new SolidBrush(Color.White),0,0,15,15);
				//horizontal
				g.DrawLine(Pens.Black,0,0,15,0);
				g.DrawLine(Pens.Black,0,5,15,5);
				g.DrawLine(Pens.Black,0,10,15,10);
				g.DrawLine(Pens.Black,0,15,15,15);
				//vertical
				g.DrawLine(Pens.Black,0,0,0,15);
				g.DrawLine(Pens.Black,5,0,5,15);
				g.DrawLine(Pens.Black,10,0,10,15);
				g.DrawLine(Pens.Black,15,0,15,15);
				g.Dispose();
			}
			if(cellNum==0){
				return;
			}
			g=Graphics.FromImage(_bitmapIcon);
			int x=0;
			int y=0;
			switch(cellNum){
				case 1: x=1; y=1; break;
				case 2: x=6; y=1; break;
				case 3: x=11; y=1; break;
				case 4: x=1; y=6; break;
				case 5: x=6; y=6; break;
				case 6: x=11; y=6; break;
				case 7: x=1; y=11; break;
				case 8: x=6; y=11; break;
				case 9: x=11; y=11; break;
			}
			g.FillRectangle(new SolidBrush(color),x,y,4,4);
			IntPtr intPtr=_bitmapIcon.GetHicon();
			Icon icon=Icon.FromHandle(intPtr);
			Icon=(Icon)icon.Clone();
			DestroyIcon(intPtr);
			icon.Dispose();
			g.Dispose();
		}

		[System.Runtime.InteropServices.DllImport("user32.dll",CharSet = CharSet.Auto)]
		extern static bool DestroyIcon(IntPtr handle);

		private void lightSignalGrid1_ButtonClick(object sender,OpenPmsDental.UI.ODLightSignalGridClickEventArgs e) {
			if(e.ActiveSignal!=null) {//user trying to ack an existing light signal
				//Acknowledge all sigmessages in the database which correspond with the button that was just clicked.
				//Only acknowledge sigmessages which have a MessageDateTime prior to the last time we processed signals in the singal timer.
				//This is so that we don't accidentally acknowledge any sigmessages that we are currently unaware of.
				if(TaskCalls.IsOn()) {//MA-ROUTE-TASKS
					if(!SetupListsL.TrySave(() => SigMessages.AckButton(e.ButtonIndex+1,GetDateTimeSigMessagesShown()))) {
						return;
					}
				}
				else {
					SigMessages.AckButton(e.ButtonIndex+1,Signalods.DateTRegularPrioritySignalLastRefreshed);
				}
				//Immediately update the signal button instead of waiting on our instance to process its own signals.
				e.ActiveSignal.AckDateTime=DateTime.Now;
				FillSignalButtons(new List<SigMessage>() { e.ActiveSignal });//Does not run query.
				return;
			}
			if(e.ButtonDef==null || (e.ButtonDef.SigElementDefNumUser==0 && e.ButtonDef.SigElementDefNumExtra==0 && e.ButtonDef.SigElementDefNumMsg==0)) {
				return;//There is no signal to send.
			}
			//user trying to send a signal
			SigMessage sigMessage=new SigMessage();
			sigMessage.SigElementDefNumUser=e.ButtonDef.SigElementDefNumUser;
			sigMessage.SigElementDefNumExtra=e.ButtonDef.SigElementDefNumExtra;
			sigMessage.SigElementDefNumMsg=e.ButtonDef.SigElementDefNumMsg;
			SigElementDef sigElementDefUser=SigElementDefs.GetElementDef(e.ButtonDef.SigElementDefNumUser);
			if(sigElementDefUser!=null) {
				sigMessage.ToUser=sigElementDefUser.SigText;
			}
			if(TaskCalls.IsOn()) {//MA-ROUTE-TASKS: the API writes the signal
				if(SetupListsL.TrySave(() => SigMessages.Insert(sigMessage))) {
					FillSignalButtons(new List<SigMessage>() { sigMessage });
				}
				return;
			}
			SigMessages.Insert(sigMessage);
			FillSignalButtons(new List<SigMessage>() { sigMessage });//Does not run query.
			//Let the other computers in the office know to refresh this specific light.
			Signalod signalod=new Signalod();
			signalod.IType=InvalidType.SigMessages;
			signalod.FKeyType=KeyType.SigMessage;
			signalod.FKey=sigMessage.SigMessageNum;
			Signalods.Insert(signalod);
		}

		private void timerTimeIndic_Tick(object sender,System.EventArgs e) {
			//every minute:
			if(WindowState!=FormWindowState.Minimized && controlAppt.Visible) {
				controlAppt.TickRefresh();
			}
		}

		///<summary>Helper method to check if we need to start or stop preprocessing signals</summary>
		private bool IsWorkStationActive() {
			int sigInactiveMin=PrefC.GetInt(PrefName.SignalInactiveMinutes);
			if(sigInactiveMin==0) {
				return true;
			}
			DateTime dateTimeToSignalInactive=Security.DateTimeLastActivity+CodeBase.ODTimeSpan.FromMinutes(sigInactiveMin);
			if(DateTime.Now > dateTimeToSignalInactive) {
				return false;
			}
			return true;
		}

		///<summary>Usually set at 4 to 6 second intervals.</summary>
		private void timerSignals_Tick(object sender,System.EventArgs e) {
			try {
				SignalsTick();
			}
			catch(Exception ex) {
				SignalsTickExceptionHandler(ex);
			}
		}

		///<summary>Processes signals.</summary>
		private void SignalsTick(bool isAllInvalidTypes=true) {
			try {
				Logger.LogToPath("",LogPath.Signals,LogPhase.Start);
				//This checks if any forms are open that make us want to continue processing signals even if inactive. Currently only FormTerminal.
				//Then check if we're inactive and if so, pause regular signal processing and set the private shutdown signal check variable
				//this gets checked frequently, with each tick.
				if(Application.OpenForms.OfType<FormTerminal>().Count()==0 && !IsWorkStationActive()) {
					_onlyProcessHighPrioritySignals=true;
				}
				if(Security.CurUser==null || !Userods.GetIsCacheAllowed()) {
					//User must be at the log in screen or resetting their password, so no need to process signals. We will need to look for shutdown signals since the last refreshed time when the user attempts to log in. 'Userods.GetIsCacheAllowed()' is used to detect edge case when a User is logged in, but is resetting their password so none of the caches are loaded yet.
					_onlyProcessHighPrioritySignals=true;
				}
				//If signal processing was paused due to inactivity or due to Security.CurUser being null (i.e. login screen visible)
				//and we are now going to process signals again, we need to set _hasSignalProcessingPaused to false
				//If a user signed in, but is resetting their password, Userods.GetIsCacheAllowed() will result in false,
				//check it here to determine if we're returning to processing all signals from that case.
				if(_onlyProcessHighPrioritySignals && IsWorkStationActive() && Security.CurUser!=null && Userods.GetIsCacheAllowed()) {
					string errorMsg;
					//When trying to start signal processing back up again, we will shut down OD if:
					//1. there is a mismatch between the current software version and the program version stored in the db (ProgramVersion pref)
					//2. the UpdateInProgressOnComputerName pref is set (regardless of whether or not the computer name matches this machine name)
					//3. the CorruptedDatabase flag is set
					if(OpenPmsDentalBusiness.Api.ApiRouting.IsReadOn()) {
						//READS-L5: ProgramGate asks the API the same, before the event stream is opened for the user who is back.
					}
					else if(!IsDbConnectionSafe(out errorMsg,out bool isNewBuildPublished)) {//The version guard runs in Debug builds too; the release comparison inside is Release only.
						timerSignals.Stop();
						if(isNewBuildPublished) {
							//UPDATE-CHECK (owner, 2026-12-12): the computer was idle, so nobody's work is open: it updates without asking, as at startup
							//(PrefL.PullPublishedRelease decides as startup does). The copier ends this program and starts the new one; if it did not
							//start, the program ends as before.
							this.Invoke(() => PrefL.PullPublishedRelease(isSilent:false));
						}
						if(isNewBuildPublished && SignedReleasesOnly.IsOn && IsDbConnectionSafe(out _,out _)) {
							this.Invoke(timerSignals.Start);//a release that this computer may not install: the program goes on in its own
							return;
						}
						MessageBox.Show(this,errorMsg);
						ProcessKillCommand();
						return;
					}
					_onlyProcessHighPrioritySignals=false;
				}
			}
			catch {
				//Currently do nothing.
			}
			#region Task Preprocessing
			if(!_onlyProcessHighPrioritySignals){
				PreprocessForTasks();
			}
			#endregion Task Preprocessing
			if(OpenPmsDentalBusiness.Api.EventSignals.IsOn()) {//READS-SIGNALS: the events tell it, and nothing is asked of the database
				_eventSignals?.Tick();
				return;
			}
			//Signal Processing
			timerSignals.Stop();
			Action<bool> actionOnShutdown=(value) => this.Invoke(() => InitiateShutdown(value));
			GetAndProcessSignals(
				actionOnShutdown,
				(listODForms,listSignals) => {
					//Synchronize the thread static Security.CurUser on the main thread if the Userod cache was refreshed.
					if(listSignals.Any(x => x.IType.In(InvalidType.Security,InvalidType.AllLocal))) {
						this.Invoke(()=>{
							try {
								Security.SyncCurUser();
							}
							catch(Exception ex) {
								string message = "SignalsTick SyncCurUser: " + MiscUtils.GetExceptionText(ex);
								Logger.LogToPath(message,LogPath.Signals,LogPhase.Unspecified);
							}
						});
					}
					//Make a shallow copy of the list of forms that cannot be manipulated while looping through it.
					List<FormODBase> listFormODBases=new List<FormODBase>(listODForms);
					//Broadcast to all subscribed signal processors.
					this.Invoke(() => {
						for(int i=0;i<listFormODBases.Count;i++) {
							try{
								listFormODBases[i].ProcessSignals(listSignals);
							}
							catch(Exception ex) {
								string message = "ODForm.ProcessSignals Exception: " + MiscUtils.GetExceptionText(ex);
								Logger.LogToPath(message,LogPath.Signals,LogPhase.Unspecified,listFormODBases[i].GetType().Name);
							}
						}
					});
				},
				() => {
					//For Middle Tier users, it is possible that the processing of signals just failed due to a credential validation failure.
					//E.g. When a user has two instances of Open Dental open and they change the password in one of them.
					//Therefore, we do not want to start up the signal timer if there was a login failure.
					//The signal timer will start back up once RemotingClient.HasLoginFailed has been set back to false (valid log in attempt).
					if(!RemotingClient.HasLoginFailed) {
						this.Invoke(timerSignals.Start);//Either not a ClientWeb instance or the credentials are still valid, continue processing signals.
					}
				},
				isAllInvalidTypes: !_onlyProcessHighPrioritySignals && isAllInvalidTypes
			);
			//Be careful about doing anything that takes a long amount of computation time after the SignalsTick.
			//The UI will appear invalid for the time it takes any methods to process.
			//STOP! 
			//If you are trying to do something in FormOpenDental that uses a signal, you should use FormOpenDental.OnProcessSignals() instead.
			//This Function is only for processing things at regular intervals IF IT DOES NOT USE SIGNALS.
			Logger.LogToPath("",LogPath.Signals,LogPhase.End);
		}

		private void PreprocessForTasks(){
			if(TaskReads.IsOn()) {//READS-TASKS B2
				TryApiEventsAgain();//B6
				CheckMyTasks();
				return;
			}
			List<Task> listTasksDueReminders;
			if(_userNumTasks!=Security.CurUser.UserNum //The user has changed since the last signal tick was run (when logoff then logon),
				|| _listTasksReminders==null || _listTaskNumsNormal==null)//or first time processing signals since the program started.
			{
				Logger.LogToPath("CurUser change",LogPath.Signals,LogPhase.Start);
				_userNumTasks=Security.CurUser.UserNum;
				List<Task> listTasksRefreshed=Tasks.GetNewTasksThisUser(Security.CurUser.UserNum,Clinics.ClinicNum);//Get all tasks pertaining to current user.
				_listTaskNumsNormal=new List<long>();
				_listTasksReminders=new List<Task>();
				_listTasksRemindersOverLimit=new List<Task>();
				List<UserOdPref> listUserOdPrefsBlockedTasks=UserOdPrefs.GetByUserAndFkeyType(Security.CurUser.UserNum,UserOdFkeyType.TaskListBlock);
				List<Task> listTasksRemindersShown=new List<Task>();
				DateTime dateTimeRemindersChecked=DateTime.Now;
				if(listTasksRefreshed.Exists(x => TaskReads.GetInfo(x)==null)
					&& (_dictionaryAllTaskLists==null || listTasksRefreshed.Exists(x => !_dictionaryAllTaskLists.ContainsKey(x.TaskListNum))))//Refresh dict if needed.
				{
					_dictionaryAllTaskLists=TaskLists.GetAll().ToDictionary(x => x.TaskListNum);
				}
				for(int i=0;i<listTasksRefreshed.Count;i++) {//Construct the initial task meta data for the current user's tasks.
					MyTaskInfo myTaskInfo=TaskReads.GetInfo(listTasksRefreshed[i]);
					if(myTaskInfo!=null && myTaskInfo.IsListArchived) {//MA-ROUTE-TASKS
						continue;
					}
					//If task's taskList is in dictionary and it's archived or has an archived ancestor, ignore it.
					if(myTaskInfo==null && _dictionaryAllTaskLists.ContainsKey(listTasksRefreshed[i].TaskListNum)
						&& (_dictionaryAllTaskLists[listTasksRefreshed[i].TaskListNum].TaskListStatus==TaskListStatusEnum.Archived 
						|| TaskLists.IsAncestorTaskListArchived(ref _dictionaryAllTaskLists,_dictionaryAllTaskLists[listTasksRefreshed[i].TaskListNum])))
					{
						continue;
					}
					bool isTrackedByUser=PrefC.GetBool(PrefName.TasksNewTrackedByUser);
					if(String.IsNullOrEmpty(listTasksRefreshed[i].ReminderGroupId)) {//A normal task.
						//Mimics how checkNew is set in FormTaskEdit.
						if((isTrackedByUser && listTasksRefreshed[i].IsUnread) || (!isTrackedByUser && listTasksRefreshed[i].TaskStatus==TaskStatusEnum.New)) {//See def of task.IsUnread
							_listTaskNumsNormal.Add(listTasksRefreshed[i].TaskNum);
						}
					}
					else if(PrefC.GetBool(PrefName.TasksUseRepeating) && listTasksRefreshed[i].DateTimeEntry<=DateTime.Now) {
						if(isTrackedByUser && listTasksRefreshed[i].IsUnread) {
							_listTaskNumsNormal.Add(listTasksRefreshed[i].TaskNum);
						}
						else if(!isTrackedByUser && listTasksRefreshed[i].TaskStatus==TaskStatusEnum.New) {
							_listTaskNumsNormal.Add(listTasksRefreshed[i].TaskNum);
						}
					}
					else if(!PrefC.GetBool(PrefName.TasksUseRepeating)) {//A reminder task (new or viewed).  Reminders not allowed if repeating tasks enabled.
						_listTasksReminders.Add(listTasksRefreshed[i]);
						if(listTasksRefreshed[i].DateTimeEntry<=DateTime.Now) {//Do not show reminder popups for future reminders which are not due yet.
							//Mimics how checkNew is set in FormTaskEdit.
							if((isTrackedByUser && listTasksRefreshed[i].IsUnread) || (!isTrackedByUser && listTasksRefreshed[i].TaskStatus==TaskStatusEnum.New)) {//See def of task.IsUnread
								//NOTE: POPUPS ONLY HAPPEN IF THEY ARE MARKED AS NEW. (Also, they will continue to pop up as long as they are marked "new")
								TaskPopupHelper(listTasksRefreshed[i],listUserOdPrefsBlockedTasks);
								listTasksRemindersShown.Add(listTasksRefreshed[i]);
							}
						}
					}
				}
				//Refresh the appt module to show the current list of reminders, even if the appt module not visible.  This refresh is fast.
				//The user will load the appt module eventually and these refreshes are the only updates the appointment module receives for reminders.
				controlAppt.RefreshReminders(_listTasksReminders);
				_dateReminderRefresh=DateTime.Today;
				_taskReminderCatchUp.Start(dateTimeRemindersChecked,listTasksRemindersShown);
				Logger.LogToPath("CurUser change",LogPath.Signals,LogPhase.End);
			}
			//Check to see if a reminder task became due since the last pass: within the last signal interval as before, or (CATCHUP-PROG) earlier,
			//while the computer was idle and no pass ran, when it is still New or unread as the database has it now.
			else if((listTasksDueReminders=GetDueReminders()).Count > 0)
			{
				Logger.LogToPath("Reminder task due",LogPath.Signals,LogPhase.Start);
				List<Signalod> listSignalods=new List<Signalod>();
				for(int i=0;i<listTasksDueReminders.Count;i++) {
					Signalod signalod=new Signalod();
					signalod.IType=InvalidType.TaskList;
					signalod.FKey=listTasksDueReminders[i].TaskListNum;
					signalod.FKeyType=KeyType.Undefined;
					listSignalods.Add(signalod);
				}
				UserControlTasks.RefreshTasksForAllInstances(listSignalods);
				List<UserOdPref> listUserOdPrefsBlockedTasks=UserOdPrefs.GetByUserAndFkeyType(Security.CurUser.UserNum,UserOdFkeyType.TaskListBlock);
				for(int i=0;i<listTasksDueReminders.Count;i++) {
					TaskPopupHelper(listTasksDueReminders[i],listUserOdPrefsBlockedTasks);
				}
				Logger.LogToPath("Reminder task due",LogPath.Signals,LogPhase.End);
			}
			else if(_listTasksRemindersOverLimit.Count>0) {//Try to display any due reminders that previously exceeded our limit of FormTaskEdit to show.
				List<UserOdPref> listUserOdPrefsBlockedTasks=UserOdPrefs.GetByUserAndFkeyType(Security.CurUser.UserNum,UserOdFkeyType.TaskListBlock);
				for(int i=_listTasksRemindersOverLimit.Count-1;i>=0;i--) {//TaskPopupHelper
					TaskPopupHelper(_listTasksRemindersOverLimit[i],listUserOdPrefsBlockedTasks);
				}
			}
			else if(_dateReminderRefresh.Date < DateTime.Today) {
				Logger.LogToPath("Daily reminder refresh is due",LogPath.Signals,LogPhase.Unspecified);
				//Refresh the appt module to show the current list of reminders, even if the appt module not visible.  This refresh is fast.
				//The user will load the appt module eventually and these refreshes are the only updates the appointment module receives for reminders.
				controlAppt.RefreshReminders(_listTasksReminders);
				_dateReminderRefresh=DateTime.Today;
			}
			RefreshTasksNotification();
		}

		///<summary>Spawns a new thread to retrieve new signals from the DB. If isAllInvalidTypes is true, update all caches and broadcast signals to all subscribed forms.
		///Otherwise if isAllInvalidTypes is false, only process important signals</summary>
		public static void GetAndProcessSignals(Action<bool> onShutdown,Action<List<FormODBase>,List<Signalod>> onProcess,Action onDone,bool isAllInvalidTypes) {
			Logger.LogToPath("",LogPath.Signals,LogPhase.Start);
			List<Signalod> listSignals=new List<Signalod>();
			//Sets the list of high priority signal types that are always processed.
			List<InvalidType> listInvalidTypesHighPriority=new List<InvalidType>();
			listInvalidTypesHighPriority.Add(InvalidType.ShutDownNow);
			listInvalidTypesHighPriority.Add(InvalidType.ActiveInstance);
			listInvalidTypesHighPriority.Add(InvalidType.Print);
			//Create thread to handle getting and processing signals.
			ODThread threadRefreshSignals=new ODThread((o) => {
				//Get new signals from DB.
				Logger.LogToPath("RefreshTimed",LogPath.Signals,LogPhase.Start);
				DateTime dateTimeHighPrioritySignalRefresh=MiscData.GetNowDateTime();
				listSignals=Signalods.RefreshTimed(Signalods.DateTHighPrioritySignalLastRefreshed,listInvalidTypesHighPriority);
				Signalods.DateTHighPrioritySignalLastRefreshed=dateTimeHighPrioritySignalRefresh;
				if(isAllInvalidTypes) {
					//when coming back from inactive state, this could result in a very large list.
					listSignals.AddRange(Signalods.RefreshTimed(Signalods.DateTRegularPrioritySignalLastRefreshed,listInvalidTypesExclude:listInvalidTypesHighPriority));
				}
				Logger.LogToPath("RefreshTimed",LogPath.Signals,LogPhase.End);
				//Only update the time stamp with signals retreived from the DB. Do NOT use listLocalSignals to set timestamp.
				if(listSignals.Count>0) {
					if(isAllInvalidTypes) {
						Signalods.DateTRegularPrioritySignalLastRefreshed=listSignals.Max(x => x.SigDateTime);
					}
					//There was an else statement here that got removed. 
					//If isAllInvalidTypes is false, listSignals will only contain our high priority signals.
					//There is no need to update Signalods.DateTSignalLastRefreshed until isAllInvalidTypes returns to true,
					//so we can process the entire backlog of low priority signals that accumulated during inactivity.
					//This is how this code would have behaved before we allowed signals to be accumulated and processed while inactive.

					//This happens to keep DateTSignalLastRefreshed in sync with DateTAppySignalLastRefreshed. 
					//The signals that depend on DateTApptSignalLastRefreshed are processed in 2 places, using 2 timers. This one timerSignal, and timerTimeIndic.
					//Both tick events handle InvalidType.Appointments and InvalidType.Schedule.
					//What this does mean though is those signals do get double processed, and they always have. This results in extra refreshes of the appt module.
					Signalods.DateTApptSignalLastRefreshed=Signalods.DateTRegularPrioritySignalLastRefreshed; 
				}
				Logger.LogToPath("Found "+listSignals.Count.ToString()+" signals",LogPath.Signals,LogPhase.Unspecified);
				if(listSignals.Count==0) {
					return;
				}
				Logger.LogToPath("Signal count(s)",LogPath.Signals,LogPhase.Unspecified,string.Join(" - ",listSignals.GroupBy(x => x.IType).Select(x => x.Key.ToString()+": "+x.Count())));
				//The shutdown method can be shared between inactive and active instances.
				//The only difference between how shutdowns are handled in the two cases is when a user is inactive a thread doesn't start
				//and UI is not shown to indicate a shutdown.
				if(listSignals.Exists(x => x.IType==InvalidType.ShutDownNow)) {
					onShutdown(true);
					return;
				}
				//Shut down this machine if the last active instance matches the targeted signal.
				if(listSignals.Exists(x => x.IType==InvalidType.ActiveInstance && ActiveInstances.GetActiveInstance()!=null && x.FKey==ActiveInstances.GetActiveInstance().ActiveInstanceNum)){
					onShutdown(false);
					return;
				}
				//Create a distinct list of undefined invalid types which are from signals invalidating entire cache classes.
				//Include the UserOdPrefs invalid type if there is a signal for the currently logged in user.
				List<InvalidType> listInvalidTypes=listSignals.Where(x => (x.FKey==0 && x.FKeyType==KeyType.Undefined)
						|| (x.IType==InvalidType.UserOdPrefs && x.FKeyType==KeyType.UserOd && Security.CurUser!=null && x.FKey==Security.CurUser.UserNum))
					.Select(x => x.IType)
					.Distinct()
					.ToList();
				//The preference cache is unique in that it is heavily used and should never be cleared out. It should be refreshed immediately instead.
				if(listInvalidTypes.Remove(InvalidType.Prefs)) {
					Cache.Refresh(InvalidType.Prefs);
				}
				//The remaining caches should be cleared out and will be refilled when needed.
				Cache.ClearCaches(listInvalidTypes.ToArray());
				onProcess(FormODBase.ListODFormsSubscribed,listSignals);
			});
			threadRefreshSignals.AddExceptionHandler((e) => {
				DateTime dateTimeRefreshed;
				try {
					//Signal processing should always use the server's time.
					dateTimeRefreshed=MiscData.GetNowDateTime();
				}
				catch(Exception ex) {
					//If the server cannot be reached, we still need to move the signal processing forward so use local time as a fail-safe.
					dateTimeRefreshed=DateTime.Now;
					Logger.LogToPath("Failed getting the server time: "+ex.Message,LogPath.Signals,LogPhase.Unspecified);
				}
				Signalods.DateTRegularPrioritySignalLastRefreshed=dateTimeRefreshed;
				Signalods.DateTApptSignalLastRefreshed=dateTimeRefreshed;
				DataConnectionBase.ProgramWrites.Note();//SPEED step 2: the signals until now are given up, so what is shown may be old
				Logger.LogToPath(MiscUtils.GetExceptionText(e),LogPath.Signals,LogPhase.Unspecified);
			});
			threadRefreshSignals.AddExitHandler((o) => {
				Logger.LogToPath("",LogPath.Signals,LogPhase.End);
				onDone();
			});
			threadRefreshSignals.Name="SignalsTick";
			threadRefreshSignals.Start(true);
		}

		///<summary>Called when _hasSignalProcessingPaused is true and we are about to start processing signals again.  We may have missed a shutdown workstations signal, so this method will check the version, the update in progress pref, and the corrupt db pref.  Returns false if the OD
		///instance should be restarted.  The errorMsg out variable will be set to the error message for the first failed check.</summary>
		private bool IsDbConnectionSafe(out string errorMsg,out bool isNewBuildPublished) {
			errorMsg="";
			isNewBuildPublished=false;//UPDATE-CHECK: another build is published that this computer may not keep running (re-activation pulls it)
			Prefs.RefreshCache();//this is a db call, but will only happen once when an inactive workstation is re-activated
			RunningProgramFacts runningProgramFacts=new RunningProgramFacts {
				State=ForkVersions.ReadState(),
				FuncGetManifest=x => ForkReleases.GetPublishedManifestOrMarker(x),
				FuncGetUpdateServerRole=PrefL.GetUpdateServerRole,
				UpdateComputerName=PrefC.GetString(PrefName.UpdateInProgressOnComputerName),
				FuncIsUpdateFailed=() => PrefC.GetBool(PrefName.CorruptedDatabase) || CheckCorruptedReportandRead(),
			};
			RunningProgramCheck runningProgramCheck=RunningProgramCheck.Judge(runningProgramFacts,ODBuild.IsDebug() ? null : ForkReleases.GetRunningIdentity(),AboutBoxInfo.GetSoftwareName());
			if(!runningProgramCheck.CanGoOn) {
				errorMsg=runningProgramCheck.Message;
				isNewBuildPublished=runningProgramCheck.IsNewBuildPublished;
				return false;
			}
			return true;
		}

		///<summary>Catches an exception from signal processing and writes the first one to the local log (nothing is sent to HQ).</summary>
		private void SignalsTickExceptionHandler(Exception ex) {
			//If an exception happens during processing signals, we will not close the program because the user is not trying to do anything. We will
			//log the first exception locally.
			if(_exceptionSignalsTick==null) {
				_exceptionSignalsTick=new Exception("SignalsTick exception.",ex);
				ODException.SwallowAnyException(() => {
					BugSubmissions.SubmitException(_exceptionSignalsTick,patNumCur: PatNumCur,moduleName: GetSelectedModuleName());
				});
			}
		}

		///<summary>Adds the alert items to the alert menu item.</summary>
		private void AddAlertsToMenu() {
			//At this point _alertLines should be user, clinic and subscription filtered.
			//If the counts match this means they have read all AlertItems. 
			//This will result in the 'Alerts' menu item to not be colored.
			SetAlertsMenuText();
			Logger.LogToPath("CheckAlerts",LogPath.Signals,LogPhase.End);
		}

		///<summary>ALERTS-ONE (docs/specs/consistency-fixes.md, section 4): Alerts (n) counts the user's unread program alerts and the OpenPMS API's open
		///workflow alerts (the poll's last count; "?" after the program's when they cannot be read), red when n is above 0 (AlertList.GetMenuText).
		///</summary>
		private void SetAlertsMenuText() {
			if(_menuItemAlerts==null) {
				return;
			}
			//UPDATE-CHECK: this computer's notice that a new version is available counts with the program's alerts.
			AlertMenuText alertMenuText=AlertList.GetMenuText(AlertList.GetProgramUnread(_alertLines.Items.Count,_alertLines.Reads.Count)+GetUpdateNoticeCount(),
				_workflowAlertStatus,GetApiStreamLine());
			_menuItemAlerts.Text=Lan.g(this,"Alerts")+alertMenuText.Suffix;
			if(alertMenuText.IsRed) {
				_menuItemAlerts.ForeColor=Color.Red;
			}
			else {
				_menuItemAlerts.ForeColor=Color.Black;
			}
		}

		///<summary>This only contains UI signal processing. See Signalods.SignalsTick() for cache updates.</summary>
		public override void ProcessSignalODs(List<Signalod> listSignalods) {
			if(listSignalods.Exists(x => x.IType==InvalidType.Programs)) {
				RefreshMenuReports();
			}
			if(listSignalods.Exists(x => x.IType==InvalidType.Prefs)) {
				PrefC.InvalidateVerboseLogging();
				SetTitleAnew();
			}
			if(listSignalods.Exists(x => x.IType==InvalidType.Appointment)) {
				_dictationHost?.AppointmentChanged();//SCRIBE-8b: set complete on another computer, the visit's recording ends
			}
			#region Tasks
			List<Signalod> listSignalodsTasks=listSignalods.FindAll(x => x.IType==InvalidType.Task || x.IType==InvalidType.TaskPopup 
				|| x.IType==InvalidType.TaskList || x.IType==InvalidType.TaskAuthor || x.IType==InvalidType.TaskPatient);
			listSignalodsTasks=TakeTaskSignals(listSignalodsTasks);//MA-ROUTE-TASKS
			List<long> listEditedTaskNums=listSignalodsTasks.FindAll(x => x.FKeyType==KeyType.Task).Select(x => x.FKey).ToList();
			BeginTasksThread(listSignalodsTasks,listEditedTaskNums);	
			#endregion Tasks
			#region Appointment Module
			if(controlAppt.Visible) {
				controlAppt.ProcessSignals(listSignalods);
			}
			if(controlTreat.Visible && Signalods.IsPatientModuleRefreshNeeded(listSignalods,InvalidType.TPModule,controlTreat.PatientCur?.PatNum??0)) {
				RefreshCurrentModule();
			}
			if(controlAccount.Visible && !controlAccount.IsFollowingApi && Signalods.IsPatientModuleRefreshNeeded(listSignalods,InvalidType.AccModule,controlAccount.GetPatNum())) {
				RefreshCurrentModule();
			}
			#endregion Appointment Module
			#region WPF
			GlobalFormOpenDental.ProcessSignalODs(listSignalods);
			#endregion WPF
			#region Unfinalize Pay Menu Update
			if(!TaskReads.IsOn()) {//READS-TASKS B6: else it is asked for when the menu opens
				UpdateUnfinalizedPayCount(listSignalods.FindAll(x => x.IType==InvalidType.UnfinalizedPayMenuUpdate));
			}
			#endregion Unfinalize Pay Menu Update
			#region Refresh
			InvalidType[] invalidTypesArray=Signalods.GetInvalidTypes(listSignalods);
			if(invalidTypesArray.Length > 0) {
				RefreshLocalDataPostCleanup(invalidTypesArray);
			}
			#endregion Refresh
			//Sig Messages must be the last code region to run in the process signals method because it changes the application icon.
			#region Sig Messages (In the manual as "Internal Messages")
			//Check to see if any signals are sigmessages.
			List<long> listSigMessageNums=listSignalods.FindAll(x => x.IType==InvalidType.SigMessages && x.FKeyType==KeyType.SigMessage).Select(x => x.FKey).ToList();
			if(listSigMessageNums.Count>0) {
				Logger.LogToPath("SigMessages",LogPath.Signals,LogPhase.Start);
				//Any SigMessage iType means we need to refresh our lights or buttons.
				List<SigMessage> listSigMessages;
				try {
					listSigMessages=SigMessages.GetSigMessages(listSigMessageNums);
				}
				catch(OpenPmsDentalBusiness.Api.ApiException ex) {//Manage reads them when it opens
					OpenPmsDentalBusiness.Api.ApiLog.Write("Messages could not be read: "+ex.ToLogLine());
					listSigMessages=new List<SigMessage>();
				}
				controlManage.LogMsgs(listSigMessages);
				FillSignalButtons(listSigMessages);
				//Need to add a test to this: do not play messages that are over 2 minutes old.
				BeginPlaySoundsThread(listSigMessages);
				Logger.LogToPath("SigMessages",LogPath.Signals,LogPhase.End);
			}
			#endregion Sig Messages
			Plugins.HookAddCode(this,"FormOpenDental.ProcessSignals_end",listSignalods);
		}
		#endregion Signals

		#region Tasks
		///<summary>Will invoke a refresh of tasks on the only instance of FormOpenDental. listRefreshedTaskNotes and listBlockedTaskLists are only used 
		///for Popup tasks, only used if listRefreshedTasks includes at least one popup task.</summary>
		public static void S_HandleRefreshedTasks(List<Signalod> listSignalodTasks,List<long> listEditedTaskNums,List<Task> listTasksRefreshed,
			List<TaskNote> listTaskNotesRefreshed,List<UserOdPref> listUserOdPrefsBlockedTasks) 
		{
			_formOpenDentalSingleton.HandleRefreshedTasks(listSignalodTasks,listEditedTaskNums,listTasksRefreshed,listTaskNotesRefreshed,listUserOdPrefsBlockedTasks);
		}

		///<summary>Refreshes tasks and pops up as necessary. Invoked from thread callback in OnProcessSignals(). listRefreshedTaskNotes and 
		///listBlockedTaskLists are only used for Popup tasks, only used if listRefreshedTasks includes at least one popup task.</summary>
		private void HandleRefreshedTasks(List<Signalod> listSignalodsTasks,List<long> listEditedTaskNums,List<Task> listTasksRefreshed,
			List<TaskNote> listTaskNotesRefreshed,List<UserOdPref> listUserOdPrefsBlockedTasks) 
		{
			bool hasChangedReminders=UpdateTaskMetaData(listEditedTaskNums,listTasksRefreshed);
			RefreshTasksNotification();
			RefreshOpenTasksOrPopupNewTasks(listSignalodsTasks,listTasksRefreshed,listTaskNotesRefreshed,listUserOdPrefsBlockedTasks);
			//Refresh the appt module if reminders have changed, even if the appt module not visible.
			//The user will load the appt module eventually and these refreshes are the only updates the appointment module receives for reminders.
			if(hasChangedReminders) { 
				controlAppt.RefreshReminders(_listTasksReminders);
				_dateReminderRefresh=DateTime.Today;
			}
		}

		///<summary>Updates the class-wide meta data used for updating the task notification UI elements.
		///Returns true if a reminder task has changed.  Otherwise; false.</summary>
		private bool UpdateTaskMetaData(List<long> listEditedTaskNums,List<Task> listTasksRefreshed) {
			//Check to make sure there are edited task nums passed in and that the meta data lists have been initialized by the signal processor.
			if(listEditedTaskNums==null || _listTasksReminders==null || _listTaskNumsNormal==null) {
				return false;//Nothing to do.
			}
			bool hasChangedReminders=false;
			for(int i=0;i<listEditedTaskNums.Count;i++) {//Update the task meta data for the current user based on the query results.
				long editedTaskNum=listEditedTaskNums[i];//The tasknum mentioned in the signal.
				Task taskForUser=listTasksRefreshed?.FirstOrDefault(x => x.TaskNum==editedTaskNum);
				Task taskNewForUser=null;
				if(taskForUser!=null) {
					bool isTrackedByUser=PrefC.GetBool(PrefName.TasksNewTrackedByUser);
					//Mimics how checkNew is set in FormTaskEdit.
					if(((isTrackedByUser && taskForUser.IsUnread) || (!isTrackedByUser && taskForUser.TaskStatus==TaskStatusEnum.New))//See def of task.IsUnread
						//Reminders not due yet are excluded from Tasks.RefreshUserNew().
						&& (string.IsNullOrEmpty(taskForUser.ReminderGroupId) || taskForUser.DateTimeEntry<=DateTime.Now)) 
					{
						taskNewForUser=taskForUser;
					}
				}
				Task taskReminderOld=_listTasksReminders.FirstOrDefault(x => x.TaskNum==editedTaskNum);
				if(taskReminderOld!=null) {//The task is a reminder which is relevant to the current user.
					hasChangedReminders=true;
					_listTasksReminders.RemoveAll(x => x.TaskNum==editedTaskNum);//Remove the old copy of the task.
					if(taskForUser!=null) {//The updated reminder task is relevant to the current user.
						_listTasksReminders.Add(taskForUser);//Add the updated reminder task into the list (replacing the old reminder task).
					}
				}
				else if(_listTaskNumsNormal.Contains(editedTaskNum)) {//The task is a normal task which is relevant to the current user.
					if(taskNewForUser==null) {//But now the task is no longer relevant to the user.
						_listTaskNumsNormal.Remove(editedTaskNum);
					}
				}
				else {//The edited tasknum is not currently in our meta data.
					if(taskNewForUser!=null && String.IsNullOrEmpty(taskNewForUser.ReminderGroupId)) {//A new normal task has now become relevant.
						_listTaskNumsNormal.Add(editedTaskNum);
					}
					else if(taskForUser!=null && !String.IsNullOrEmpty(taskForUser.ReminderGroupId)) {//A reminder task has become relevant (new or viewed)
						hasChangedReminders=true;
						_listTasksReminders.Add(taskForUser);
					}
				}//else
			}//for
			return hasChangedReminders;
		}

		private void RefreshOpenTasksOrPopupNewTasks(List<Signalod> listSignalodsTasks,List<Task> listTasksRefreshed,List<TaskNote> listTaskNotesRefreshed,
			List<UserOdPref> listUserOdPrefBlockedTasks) 
		{
			if(listSignalodsTasks==null) {
				return;//Nothing to do if there was no signal sent which means no task has been flagged as needing to be refreshed.
			}
			List<long> listSignalTasksNums=listSignalodsTasks.Select(x => x.FKey).ToList();
			List<long> listTaskNumsOpen=new List<long>();
			for(int i=0;i<Application.OpenForms.Count;i++) {
				Form form=Application.OpenForms[i];
				if(!(form is FormTaskEdit)) {
					continue;
				}
				FormTaskEdit formTaskEdit=(FormTaskEdit)form;
				if(listSignalTasksNums.Contains(formTaskEdit.TaskCur.TaskNum)) {
					formTaskEdit.OnTaskEdited();
					listTaskNumsOpen.Add(formTaskEdit.TaskCur.TaskNum);
				}
			}
			List<Task> listTasksPopup=new List<Task>();
			if(listTasksRefreshed!=null) {
				for(int i=0;i<listTasksRefreshed.Count;i++) {//Locate any popup tasks in the returned list of tasks.
					//Verify the current task is a popup task.
					if(!listSignalodsTasks.Exists(x => x.FKeyType==KeyType.Task && x.IType==InvalidType.TaskPopup && x.FKey==listTasksRefreshed[i].TaskNum)
						|| listTaskNumsOpen.Contains(listTasksRefreshed[i].TaskNum))
					{
						continue;//Not a popup task or is already open.
					}
					if(!listTasksPopup.Contains(listTasksRefreshed[i])) {
						listTasksPopup.Add(listTasksRefreshed[i]);
					}
				}
			}
			for(int i=0;i<listTasksPopup.Count;i++) {
				//Reminders sent to a subscribed tasklist will pop up prior to the reminder date/time.
				TaskPopupHelper(listTasksPopup[i],listUserOdPrefBlockedTasks,listTaskNotesRefreshed?.FindAll(x => x.TaskNum==listTasksPopup[i].TaskNum));
			}
			if((listSignalodsTasks.Count > 0 || listTasksPopup.Count>0) && !TaskEvents.AreAllMade(listSignalodsTasks)) {//MA-ROUTE-TASKS: not for an event
				UserControlTasks.RefreshTasksForAllInstances(listSignalodsTasks);
			}
		}

		///<summary>CATCHUP-PROG: the reminders due since the last pass (TaskReminderCatchUp). A reminder missed while the computer was idle is read
		///again from the database, so one read, done or moved meanwhile does not pop up.</summary>
		private List<Task> GetDueReminders() {
			if(PrefC.GetBool(PrefName.TasksUseRepeating)) {//Reminders are not used with repeating tasks (the list is empty then).
				return new List<Task>();
			}
			long userNum=Security.CurUser.UserNum;
			long clinicNum=Clinics.ClinicNum;
			return _taskReminderCatchUp.GetDue(_listTasksReminders,DateTime.Now,PrefC.GetInt(PrefName.ProcessSigsIntervalInSecs),
				PrefC.GetBool(PrefName.TasksNewTrackedByUser),
				listTaskNums => Tasks.GetNewTasksThisUser(userNum,clinicNum,listTaskNums).FindAll(x => !string.IsNullOrEmpty(x.ReminderGroupId)));
		}

		///<summary>Takes one task and determines if it should popup for the current user.  Displays task popup if needed.</summary>
		private void TaskPopupHelper(Task taskPopup,List<UserOdPref> listUserOdPrefsBlockedTasks,List<TaskNote> listTaskNotes=null) {
			try {
				//Check if application is in kiosk mode. If so, no popups should happen. 
				if(Application.OpenForms.OfType<FormTerminal>().Count()>0) {
					string msg=Lan.g(this,"Kiosk mode enabled, popup blocked for TaskNum:");
					Logger.LogToPath("",LogPath.Signals,LogPhase.Start,msg+" "+POut.Long(taskPopup.TaskNum));
					return;
				} 
				Logger.LogToPath("",LogPath.Signals,LogPhase.Start,"TaskNum: "+taskPopup.TaskNum.ToString());
				if(taskPopup.DateTimeEntry>DateTime.Now && taskPopup.ReminderType!=TaskReminderType.NoReminder) {
					return;//Don't pop up future dated reminder tasks
				}
				//Don't pop up reminders if we reach our upper limit of open FormTaskEdit windows to avoid overwhelming users with popups.
				//Add the task to another list that temporarily holds the reminder task until it is allowed to popup.
				if(taskPopup.ReminderType!=TaskReminderType.NoReminder) {//Is a reminder task.
					if(Application.OpenForms.OfType<FormTaskEdit>().ToList().Count>=_popupPressureReliefLimit){//Open Task Edit windows over display limit.
						if(!_listTasksRemindersOverLimit.Exists(x => x.TaskNum==taskPopup.TaskNum)) {
							_listTasksRemindersOverLimit.Add(taskPopup);//Add to list to be shown later to prevent too many windows from being open at same time.
						}
						return;//We are over the display limit for now.   Will try again later after user closes some Task Edit windows.
					}
					_listTasksRemindersOverLimit.RemoveAll(x => x.TaskNum==taskPopup.TaskNum);//Remove from list if present.
				}
				MyTaskInfo myTaskInfo=TaskReads.GetInfo(taskPopup);
				if(myTaskInfo!=null) {//MA-ROUTE-TASKS: the user follows it, or the OpenPMS API had not answered it
					bool isMine=(myTaskInfo.LastNoteUserNum==0 ? taskPopup.UserNum : myTaskInfo.LastNoteUserNum)==Security.CurUser.UserNum;
					if(taskPopup.ReminderType!=TaskReminderType.NoReminder || !isMine) {
						ShowTaskPopup(taskPopup,myTaskInfo.IsListBlocked,() => myTaskInfo.IsBlockedMakingSound);
					}
					return;
				}
				//Even though this is triggered to popup, if this is my own task, then do not popup.
				List<TaskNote> listTaskNotes2=(listTaskNotes??TaskNotes.GetForTask(taskPopup.TaskNum)).OrderBy(x => x.DateTimeNote).ToList();
				if(taskPopup.ReminderType==TaskReminderType.NoReminder) {//We care about notes and task sender only if it's not a reminder.
					if(listTaskNotes2.Count==0) {//'sender' is the usernum on the task and it's not a reminder
						if(taskPopup.UserNum==Security.CurUser.UserNum) {
							return;
						}
					}
					else {//'sender' is the user on the last added note
						if(listTaskNotes2[listTaskNotes2.Count-1].UserNum==Security.CurUser.UserNum) {
							return;
						}
					}
				}
				if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT && !Security.IsUserLoggedIn) {//User isn't actually logged in, so don't popup a task on their computer.
					return;
				}
				List<TaskList> listTaskListsUserSubsTrunk=TaskLists.RefreshUserTrunk(Security.CurUser.UserNum);//Get the list of directly subscribed tasklists.
				List<long> listUserTaskListSubNums=listTaskListsUserSubsTrunk.Select(x => x.TaskListNum).ToList();
				bool isUserSubscribed=listUserTaskListSubNums.Contains(taskPopup.TaskListNum);//First check if user is directly subscribed.
				if(!isUserSubscribed) {
					isUserSubscribed=listTaskListsUserSubsTrunk.Any(x => TaskLists.IsAncestor(x.TaskListNum,taskPopup.TaskListNum));//Check ancestors for subscription.
				}
				if(isUserSubscribed) {//User is subscribed to this TaskList, or one of its ancestors.
					ShowTaskPopup(taskPopup,(listUserOdPrefsBlockedTasks??new List<UserOdPref>()).Any(x => x.Fkey==taskPopup.TaskListNum && PIn.Bool(x.ValueString)),() => {
						UserOdPref userOdPrefTaskSound=UserOdPrefs.GetFirstOrNewByUserAndFkeyType(Security.CurUser.UserNum,UserOdFkeyType.TaskBlockedMakeSound);
						return !userOdPrefTaskSound.IsNew && PIn.Bool(userOdPrefTaskSound.ValueString);
					});
				}
			}
			finally {
				Logger.LogToPath("",LogPath.Signals,LogPhase.End,"TaskNum: "+taskPopup.TaskNum.ToString());
			}
		}

		///<summary>Shows a task of a list the user follows, with its sound. isListBlocked: the user blocks the pop-ups of its list, and hears one only when funcIsBlockedMakingSound
		///says so.</summary>
		private void ShowTaskPopup(Task taskPopup,bool isListBlocked,Func<bool> funcIsBlockedMakingSound) {
			byte[] byteArrayRawData=new byte[Properties.Resources.notify.Length];
			Properties.Resources.notify.Read(byteArrayRawData,0,byteArrayRawData.Length);
			if(isListBlocked) {
				if(funcIsBlockedMakingSound()) {
					SoundHelper.PlaySound(byteArrayRawData);
				}
				return;
			}
			//Subscribed and Unblocked, Show it!
			SoundHelper.PlaySound(byteArrayRawData);
			FormTaskEdit formTaskEdit=new FormTaskEdit(taskPopup);
			formTaskEdit.IsPopup=true;
			if(taskPopup.ReminderType!=TaskReminderType.NoReminder) {//If a reminder task, make an audit trail entry
				if(TaskCalls.IsOn()) {//MA-ROUTE-TASKS: in the background; without the API there is none
					TaskSaves.LogAction(taskPopup.TaskNum,TaskLoggedAction.ReminderShown);
				}
				else {
					Tasks.TaskEditCreateLog(EnumPermType.TaskReminderPopup,$"Reminder of {RecordReferenceText.Of(RecordKind.Task,taskPopup.TaskNum)} shown to the user",taskPopup);
				}
			}
			formTaskEdit.Show();//non-modal
			formTaskEdit.BringToFront();//Bring these tasks in front of the main window, so they don't disappear when one is closed.
		}
		#endregion Tasks

		#region Modules
		///<summary>Delegate method for GotoModule. Only required parameter is moduleType. Pass in other optional parameters like patNum:patnum</summary>
		private void GotoModule_ModuleSelected(EnumModuleType moduleType, DateTime? dateSelected=null,List<long> listPinApptNums=null,
			long selectedAptNum=0,long claimNum=0,long patNum=0,long docNum=0,bool doShowSearch=false){
			ModuleEventArgs e=new ModuleEventArgs(dateSelected??DateTime.MinValue, listPinApptNums??=new List<long>(), selectedAptNum, moduleType, claimNum, patNum, docNum, doShowSearch);
			GotoModule_ModuleSelected(e);
		}

		private void GotoModule_ModuleSelected(ModuleEventArgs e){
			//patient can also be set separately ahead of time instead of doing it this way:
			if(e.PatNum!=0) {
				Patient patient=Patients.GetPat(e.PatNum);
				if(patient==null) {//from a list with a row whose patient is gone: whoever is selected stays
					MsgBox.Show(this,"The patient no longer exists.");
					return;
				}
				if(e.PatNum!=PatNumCur) { //Currently selected patient changed.
					PatNumCur=e.PatNum;
				}
				FillPatientButton(patient);
			}
			//FB-2c (5.3): a module in its own window is shown there ("go to the claim in Account" opens Account's window on that claim)
			EnumModuleType moduleTarget=e.ClaimNum>0 ? EnumModuleType.Account : e.ModuleType;
			if(ModuleWindows_IsInWindow(moduleTarget) || (moduleTarget!=EnumModuleType.None && moduleTarget==_moduleRight)) {//or on the right side (5.11)
				using(_moduleRefreshGuard.EnterMain()) {
					if(e.ClaimNum>0) {
						controlAccount.ModuleSelected(PatNumCur,e.ClaimNum);
					}
					else if(moduleTarget==EnumModuleType.Appointments && e.ListPinApptNums.Count!=0) {
						controlAppt.ModuleSelectedWithPinboard(PatNumCur,e.ListPinApptNums,e.DateSelected,e.DoShowSearch);
					}
					else if(moduleTarget==EnumModuleType.Appointments && e.SelectedAptNum!=0) {
						controlAppt.ModuleSelectedGoToAppt(e.SelectedAptNum,e.DateSelected);
					}
					else if(moduleTarget==EnumModuleType.Imaging && e.DocNum>0) {
						controlImages.ModuleSelected(PatNumCur,e.DocNum);
					}
					else {
						ModuleWindows_RefreshOne(moduleTarget);
					}
				}
				ModuleWindows_Show(moduleTarget);
				return;
			}
			using(_moduleRefreshGuard.EnterMain()) {
				GotoModule_ModuleSelectedCore(e);
			}
			ModuleRight_Apply();//5.11
		}

		private void GotoModule_ModuleSelectedCore(ModuleEventArgs e){
			UnselectActive();
			AllNeutral();
			if(e.ClaimNum>0){
				moduleBar.SelectedModule=e.ModuleType;
				controlAccount.Visible=true;
				this.ActiveControl=this.controlAccount;
				controlAccount.ModuleSelected(PatNumCur,e.ClaimNum);
			}
			else if(e.ListPinApptNums.Count!=0){
				moduleBar.SelectedModule=e.ModuleType;
				controlAppt.Visible=true;
				this.ActiveControl=this.controlAppt;
				controlAppt.ModuleSelectedWithPinboard(PatNumCur,e.ListPinApptNums,e.DateSelected,e.DoShowSearch);
			}
			else if(e.SelectedAptNum!=0){
				moduleBar.SelectedModule=e.ModuleType;
				controlAppt.Visible=true;
				this.ActiveControl=this.controlAppt;
				controlAppt.ModuleSelectedGoToAppt(e.SelectedAptNum,e.DateSelected);
			}
			else if(e.DocNum>0) {
				moduleBar.SelectedModule=e.ModuleType;
				//controlImagesJ.Font=LayoutManagerForms.FontInitial;
				controlImages.InitializeOnStartup();
				controlImages.Visible=true;
				this.ActiveControl=this.controlImages;
				controlImages.ModuleSelected(PatNumCur,e.DocNum);
			}
			else if(e.ModuleType!=EnumModuleType.None){
				moduleBar.SelectedModule=e.ModuleType;
				SetModuleSelected();
			}
			moduleBar.Invalidate();
		}

		///<summary>Whether the user may open the module, with the permission's message when not. One method for the module bar's click and for opening a
		///module in its own window (FB-2c, 5.1).</summary>
		private bool IsModuleAuthorized(EnumModuleType moduleType){
			switch(moduleType){
				case EnumModuleType.Appointments:
					if(!Security.IsAuthorized(EnumPermType.AppointmentsModule)){
						return false;
					}
					break;
				case EnumModuleType.Family:
					if(PrefC.GetBool(PrefName.EhrEmergencyNow)) {//if red emergency button is on
						if(Security.IsAuthorized(EnumPermType.EhrEmergencyAccess,true)) {
							break;//No need to check other permissions.
						}
					}
					//Whether or not they were authorized by the special situation above,
					//they can get into the Family module with the ordinary permissions.
					if(!Security.IsAuthorized(EnumPermType.FamilyModule)) {
						return false;
					}
					break;
				case EnumModuleType.Account:
					if(!Security.IsAuthorized(EnumPermType.AccountModule)){
						return false;
					}
					break;
				case EnumModuleType.TreatPlan:
					if(!Security.IsAuthorized(EnumPermType.TPModule)){
						return false;
					}
					break;
				case EnumModuleType.Chart:
					if(!Security.IsAuthorized(EnumPermType.ChartModule)){
						return false;
					}
					break;
				case EnumModuleType.Imaging:
					if(!Security.IsAuthorized(EnumPermType.ImagingModule)){
						return false;
					}
					break;
				case EnumModuleType.Manage:
					if(!Security.IsAuthorized(EnumPermType.ManageModule)){
						return false;
					}
					break;
				case EnumModuleType.Crm:
					if(!Security.IsAuthorized(EnumPermType.CommContacts)){
						return false;
					}
					break;
			}
			return true;
		}

		///<summary>The permission that opens the module (FB-2c).</summary>
		private static EnumPermType GetModulePermission(EnumModuleType moduleType){
			switch(moduleType){
				case EnumModuleType.Appointments: return EnumPermType.AppointmentsModule;
				case EnumModuleType.Family: return EnumPermType.FamilyModule;
				case EnumModuleType.Account: return EnumPermType.AccountModule;
				case EnumModuleType.TreatPlan: return EnumPermType.TPModule;
				case EnumModuleType.Chart: return EnumPermType.ChartModule;
				case EnumModuleType.Imaging: return EnumPermType.ImagingModule;
				case EnumModuleType.Manage: return EnumPermType.ManageModule;
				case EnumModuleType.Crm: return EnumPermType.CommContacts;
				default: return EnumPermType.None;
			}
		}

		private void moduleBar_ButtonClicked(object sender, OpenPmsDental.ButtonClicked_EventArgs e){
			if(ModuleWindows_TryShowInsteadOfSwitch(moduleBar.SelectedModule)) {//FB-2c (5.1): the module is in its own window
				e.Cancel=true;
				return;
			}
			if(!IsModuleAuthorized(moduleBar.SelectedModule)) {
				e.Cancel=true;
				return;
			}
			UnselectActive();
			AllNeutral();
			SetModuleSelected(true);
			ShowModuleSwitchBlur(isUserClick:e.OutlookButton!=null);//25.2, FormOpenDentalBShell.cs
		}

		///<summary>Returns the translated name of the currently selected module for logging bug submissions.</summary>
		public string GetSelectedModuleName() {
			try {
				return moduleBar.SelectedModule.ToString();//.Buttons[moduleBar.SelectedIndex].Caption;
			}
			catch(Exception ex) {
				ex.DoNothing();
				return "";
			}
		}

		///<summary>Sets the currently selected module based on the selectedIndex of the outlook bar. If selectedIndex is -1, which might happen if user does not have permission to any module, then this does nothing.</summary>
		private void SetModuleSelected() {
			SetModuleSelected(false);
		}

		///<summary>Sets the currently selected module based on the selectedIndex of the outlook bar. If selectedIndex is -1, which might happen if user does not have permission to any module, then this does nothing. The menuBarClicked variable should be set to true when a module button is clicked, and should be false when called for refresh purposes.</summary>
		private void SetModuleSelected(bool menuBarClicked){
			if(moduleBar.SelectedModule!=_moduleShownInMain) {//FB-2c: the main window's previous module, its fallback
				_modulePreviousInMain=_moduleShownInMain;
				_moduleShownInMain=moduleBar.SelectedModule;
			}
			if(ModuleWindows_IsInWindow(moduleBar.SelectedModule)) {//FB-2c: never shown twice; the main window keeps another module
				ModuleWindows_Show(moduleBar.SelectedModule);
				moduleBar.SelectedModule=ModuleWindowRules.GetFallback(moduleBar.SelectedModule,_modulePreviousInMain,_dictModuleWindows.Keys,ModuleWindows_MayOpen);
				_moduleShownInMain=moduleBar.SelectedModule;
				if(moduleBar.SelectedModule==EnumModuleType.None) {
					return;
				}
			}
			if(moduleBar.SelectedModule==_moduleRight) {//5.11: a click on the right side's module shows it on the left
				ModuleRight_Release();
			}
			using(_moduleRefreshGuard.EnterMain()) {
				SetModuleSelectedCore(menuBarClicked);
			}
			ModuleRight_Apply();//5.11: the new left module's own choice on the right
			ShowNoticeLineOfModule();
		}

		private void SetModuleSelectedCore(bool menuBarClicked){
			CrashReport.Note("Module: "+moduleBar.SelectedModule+(menuBarClicked ? " (clicked)" : ""));//FB-1: for a crash report
			switch(moduleBar.SelectedModule){
				case EnumModuleType.Appointments:
					controlAppt.InitializeOnStartup();
					controlAppt.Visible=true;
					this.ActiveControl=this.controlAppt;
					controlAppt.ModuleSelected(PatNumCur);
					break;
				case EnumModuleType.Family:
					if(HL7Defs.IsExistingHL7Enabled()) {
						HL7Def hL7Def=HL7Defs.GetOneDeepEnabled();
						if(hL7Def.ShowDemographics==HL7ShowDemographics.Hide) {
							controlFamilyEcw.Visible=true;
							this.ActiveControl=this.controlFamilyEcw;
							controlFamilyEcw.ModuleSelected(PatNumCur);
						}
						else {
							controlFamily.InitializeOnStartup();
							controlFamily.Visible=true;
							this.ActiveControl=this.controlFamily;
							controlFamily.ModuleSelected(PatNumCur);
						}
					}
					else {
						if(Programs.UsingEcwTightMode()) {
							controlFamilyEcw.Visible=true;
							this.ActiveControl=this.controlFamilyEcw;
							controlFamilyEcw.ModuleSelected(PatNumCur);
						}
						else {
							controlFamily.InitializeOnStartup();
							controlFamily.Visible=true;
							this.ActiveControl=this.controlFamily;
							controlFamily.ModuleSelected(PatNumCur);
						}
					}
					break;
				case EnumModuleType.Account:
					controlAccount.InitializeOnStartup();
					controlAccount.Visible=true;
					this.ActiveControl=this.controlAccount;
					controlAccount.ModuleSelected(PatNumCur);
					break;
				case EnumModuleType.TreatPlan:
					controlTreat.InitializeOnStartup();
					controlTreat.Visible=true;
					this.ActiveControl=this.controlTreat;
					if(menuBarClicked) {
						controlTreat.ModuleSelected(PatNumCur,true);//Set default date to true when button is clicked.
					}
					else {
						controlTreat.ModuleSelected(PatNumCur);
					}
					break;
				case EnumModuleType.Chart:
					controlChart.InitializeOnStartup();
					controlChart.Visible=true;
					this.ActiveControl=this.controlChart;
					if(menuBarClicked) {
						controlChart.ModuleSelectedErx(PatNumCur);
					}
					else {
						controlChart.ModuleSelected(PatNumCur,true);
					}
					TryNonPatientPopup();
					break;
				case EnumModuleType.Imaging:
					controlImages.InitializeOnStartup();
					controlImages.Visible=true;
					this.ActiveControl=this.controlImages;
					controlImages.ModuleSelected(PatNumCur);
					break;
				case EnumModuleType.Manage:
					//ContrManage2.InitializeOnStartup();//This gets done earlier.
					controlManage.Visible=true;
					this.ActiveControl=this.controlManage;
					controlManage.ModuleSelected(PatNumCur);
					break;
				case EnumModuleType.Crm:
					//CRM-1, UI-ORG-1: there whenever this computer has an API address (FormOpenDentalCrm.cs); otherwise the first module the user may open.
					//While the CRM is not there for the user, the module says why (its empty state).
					if(_crmHost==null || !_isCrmShown) {
						moduleBar.SelectedIndex=Security.GetModule(-1);
						SetModuleSelected(menuBarClicked);
						return;
					}
					CrmShowState();
					controlCrm.Visible=true;
					this.ActiveControl=this.controlCrm;
					if(menuBarClicked && _crmHost.IsAvailable) {
						controlCrm.RefreshShown();
					}
					break;
			}
		}

		private void AllNeutral(){
			//FB-2c: a module in its own window stays shown there (ModuleWindows_HideInMain)
			ModuleWindows_HideInMain(controlAppt);
			ModuleWindows_HideInMain(controlFamily);
			controlFamilyEcw.Visible=false;
			ModuleWindows_HideInMain(controlAccount);
			ModuleWindows_HideInMain(controlTreat);
			ModuleWindows_HideInMain(controlChart);
			if(controlImages!=null){//can be null on startup
				ModuleWindows_HideInMain(controlImages);
			}
			ModuleWindows_HideInMain(controlManage);
			if(controlCrm!=null) {
				controlCrm.Visible=false;
			}
		}

		private void UnselectActive(bool isLoggingOff=false){
			//FB-2c: only the module shown in the main window, never one in its own window (ModuleWindows_IsShownInMain)
			if(ModuleWindows_IsShownInMain(controlAppt)){
				controlAppt.ModuleUnselected();
			}
			if(ModuleWindows_IsShownInMain(controlFamily)){
				controlFamily.ModuleUnselected();
			}
			if(controlFamilyEcw.Visible) {
				//ContrFamily2Ecw.ModuleUnselected();
			}
			if(ModuleWindows_IsShownInMain(controlAccount)){
				controlAccount.ModuleUnselected();
			}
			if(ModuleWindows_IsShownInMain(controlTreat)){
				controlTreat.ModuleUnselected();
			}
			if(ModuleWindows_IsShownInMain(controlChart)){
				controlChart.ModuleUnselected(isLoggingOff);
			}
			if(ModuleWindows_IsShownInMain(controlImages)){
				controlImages.ModuleUnselected();
			}
		}

		///<Summary>This also passes CurPatNum down to the currently selected module (except the Manage module).  If calling from ContrAppt and RefreshModuleDataPatient was called before calling this method, set isApptRefreshDataPat=false so the get pat query isn't run twice.</Summary>
		private void RefreshCurrentModule(bool hasForceRefresh=false,bool isApptRefreshDataPat=true,bool isClinicRefresh=true,long docNum=0){
			using(_moduleRefreshGuard.EnterMain()) {//FB-2c (5.6): the main window refreshes every live module itself
				RefreshCurrentModuleCore(hasForceRefresh,isApptRefreshDataPat,isClinicRefresh,docNum);
			}
		}

		private void RefreshCurrentModuleCore(bool hasForceRefresh,bool isApptRefreshDataPat,bool isClinicRefresh,long docNum){
			if(controlAppt.Visible){
				if(hasForceRefresh) {
					controlAppt.ModuleSelected(PatNumCur);
				}
				else {
					if(isApptRefreshDataPat) {//don't usually skip data refresh, only if CurPatNum was set just prior to calling this method
						controlAppt.RefreshModuleDataPatient(PatNumCur);
					}
					controlAppt.RefreshModuleScreenButtonsRight();
				}
			}
			if(controlFamily.Visible){
				controlFamily.ModuleSelected(PatNumCur);
			}
			if(controlFamilyEcw.Visible) {
				controlFamilyEcw.ModuleSelected(PatNumCur);
			}
			if(controlAccount.Visible){
				controlAccount.ModuleSelected(PatNumCur);
			}
			if(controlTreat.Visible){
				controlTreat.ModuleSelected(PatNumCur);
			}
			if(controlChart.Visible){
				controlChart.ModuleSelected(PatNumCur,isClinicRefresh);
			}
			if(controlImages.Visible){
				controlImages.ModuleSelected(PatNumCur,docNum);
			}
			if(controlManage.Visible){
				controlManage.ModuleSelected(PatNumCur);
			}
			userControlTasks1.RefreshPatTicketsIfNeeded();
		}
		#endregion Modules

		#region DataConnection
		///<summary>The start-up message of a Release build that could not connect (it has no Choose Database): a refusal by the connection rule as
		///it is, otherwise the server, the database and the error, and what to do. Never contains a password.</summary>
		public static string GetConnectionFailedMessage(ChooseDatabaseInfo chooseDatabaseInfo,Exception ex) {
			if(ex is DbConnectionRefusedException) {
				return ex.Message;
			}
			CentralConnection centralConnection=chooseDatabaseInfo.CentralConnectionCur;
			string where;
			if(!string.IsNullOrEmpty(centralConnection.ServiceURI)) {
				where="the Middle Tier server "+centralConnection.ServiceURI;
			}
			else if(!string.IsNullOrEmpty(chooseDatabaseInfo.ConnectionString)) {
				where="the database of the connection string in "+ProgramNames.ConfigFileName;
			}
			else {
				where="the database "+centralConnection.DatabaseName+" on the server "+centralConnection.ServerName;
			}
			return "Open PMS - Dental could not connect to "+where+": "+ex.Message+"\r\n\r\nIf the connection settings of this computer are wrong, run "
				+ProgramNames.DbSettingsExeFileName+" in the program folder as an administrator.";
		}

		///<summary>Decrypt the connection string and try to connect to the database directly. Only called if using a connection string and ChooseDatabase is not to be shown. Must call GetOraConfig first.</summary>
		public bool TryWithConnStr() {
			DataConnection dataConnection=new DataConnection();
			try {
				//a direct connection does not utilize lower privileges.
				RemotingClient.MiddleTierRole=MiddleTierRole.ClientDirect;
				return true;
			}
			catch(Exception ex) {
				MessageBox.Show(ex.Message);
				return false;
			}
		}

		///<summary>This method stops all (local) timers and displays a connection lost window that will let users attempt to reconnect.
		///At any time during the lifespan of the application connection to the database can be lost for unknown reasons.
		///When anything spawned by FormOpenDental (main thread) tries to connect to the database and fails, this event will get fired.</summary>
		private void DataConnection_ConnectionLost(DataConnectionEventArgs e) {
			if(InvokeRequired) {
				this.BeginInvoke(() => DataConnection_ConnectionLost(e));
				return;
			}
			if(RemotingClient.MiddleTierRole!=MiddleTierRole.ClientDirect) {
				return;
			}
			if(e==null || e.EventType!=ODEventType.DataConnection || e.IsConnectionRestored) {
				return;
			}
			BeginDataConnectionLostThread(e);
		}

		///<summary></summary>
		private void CrashedTable_Detected(CrashedTableEventArgs e) {
			if(InvokeRequired) {
				this.BeginInvoke(() => CrashedTable_Detected(e));
				return;
			}
			if(RemotingClient.MiddleTierRole!=MiddleTierRole.ClientDirect) {
				return;
			}
			if(e==null || e.EventType!=ODEventType.CrashedTable || !e.IsTableCrashed) {
				return;
			}
			BeginCrashedTableMonitorThread(e);
		}

		///At any time during the lifespan of the application connection to the Middle Tier server can be lost for unknown reasons.
		///When anything spawned by FormOpenDental (main thread) tries to connect to the MiddleTier server and fails, this event will fire.</summary>
		private void MiddleTierConnection_ConnectionLost(MiddleTierConnectionEventArgs e) {
			if(InvokeRequired) {
				this.BeginInvoke(() => MiddleTierConnection_ConnectionLost(e));
				return;
			}
			if(RemotingClient.MiddleTierRole!=MiddleTierRole.ClientMT) {
				return;
			}
			if(e==null || e.EventType!=ODEventType.MiddleTierConnection || e.IsConnectionRestored) {
				return;
			}
			BeginMiddleTierConnectionMonitorThread(e);
		}

		///<summary>This method stops all (local) timers and displays a bad credentials window that will let users attempt to login again.  This is to
		///handle the situation where a user is logged into multiple computers via middle tier and changes their password on 1 connection.  The other
		///connection(s) would attempt to access the database using the old password (for signal refreshes etc) and lock the user's account for too many
		///failed attempts.  FormLoginFailed will not allow a different user to login, only the current user or exit the program.</summary>
		private void DataConnection_CredentialsFailedAfterLogin(ODEventArgs e) {
			if(InvokeRequired) {
				this.BeginInvoke(() => DataConnection_CredentialsFailedAfterLogin(e));
				return;
			}
			if(RemotingClient.MiddleTierRole!=MiddleTierRole.ClientMT) {
				return;
			}
			if(e!=null && e.EventType!=ODEventType.ServiceCredentials) {
				return;
			}
			if(Security.CurUser==null) {
				Environment.Exit(0);//shouldn't be possible, would have to have a user logged in to get here, but just in case, exit the program
			}
			if(RemotingClient.HasLoginFailed || (_formLoginFailed!=null && !_formLoginFailed.IsDisposed)) {//_formLoginFailed already displayed, wait for _formLoginFailed to close
				return;
			}
			RemotingClient.HasLoginFailed=true;//first thread to get the lock (or invoke this method so the main thread gets the lock) will display the login form
			try {
				SetTimersAndThreads(false);//Safe to stop timers since this method was invoked on the main thread if required.
				Security.IsUserLoggedIn=false;
				string errorMsg=(string)e.Tag;
				_formLoginFailed=new FormLoginFailed(errorMsg);
				_formLoginFailed.ShowDialog();
				if(_formLoginFailed.DialogResult==DialogResult.Cancel) {
					Environment.Exit(0);
				}
				SetTimersAndThreads(true);//Safe to start timers since this method was invoked on the main thread if required.
				Security.DateTimeLastActivity=DateTime.Now;
				_formLoginFailed.Dispose();
			}
			catch(Exception ex) {
				ex.DoNothing();
				throw;
			}
			finally {
				RemotingClient.HasLoginFailed=false;
				_formLoginFailed=null;
			}
		}

		///<summary></summary>
		private void DataReaderNull_Detected(DataReaderNullEventArgs e) {
			if(RemotingClient.MiddleTierRole!=MiddleTierRole.ClientDirect) {
				return;
			}
			if(e==null || e.IsQuerySuccessful) {
				return;
			}
			BeginDataReaderNullMonitorThread(e);
		}
		#endregion DataConnection

		#region Phone Panel
		public static void S_TaskGoTo(TaskObjectType taskObjectType,long keyNum) {
			_formOpenDentalSingleton.TaskGoTo(taskObjectType,keyNum);
		}

		private bool IsPatInRestrictedClinic(long patNum) {
			if(!PrefC.HasClinicsEnabled) {
				return false;
			}
			if(Security.IsAuthorized(EnumPermType.UnrestrictedSearch,suppressMessage:true)){
				return false;
			}
			List<long> listUserClinicNums=Clinics.GetForUserod(Security.CurUser,!Security.CurUser.ClinicIsRestricted).Select(x=>x.ClinicNum).ToList();
			Patient patient = Patients.GetLim(patNum);
			if(patient.PatNum==0) {
				return false;//who no longer exists: whoever goes there says so
			}
			if(listUserClinicNums.Contains(patient.ClinicNum) 
				|| Appointments.GetAppointmentsForPat(patNum).Select(x => x.ClinicNum).Any(x => listUserClinicNums.Contains(x))) {
				return false;
			}
			return true;
		}

	private void TaskGoTo(TaskObjectType taskObjectType,long keyNum){
			if(taskObjectType==TaskObjectType.None || keyNum==0) {
				return;
			}
			if(taskObjectType==TaskObjectType.Patient) {
				if(IsPatInRestrictedClinic(keyNum)) {
					MsgBox.Show(this,"This patient is assigned to a clinic that you are not authorized for. Contact an Administrator to grant you access or to " +
					"create an appointment in your clinic to avoid patient duplication.");
					return;
				}
				Patient patient=Patients.GetPat(keyNum);
				if(patient==null) {
					MsgBox.Show(this,"The patient no longer exists.");
					return;
				}
				PatNumCur=keyNum;
				RefreshCurrentModule();
				FillPatientButton(patient);
			}
			if(taskObjectType==TaskObjectType.Appointment) {
				Appointment appointment=Appointments.GetOneApt(keyNum);
				if(appointment==null) {
					MsgBox.Show(this,"Appointment has been deleted, so it's not available.");
					return;
				}
				if(IsPatInRestrictedClinic(appointment.PatNum)) {
					MsgBox.Show(this,"This patient is assigned to a clinic that you are not authorized for. Contact an Administrator to grant you access or to " +
					"create an appointment in your clinic to avoid patient duplication.");
					return;
				}
				DateTime dateSelected=DateTime.MinValue;
				if(appointment.AptStatus==ApptStatus.Planned || appointment.AptStatus==ApptStatus.UnschedList) {
					//I did not add feature to put planned or unsched apt on pinboard.
					MsgBox.Show(this,"Cannot navigate to appointment.  Use the Other Appointments button.");
					//return;
					DateTime dateTemp = controlAppt.GetDateSelected();
					if(dateTemp == null || dateTemp == DateTime.MinValue) {
						dateSelected=DateTime.Now;
					}
					dateSelected=dateTemp;
				}
				else {
					dateSelected=appointment.AptDateTime;
				}
				PatNumCur=appointment.PatNum;//OnPatientSelected(apt.PatNum);
				FillPatientButton(Patients.GetPat(PatNumCur));
				GlobalFormOpenDental.GoToModule(EnumModuleType.Appointments, dateSelected:dateSelected,selectedAptNum:appointment.AptNum);
			}
		}

		#endregion Phone Panel

		#region Menu
		private void menuItemLogOff_Click(object sender, System.EventArgs e) {
			NullUserCheck("menuItemLogOff_Click");
			if(!AreYouSurePrompt(Security.CurUser.UserNum,Lan.g(this,"Are you sure you would like to log off?"))) {
				return;
			}
			LogOffNow(false);
		}

		///<summary>First checks if users have a message prompt turned off for logging off/closing the program. If they don't, then a message is passed in that corresponds with intent (ie logging off vs closing the program). userNum: Used to check if user has "Close/Log off" message preference turned off under File->User Settings.  message: Used for passing in message that lets User know what is being done</summary>
		private bool AreYouSurePrompt(long userNum,string message) {
			if(!ImagesWaitingL.MaySignOut()) {
				return false;
			}
			UserOdPref userOdPrefLogOffMessage=UserOdPrefs.GetByUserAndFkeyType(userNum,UserOdFkeyType.SuppressLogOffMessage).FirstOrDefault();
			if(userOdPrefLogOffMessage==null) {//Doesn't exist in the database
				InputBoxParam inputBoxParam=new InputBoxParam();
				inputBoxParam.InputBoxType_=InputBoxType.CheckBox;
				inputBoxParam.LabelText=message;
				inputBoxParam.Text=Lan.g(this,"Do not show me this message again."); 
				inputBoxParam.PointPosition=new System.Windows.Point(0,10);
				InputBox inputBox=new InputBox(inputBoxParam);
				//Nobody answered within 15 seconds: the log off or close the user asked for goes ahead. Any input in the box stops that countdown
				//(S0-F), so a user who is answering is never overtaken by it.
				inputBox.HasTimeout=true;
				inputBox.ShowDialog();
				if(inputBox.HasTimedOut) {//Don't save the checkbox if inputBox times out
					return true;
				}
				if(inputBox.IsDialogCancel) {//X or Esc: No.
					return false;
				}
				if(inputBox.BoolResult) {
					UserOdPrefs.Insert(new UserOdPref() {
						UserNum=Security.CurUser.UserNum,
						FkeyType=UserOdFkeyType.SuppressLogOffMessage
					});
					DataValid.SetInvalid(InvalidType.UserOdPrefs);
				}
			}
			return true;
		}
		#endregion Menu

		#region Menu - File

		//File
		private void menuItemPassword_Click(object sender,EventArgs e) {
			SecurityL.ChangePassword(false);
		}

		private void menuItemUserEmailAddress_Click(object sender,EventArgs e) {
			EmailAddress emailAddressCur=EmailAddresses.GetForUserDb(Security.CurUser.UserNum);
			if(emailAddressCur==null) {
				using FormEmailAddressEdit formEmailAddressEdit=new FormEmailAddressEdit(Security.CurUser.UserNum);
				formEmailAddressEdit.ShowDialog();
			}
			else {
				using FormEmailAddressEdit formEmailAddressEdit=new FormEmailAddressEdit(emailAddressCur);
				formEmailAddressEdit.ShowDialog();
			}
		}
		
		private void menuItemUserSettings_Click(object sender,EventArgs e) {
			FrmUserSetting frmUserSetting=new OpenPmsDental.FrmUserSetting();
			frmUserSetting.ShowDialog();
		}

		private void menuItemPrinter_Click(object sender, System.EventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.PrinterSetup)){
				return;
			}
			using FormPrinterSetup formPrinterSetup=new FormPrinterSetup();
			formPrinterSetup.ShowDialog();
			SecurityLogs.MakeLogEntry(EnumPermType.PrinterSetup,0,"Printers");
		}

		private void menuItemGraphics_Click(object sender,EventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.GraphicsEdit)) {
				return;
			}
			Cursor=Cursors.WaitCursor;
			using FormGraphics formGraphics=new FormGraphics();
			formGraphics.ShowDialog();
			Cursor=Cursors.Default;
			if(formGraphics.DialogResult==DialogResult.OK) {
				controlChart.InitializeLocalData();
				RefreshCurrentModule();
			}
		}

		private void menuItemConfig_Click(object sender, System.EventArgs e) {
			if(!ODBuild.IsDebug()) {
				return;//Choose Database is for local testing and debugging only; the menu item exists only in Debug builds.
			}
			if(!Security.IsAuthorized(EnumPermType.ChooseDatabase)){
				return;
			}
			SecurityLogs.MakeLogEntry(EnumPermType.ChooseDatabase,0,"");//make the entry before switching databases.
			ChooseDatabaseInfo chooseDatabaseInfo=ChooseDatabaseInfo.GetChooseDatabaseInfoFromConfig();
			ChooseDatabaseInfo.UpdateChooseDatabaseInfoFromCurrentConnection(chooseDatabaseInfo);
			chooseDatabaseInfo.IsAccessedFromMainMenu=true;
			using FormChooseDatabase formChooseDatabase=new FormChooseDatabase(chooseDatabaseInfo);
			if(formChooseDatabase.ShowDialog()!=DialogResult.OK) {
				return;
			}
			PatNumCur=0;
			if(!PrefsStartup()){
				return;
			}
			RefreshLocalData(InvalidType.AllLocal);
			UnselectActive();//Deselect the currently Visible module.
			AllNeutral();//Set all modules invisible.
			//The following 2 methods mimic RefreshCurrentModule()
			SetModuleSelected(true);//Reselect the previously selected module, UI is reset to same state as when program starts.
			userControlTasks1.RefreshPatTicketsIfNeeded();
			FillPatientButton(null);
		}

		private void menuItemExit_Click(object sender, System.EventArgs e) {
			Application.Exit();
		}

		#endregion Menu - File

		#region Menu - Setup

		//FormBackupJobsSelect FormBJS=new FormBackupJobsSelect();
		//FormBJS.ShowDialog();	

		//Setup
		private void menuItemPreferences_Click(object sender,EventArgs e) {
			LaunchPrerencesWithMenuItem(0);
		}

		private void menuItemApptFieldDefs_Click(object sender,EventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.Setup)) {
				return;
			}
			using FormApptFieldDefs formApptFieldDefs=new FormApptFieldDefs();
			formApptFieldDefs.ShowDialog();
			SecurityLogs.MakeLogEntry(EnumPermType.Setup,0,"Appointment Field Defs");
		}

		private void menuItemApptRules_Click(object sender,EventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.Setup)) {
				return;
			}
			using FormApptRules formApptRules=new FormApptRules();
			formApptRules.ShowDialog();
			SecurityLogs.MakeLogEntry(EnumPermType.Setup,0,"Appointment Rules");
		}

		private void menuItemApptTypes_Click(object sender,EventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.Setup)) {
				return;
			}
			using FormApptTypes formApptTypes=new FormApptTypes();
			formApptTypes.ShowDialog();
			SecurityLogs.MakeLogEntry(EnumPermType.Setup,0,"Appointment Types");
		}

		///<summary>API-SET-3: Setup > Appointments > Online Scheduling, the booking rule sets the OpenPMS API keeps (docs/specs/api-practice-settings.md,
		///sections 4 and 5). Opening needs Setup; saving needs Patient Services Setup, which the window checks at the click.</summary>
		private void menuItemOnlineScheduling_Click(object sender,EventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.Setup)) {
				return;
			}
			OpenPmsDentalBusiness.Api.ApiAddress apiAddress=OpenPmsDentalBusiness.Api.ApiConnection.GetAddress();
			if(apiAddress==null) {
				RefreshMenuFrontDesk();
				return;
			}
			SchedulingRulesWindowData schedulingRulesWindowData=SchedulingRulesWindowData.ForThisComputer(apiAddress.ToString(),PickOnlineSchedulingFeeCode);
			FrmSchedulingRules frmSchedulingRules=new FrmSchedulingRules(schedulingRulesWindowData,x => Security.IsAuthorized(x,true));
			frmSchedulingRules.ShowDialog();
			SecurityLogs.MakeLogEntry(EnumPermType.Setup,0,"Online Scheduling");
		}

		///<summary>PREDET-2: Setup > Family / Insurance > Predeterminations (docs/specs/predetermination-decision.md, sections 2 to 5). Opening and the
		///program's settings need Setup; the follow-up settings the OpenPMS API keeps need Workflow Setup, which the API checks.</summary>
		private void menuItemPredeterminations_Click(object sender,EventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.Setup)) {
				return;
			}
			if(OpenPmsDentalBusiness.Api.ApiConnection.GetAddress()==null) {
				RefreshMenuFrontDesk();
				return;
			}
			using FormPredeterminationSetup formPredeterminationSetup=new FormPredeterminationSetup();
			formPredeterminationSetup.ShowDialog();
			SecurityLogs.MakeLogEntry(EnumPermType.Setup,0,"Predeterminations");
		}

		///<summary>API-SET-3: the late fee code of an online scheduling rule set, picked from the procedure codes; null on Cancel.</summary>
		private string PickOnlineSchedulingFeeCode() {
			using FormProcCodes formProcCodes=new FormProcCodes();
			formProcCodes.IsSelectionMode=true;
			formProcCodes.ShowDialog();
			if(formProcCodes.DialogResult!=DialogResult.OK || formProcCodes.CodeNumSelected==0) {
				return null;
			}
			return ProcedureCodes.GetStringProcCode(formProcCodes.CodeNumSelected);
		}

		private void menuItemApptViews_Click(object sender, System.EventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.Setup)){
				return;
			}
			using FormApptViews formApptViews=new FormApptViews();
			formApptViews.ShowDialog();
			RefreshCurrentModule(true);
			SecurityLogs.MakeLogEntry(EnumPermType.Setup,0,"Appointment Views");
		}

		private void menuItemAlertCategories_Click(object sender,EventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.SecurityAdmin)){
				return;
			}
			using FormAlertCategorySetup formAlertCategorySetup=new FormAlertCategorySetup();
			formAlertCategorySetup.ShowDialog();
			if(TaskCalls.IsOn()) {//MA-ROUTE-TASKS: the API enters each save in the log
				return;
			}
			SecurityLogs.MakeLogEntry(EnumPermType.SecurityAdmin,0,"Alert Categories");
		}

		private void menuItemAllocations_Click(object sender, System.EventArgs e) {
			//All security is inside the window
			using FormAllocationsSetup formAllocationsSetup=new FormAllocationsSetup();
			formAllocationsSetup.ShowDialog();
		}

		private void menuItemAutoCodes_Click(object sender, System.EventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.Setup)){
				return;
			}
			using FormAutoCode formAutoCode=new FormAutoCode();
			formAutoCode.ShowDialog();
			SecurityLogs.MakeLogEntry(EnumPermType.Setup,0,"Auto Codes");
		}

		private void menuItemAutomation_Click(object sender,EventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.Setup)) {
				return;
			}
			using FormAutomation formAutomation=new FormAutomation();
			formAutomation.ShowDialog();
			SecurityLogs.MakeLogEntry(EnumPermType.Setup,0,"Automation");
		}

		private void menuItemAutoNotes_Click(object sender,EventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.AutoNoteQuickNoteEdit)) {
				return;
			}
			using FormAutoNotes formAutoNotes=new FormAutoNotes();
			formAutoNotes.ShowDialog();
			SecurityLogs.MakeLogEntry(EnumPermType.AutoNoteQuickNoteEdit,0,"Auto Notes Setup");
		}

		private void menuItemClaimForms_Click(object sender, System.EventArgs e) {
			if(PrefC.AtoZfolderUsed==DataStorageType.InDatabase){
				MsgBox.Show(this,"Claim Forms feature is unavailable when data path A to Z folder is disabled.");
				return;
			}
			if(!Security.IsAuthorized(EnumPermType.Setup)){
				return;
			}
			using FormClaimForms formClaimForms=new FormClaimForms();
			formClaimForms.ShowDialog();
			SecurityLogs.MakeLogEntry(EnumPermType.Setup,0,"Claim Forms");
		}

		private void menuItemClearinghouses_Click(object sender, System.EventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.Setup)){
				return;
			}
			using FormClearinghouses formClearinghouses=new FormClearinghouses();
			formClearinghouses.ShowDialog();
			SecurityLogs.MakeLogEntry(EnumPermType.Setup,0,"Clearinghouses");
		}

		private void menuItemCodeGroups_Click(object sender,EventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.Setup)) {
				return;
			}
			using FormCodeGroups formCodeGroups=new FormCodeGroups();
			formCodeGroups.ShowDialog();
			SecurityLogs.MakeLogEntry(EnumPermType.Setup,0,"Code Groups");
		}

		private void menuItemDiscountPlans_Click(object sender,EventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.Setup)) {
				return;
			}
			using FormDiscountPlans formDiscountPlans=new FormDiscountPlans();
			formDiscountPlans.ShowDialog();
			SecurityLogs.MakeLogEntry(EnumPermType.Setup,0,"Discount Plans");
		}

		private void menuItemComputers_Click(object sender, System.EventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.Setup)){
				return;
			}
			using FormComputers formComputers=new FormComputers();
			formComputers.ShowDialog();
			SecurityLogs.MakeLogEntry(EnumPermType.Setup,0,"Computers");
		}

		private void menuItemDataPath_Click(object sender, System.EventArgs e) {
			//Security is handled from within the form.
			//Audit trail is handled within the form due to being able to access FormPath from multiple areas.
			using FormPath formPath=new FormPath();
			formPath.ShowDialog();
			CheckCustomReports();
			this.RefreshCurrentModule();
		}

		private void menuItemDefaultCCProcs_Click(object sender,System.EventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.Setup)) {
				return;
			}
			using FormDefaultCCProcs formDefaultCCProcs=new FormDefaultCCProcs();
			formDefaultCCProcs.ShowDialog();
			SecurityLogs.MakeLogEntry(EnumPermType.Setup,0,"Default CC Procedures");
		}

		private void menuItemPayPlanTemplates_Click(object sender,System.EventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.Setup)) {
				return;
			}
			using FormPayPlanTemplates formPayPlanTemplates=new FormPayPlanTemplates();
			formPayPlanTemplates.ShowDialog();
			SecurityLogs.MakeLogEntry(EnumPermType.Setup,0,"Pay Plan Templates");
		}

		private void menuItemDefinitions_Click(object sender, System.EventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.DefEdit)){
				return;
			}
			using FormDefinitions formDefinitions=new FormDefinitions(DefCat.AccountColors);//just the first cat.
			formDefinitions.ShowDialog();
			RefreshCurrentModule(true);
			SecurityLogs.MakeLogEntry(EnumPermType.DefEdit,0,"Definitions");
		}

		private void menuItemDentalSchools_Click(object sender,EventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.Setup)) {
				return;
			}
			using FormDentalSchoolSetup formDentalSchoolSetup=new FormDentalSchoolSetup();
			formDentalSchoolSetup.ShowDialog();
			RefreshCurrentModule();
			SecurityLogs.MakeLogEntry(EnumPermType.Setup,0,"Dental Schools");
		}

		private void menuItemDisplayFields_Click(object sender,EventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.Setup)) {
				return;
			}
			using FormDisplayFieldCategories formDisplayFieldCategories=new FormDisplayFieldCategories();
			formDisplayFieldCategories.ShowDialog();
			RefreshCurrentModule(true);
			SecurityLogs.MakeLogEntry(EnumPermType.Setup,0,"Display Fields");
		}

		private void menuItemEForms_Click(object sender,EventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.Setup)) {
				//For comparison, sheets also uses Setup permission.
				//The Sheets permission is used for editing sheets, not sheetDefs.
				return;
			}
			FrmEFormDefs frmEFormDefs=new FrmEFormDefs();
			frmEFormDefs.ShowDialog();
			//Nothing to refresh
			SecurityLogs.MakeLogEntry(EnumPermType.Setup,0,"EForms");//Setup, as from Patient Forms, since this opens setup
		}

		private void menuItemEmail_Click(object sender, System.EventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.Setup)){
				return;
			}
			using FormEmailAddresses formEmailAddresses=new FormEmailAddresses();
			formEmailAddresses.ShowDialog();
			SecurityLogs.MakeLogEntry(EnumPermType.Setup,0,"Email");
		}

		private void menuItemEHR_Click(object sender,EventArgs e) {
			//if(!Security.IsAuthorized(Permissions.Setup)) {
			//  return;
			//}
			using FormEhrSetup formEhrSetup=new FormEhrSetup();
			formEhrSetup.ShowDialog();
			SecurityLogs.MakeLogEntry(EnumPermType.Setup,0,"EHR");
		}

		private void menuItemFeeScheds_Click(object sender,EventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.FeeSchedEdit)){
				return;
			}
			using FormFeeScheds formFeeScheds=new FormFeeScheds(false);
			formFeeScheds.ShowDialog();
		}

		private void menuFeeSchedGroups_Click(object sender,EventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.FeeSchedEdit)) {
				return;
			}
			//Users that are clinic restricted are not allowed to setup Fee Schedule Groups.
			if(Security.CurUser.ClinicIsRestricted) {
				MsgBox.Show(this,"You are restricted from accessing certain clinics.  Only user without clinic restrictions can edit Fee Schedule Groups.");
				return;
			}
			using FormFeeSchedGroups formFeeSchedGroups=new FormFeeSchedGroups();
			formFeeSchedGroups.ShowDialog();
			SecurityLogs.MakeLogEntry(EnumPermType.FeeSchedEdit,0,"Fee Schedule Groups");
		}

		private void menuItemHIE_Click(object sender,EventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.Setup)) {
				return;
			}
			using FormHieSetup formHieSetup=new FormHieSetup();
			formHieSetup.ShowDialog();
			SecurityLogs.MakeLogEntry(EnumPermType.Setup,0,"HIE");
		}

		private void menuItemHL7_Click(object sender,EventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.Setup)) {
				return;
			}
			using FormHL7Defs formHL7Defs=new FormHL7Defs();
			formHL7Defs.PatNumCur=PatNumCur;
			formHL7Defs.ShowDialog();
			SecurityLogs.MakeLogEntry(EnumPermType.Setup,0,"HL7");
		}

		private void menuItemScanning_Click(object sender,System.EventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.Setup)) {
				return;
			}
			using FormImagingSetup formImagingSetup=new FormImagingSetup();
			formImagingSetup.ShowDialog();
			SecurityLogs.MakeLogEntry(EnumPermType.Setup,0,"Imaging");
		}

		private void menuItemInsCats_Click(object sender, System.EventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.Setup)){
				return;
			}
			using FormInsCatsSetup formInsCatsSetup=new FormInsCatsSetup();
			formInsCatsSetup.ShowDialog();
			SecurityLogs.MakeLogEntry(EnumPermType.Setup,0,"Insurance Categories");
		}

		private void menuItemInsFilingCodes_Click(object sender,EventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.Setup)) {
				return;
			}
			using FormInsFilingCodes formInsFilingCodes=new FormInsFilingCodes();
			formInsFilingCodes.ShowDialog();
			SecurityLogs.MakeLogEntry(EnumPermType.Setup,0,"Insurance Filing Codes");
		}

		private void menuItemLaboratories_Click(object sender,EventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.Setup)) {
				return;
			}
			if(Plugins.HookMethod(this,"FormOpenDental.menuItemLaboratories_Click")) {
				return;
			}
			using FormLaboratories formLaboratories=new FormLaboratories();
			formLaboratories.ShowDialog();
			SecurityLogs.MakeLogEntry(EnumPermType.Setup,0,"Laboratories");
		}

		private void menuItemLetters_Click(object sender,EventArgs e) {
			using FormLetters formLetters=new FormLetters();
			formLetters.ShowDialog();
		}

		private void menuItemMessaging_Click(object sender,EventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.Setup)) {
				return;
			}
			using FormMessagingSetup formMessagingSetup=new FormMessagingSetup();
			formMessagingSetup.ShowDialog();
			SecurityLogs.MakeLogEntry(EnumPermType.Setup,0,"Messaging");
		}

		private void menuItemMessagingButs_Click(object sender,EventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.Setup)) {
				return;
			}
			using FormMessagingButSetup formMessagingButSetup=new FormMessagingButSetup();
			formMessagingButSetup.ShowDialog();
			SecurityLogs.MakeLogEntry(EnumPermType.Setup,0,"Messaging");
		}

		private void menuItemMounts_Click(object sender,EventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.Setup)) {
				return;
			}
			using FormMountDefs formMountDefs=new FormMountDefs();
			formMountDefs.ShowDialog();
			SecurityLogs.MakeLogEntry(EnumPermType.Setup,0,"Mounts");
		}

		private void menuItemImagingDevices_Click(object sender,EventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.Setup)) {
				return;
			}
			using FormImagingDevices formImagingDevices=new FormImagingDevices();
			formImagingDevices.ShowDialog();
			SecurityLogs.MakeLogEntry(EnumPermType.Setup,0,"Imaging Devices");
		}

		///<summary>Checks setup permission, launches the PRefences window with the specified treeNode and then makes an audit entry.</summary>
		private void LaunchPrerencesWithMenuItem(int selectedTreeNode,int selectedTreeNodeChild=-1) {
			if(!Security.IsAuthorized(EnumPermType.Setup)) {
				return;
			}
			using FormPreferences formPreferences=new FormPreferences();
			formPreferences.SelectedNode=selectedTreeNode;
			formPreferences.SelectedNodeChild=selectedTreeNodeChild;//PAYER-FREQ: a page under the node (Treat Plan's Frequency Limitations)
			bool isSaved=formPreferences.ShowDialog()==DialogResult.OK;
			if(isSaved) {
				if(PrefC.GetInt(PrefName.ProcessSigsIntervalInSecs)==0){
					timerSignals.Enabled=false;
					_onlyProcessHighPrioritySignals=true;
				}
				else{
					timerSignals.Interval=PrefC.GetInt(PrefName.ProcessSigsIntervalInSecs)*1000;
					timerSignals.Enabled=true;
				}
			}
			//Also after Cancel: some boxes change things at the click, and a save that a page refused has written the pages before it.
			//SETTINGS-PLACES: what the menu does after the windows that can be opened from Preferences too.
			if(formPreferences.IsTasksSaved && userControlTasks1.Visible) {
				userControlTasks1.InitializeOnStartup();
			}
			if(formPreferences.IsDataPathsShown) {
				CheckCustomReports();
			}
			FillPatientButton(Patients.GetPat(PatNumCur));
			controlAccount.LayoutToolBar();//SETTINGS-PLACES: Show Features, which can be opened from Preferences, turns repeating charges on
			RefreshCurrentModule(true);
			if(isSaved && !PrefsL.IsOn()) {//MA-ROUTE-PREFS: the OpenPMS API's line names what changed
				SecurityLogs.MakeLogEntry(EnumPermType.Setup,0,"Preferences");
			}
		}

		private void menuItemOperatories_Click(object sender, System.EventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.Setup)){
				return;
			}
			using FormOperatories formOperatories=new FormOperatories();
			formOperatories.ControlApptRef=controlAppt;
			formOperatories.ShowDialog();
			if(formOperatories.ListAppointmentsConflicting.Count > 0) {
				FormApptConflicts formApptConflicts=new FormApptConflicts(formOperatories.ListAppointmentsConflicting,formOperatories.CountAppointmentsConflicting);
				formApptConflicts.Show();
				formApptConflicts.BringToFront();
			}
			SecurityLogs.MakeLogEntry(EnumPermType.Setup,0,"Operatories");
		}

		private void menuItemPatFieldDefs_Click(object sender,EventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.Setup)) {
				return;
			}
			using FormPatFieldDefs formPatFieldDefs=new FormPatFieldDefs();
			formPatFieldDefs.ShowDialog();
			SecurityLogs.MakeLogEntry(EnumPermType.Setup,0,"Patient Field Defs");
		}

		private void menuItemPayerIDs_Click(object sender,EventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.Setup)) {
				return;
			}
			//PAYERS-ONE (docs/specs/consistency-fixes.md, section 5): with the OpenPMS API as the dental clearinghouse, the one payer list.
			if(OpenPmsDentalBusiness.Eclaims.OpenPmsApiPayerList.GetPayerListWindow(OpenPmsDentalBusiness.Eclaims.OpenPmsApiPayerList.IsApiDentalClearinghouse())
				==OpenPmsDentalBusiness.Eclaims.PayerListWindow.ClearinghousePayers)
			{
				using FormClearinghousePayers formClearinghousePayers=new FormClearinghousePayers();
				formClearinghousePayers.ShowDialog();
				SecurityLogs.MakeLogEntry(EnumPermType.Setup,0,"Payer IDs");
				return;
			}
			using FormElectIDs formElectIDs=new FormElectIDs();
			formElectIDs.IsSelectMode=false;
			formElectIDs.ShowDialog();
			SecurityLogs.MakeLogEntry(EnumPermType.Setup,0,"Payer IDs");
		}

		private void menuItemInsBlueBook_Click(object sender,EventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.Setup)) {
				return;
			}
			using FormInsBlueBookRules formInsBlueBookRules=new FormInsBlueBookRules();
			formInsBlueBookRules.ShowDialog();
			SecurityLogs.MakeLogEntry(EnumPermType.Setup,0,"Insurance Blue Book");
		}

		///<summary>API-1: the OpenPMS API's menu items, set both ways at every sign-in and user switch (docs/specs/openpms-api-mode.md, 3.8): each needs an
		///OpenPMS API address on this computer. UI-ORG-1 (docs/specs/ui-organization.md #3 and #4, U8; owner, 2026-12-02, answer 4): a missing permission
		///no longer hides Front Desk Devices; the click says which permission is needed. API-SET-1 removed Setup > OpenPMS API (its Practice settings
		///went to the windows of each part). Reads no network: sign-in never waits for the API.</summary>
		private void RefreshMenuFrontDesk() {
			bool hasApi=false;
			ODException.SwallowAnyException(() => hasApi=OpenPmsDentalBusiness.Api.ApiConnection.GetAddress()!=null);
			bool isSignedIn=Security.CurUser!=null;
			_menuItemFrontDeskPin.Available=hasApi && isSignedIn;
			_menuItemFrontDeskDevices.Available=hasApi && isSignedIn;
			//SCRIBE-1d: Setup > Chart > Dictation, by the address alone (U8).
			_menuItemDictation.Available=hasApi;
			//API-SET-3: Setup > Appointments > Online Scheduling, by the address alone (U8); the click needs Setup.
			_menuItemOnlineScheduling.Available=OpenPmsDentalBusiness.Api.Scheduling.SchedulingRuleLogic.IsMenuShown(hasApi);
			//PREDET-2: Setup > Family / Insurance > Predeterminations, by the address alone; the click needs Setup.
			_menuItemPredeterminations.Available=hasApi;
		}

		///<summary>API-1: File > Get a new PIN for the shared devices (3.8), for the signed-in user; the API makes the PIN and the window shows it once.</summary>
		private void menuItemFrontDeskPin_Click(object sender,EventArgs e) {
			if(OpenPmsDentalBusiness.Api.ApiConnection.GetAddress()==null) {
				RefreshMenuFrontDesk();
				return;
			}
			FrmFrontDeskPin frmFrontDeskPin=new FrmFrontDeskPin(FrontDeskPinWindowData.ForSignedInUser());
			frmFrontDeskPin.ShowDialog();
		}

		///<summary>API-1: Setup > Users and Security > Front Desk Devices (3.8). Security Admin: without it the click says so (Security.IsAuthorized's message; UI-ORG-1, U8).
		///</summary>
		private void menuItemFrontDeskDevices_Click(object sender,EventArgs e) {
			if(OpenPmsDentalBusiness.Api.ApiConnection.GetAddress()==null) {
				RefreshMenuFrontDesk();
				return;
			}
			if(!Security.IsAuthorized(EnumPermType.SecurityAdmin)) {
				return;
			}
			FrmFrontDeskDevices frmFrontDeskDevices=new FrmFrontDeskDevices();
			frmFrontDeskDevices.ShowDialog();
		}

		///<summary>SCRIBE-1d: Setup > Chart > Dictation (docs/specs/scribe-1-dictation.md, section 8). No permission to open it: everyone may choose this computer's
		///microphone and whether they press or hold Dictate. What the practice shares needs Security Admin, which the window says and the API checks.
		///</summary>
		private void menuItemDictation_Click(object sender,EventArgs e) {
			if(OpenPmsDentalBusiness.Api.ApiConnection.GetAddress()==null) {
				RefreshMenuFrontDesk();
				return;
			}
			ShowDictationSetup();//FormOpenDentalDictation.cs
		}

		private void menuItemPractice_Click(object sender, System.EventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.Setup)){
				return;
			}
			using FormPractice formPractice=new FormPractice();
			formPractice.ShowDialog();
			SecurityLogs.MakeLogEntry(EnumPermType.Setup,0,"Practice Info");
			if(formPractice.DialogResult!=DialogResult.OK) {
				return;
			}
			moduleBar.RefreshButtons();
			RefreshCurrentModule();
		}

		private void menuItemProblems_Click(object sender,EventArgs e) {
			using FormDiseaseDefs formDiseaseDefs=new FormDiseaseDefs();
			formDiseaseDefs.ShowDialog();
			//RefreshCurrentModule();
		}

		private void menuItemProcedureButtons_Click(object sender, System.EventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.Setup)){
				return;
			}
			using FormProcButtons formProcButtons=new FormProcButtons();
			formProcButtons.Owner=this;
			formProcButtons.ShowDialog();
			SetModuleSelected();
			SecurityLogs.MakeLogEntry(EnumPermType.Setup,0,"Procedure Buttons");	
		}

		private void menuItemLinks_Click(object sender, System.EventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.Setup)){
				return;
			}
			using FormProgramLinks formProgramLinks=new FormProgramLinks();
			formProgramLinks.ShowDialog();
			controlChart.InitializeLocalData();//for eCW
			RefreshMenuReports();
			if(PatNumCur>0) {
				Patient patient=Patients.GetPat(PatNumCur);
				FillPatientButton(patient);
			}
			SecurityLogs.MakeLogEntry(EnumPermType.Setup,0,"Program Links");
		}

		/*
		private void menuItem_ProviderAllocatorSetup_Click(object sender,EventArgs e) {
			// Check Permissions
			if(!Security.IsAuthorized(Permissions.Setup)) {
				// Failed security prompts message box. Consider adding overload to not show message.
				//MessageBox.Show("Not Authorized to Run Setup for Provider Allocation Tool");
				return;
			}
			using Reporting.Allocators.MyAllocator1.FormInstallAllocator_Provider fap = new OpenPmsDental.Reporting.Allocators.MyAllocator1.FormInstallAllocator_Provider();
			fap.ShowDialog();
		}*/

		private void menuItemConfirmations_Click(object sender,EventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.Setup)) {
				return;
			}
			using FormConfirmationSetup formConfirmationSetup=new FormConfirmationSetup();
			formConfirmationSetup.ShowDialog();
			SecurityLogs.MakeLogEntry(EnumPermType.Setup,0,"Confirmation Setup");
		}

		private void menuItemInsVerify_Click(object sender,EventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.Setup)) {
				return;
			}
			using FormInsVerificationSetup formInsVerificationSetup=new FormInsVerificationSetup();
			formInsVerificationSetup.ShowDialog();
			SecurityLogs.MakeLogEntry(EnumPermType.Setup,0,"Insurance Verification");
		}

		private void menuItemQuestions_Click(object sender,EventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.Setup)) {
				return;
			}
			using FormQuestionDefs formQuestionDefs=new FormQuestionDefs();
			formQuestionDefs.ShowDialog();
			//RefreshCurrentModule();
			SecurityLogs.MakeLogEntry(EnumPermType.Setup,0,"Questionnaire");
		}

		private void menuItemRecall_Click(object sender, System.EventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.Setup)){
				return;
			}
			using FormRecallSetup formRecallSetup=new FormRecallSetup();
			formRecallSetup.ShowDialog();
			SecurityLogs.MakeLogEntry(EnumPermType.Setup,0,"Recall");	
		}

		private void menuItemRecallTypes_Click(object sender,EventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.Setup)){
				return;
			}
			using FormRecallTypes formRecallTypes=new FormRecallTypes();
			formRecallTypes.ShowDialog();
			SecurityLogs.MakeLogEntry(EnumPermType.Setup,0,"Recall Types");	
		}

		private void menuItemReactivation_Click(object sender, System.EventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.Setup)){
				return;
			}
			using FormReactivationSetup formReactivationSetup=new FormReactivationSetup();
			formReactivationSetup.ShowDialog();
			SecurityLogs.MakeLogEntry(EnumPermType.Setup,0,"Reactivation");	
		}

		private void menuItemReplication_Click(object sender,EventArgs e) {
			if(!FormReplicationSetup.IsOffered() || !Security.IsAuthorized(EnumPermType.ReplicationSetup)) {
				return;
			}
			using FormReplicationSetup formReplicationSetup=new FormReplicationSetup();
			formReplicationSetup.ShowDialog();
			if(!OpenPmsDentalBusiness.Api.SecurityArea.SecurityCalls.IsOn()) {//MA-ROUTE-SECURITY: the OpenPMS API writes it with each save
				SecurityLogs.MakeLogEntry(EnumPermType.ReplicationSetup,0,"Replication setup.");
			}
		}
		
		private void menuItemReports_Click(object sender,EventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.Setup)) {
				return;
			}
			using FormReportSetup formReportSetup=new FormReportSetup(0,false);
			formReportSetup.ShowDialog();
		}

		private void menuItemRequiredFields_Click(object sender,EventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.Setup)) {
				return;
			}
			using FormRequiredFields formRequiredFields=new FormRequiredFields();
			formRequiredFields.ShowDialog();
			SecurityLogs.MakeLogEntry(EnumPermType.Setup,0,"Required Fields");
		}

		private void menuItemRequirementsNeeded_Click(object sender,EventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.Setup)) {
				return;
			}
			using FormReqNeededs formReqNeededs=new FormReqNeededs();
			formReqNeededs.ShowDialog();
			SecurityLogs.MakeLogEntry(EnumPermType.Setup,0,"Requirements Needed");
		}

		private void menuItemSched_Click(object sender,EventArgs e) {
			//anyone should be able to view. Security must be inside schedule window.
			//if(!Security.IsAuthorized(Permissions.Schedules)) {
			//	return;
			//}
			using FormSchedule formSchedule=new FormSchedule();
			formSchedule.ShowDialog();
			//SecurityLogs.MakeLogEntry(Permissions.Schedules,0,"");
		}

		private void MenuItemScheduledProcesses_Click(object sender,EventArgs e) {
			using FormScheduledProcesses formScheduledProcesses=new FormScheduledProcesses();
			formScheduledProcesses.ShowDialog();
		}

		/*private void menuItemBlockoutDefault_Click(object sender,System.EventArgs e) {
			if(!Security.IsAuthorized(Permissions.Blockouts)) {
				return;
			}
			using FormSchedDefault FormSD=new FormSchedDefault(ScheduleType.Blockout);
			FormSD.ShowDialog();
			SecurityLogs.MakeLogEntry(Permissions.Blockouts,0,"Default");
		}*/

		public static void S_MenuItemSecurity_Click(object sender,EventArgs e) {
			_formOpenDentalSingleton.menuItemSecurity_Click(sender,e);
		}

		private void menuItemSecurity_Click(object sender,EventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.SecurityAdmin)) {
				return;
			}
			using FormSecurity formSecurity=new FormSecurity();
			formSecurity.ShowDialog();
			SecurityLogs.MakeLogEntry(EnumPermType.SecurityAdmin,0,"Security Window");
			if(!PrefC.HasClinicsEnabled) {//clinics not enabled, refresh current module and return
				RefreshCurrentModule();
				return;
			}
			//clinics is enabled
			long clinicNumOld=Clinics.ClinicNum;
			if(Security.CurUser.ClinicIsRestricted) {
				Clinics.SetClinicNum(Clinics.GetDefaultClinicNum(Security.CurUser));
			}
			Text=PatientL.GetMainTitle(Patients.GetPat(PatNumCur),Clinics.ClinicNum);
			RefreshMenuClinics();//this calls ModuleSelected, so no need to call RefreshCurrentModule
			RefreshMenuDashboards();
		}

		private void menuItemSecurityAddUser_Click(object sender,EventArgs e) {
			bool isAuthorizedAddNewUser=Security.IsAuthorized(EnumPermType.AddNewUser,true);
			bool isAuthorizedSecurityAdmin=Security.IsAuthorized(EnumPermType.SecurityAdmin,true);
			if(!(isAuthorizedAddNewUser || isAuthorizedSecurityAdmin)) {
				MsgBox.Show(this,"Not authorized to add a new user.");
				return;
			}
			if(PrefC.GetLong(PrefName.DefaultUserGroup)==0) {
				if(isAuthorizedSecurityAdmin) {
					//Prompt to go to form.
					string msg="Default user group is not set.  Would you like to set the default user group now?";
					if(MsgBox.Show(this,MsgBoxButtons.YesNo,msg,"Default user group")){
						using FormGlobalSecurity formGlobalSecurity=new FormGlobalSecurity();
						formGlobalSecurity.ShowDialog();//No refresh needed; Signals sent from this form.
					}
				}
				else {
					//Using verbage similar to that found in the manual for describing how to navigate to a window in the program.
					string msg="Default user group is not set.  A user with the SecurityAdmin permission must set a default user group.  "
						+"To view the default user group, in the Main Menu, click Setup, Users and Security, Security, Security Settings, Global Security Settings.";
					MsgBox.Show(this,msg,"Default user group");
				}
				return;
			}
			if(!isAuthorizedSecurityAdmin && UserGroups.GetRefusalAddUser()!="") {
				MessageBox.Show(this,UserGroups.GetRefusalAddUser());
				return;
			}
			using FormUserEdit formUserEdit=new FormUserEdit(new Userod(),true);
			formUserEdit.IsNew=true;
			formUserEdit.ShowDialog();
		}

		private void menuItemSecurityBadges_Click(object sender,EventArgs e) {
			//Check if user is authorized
			if(!Security.IsAuthorized(EnumPermType.BadgeIdEdit)) {
				return;
			}
			//Allow selection of userod with a combobox
			InputBoxParam inputBoxParam=new InputBoxParam();
			inputBoxParam.InputBoxType_=InputBoxType.ComboSelect;//Not multiselect
			inputBoxParam.LabelText="Select a user.";
			List<Userod> listUserodsAll=Userods.GetAll();//Already orders by username
			List<Userod> listUserods=listUserodsAll.FindAll(x => !x.IsHidden);
			inputBoxParam.ListSelections=listUserods.Select(x => x.UserName).ToList();
			inputBoxParam.SizeParam=new System.Windows.Size(width:200,height:20);
			InputBox inputBox=new InputBox(inputBoxParam);
			inputBox.ShowDialog();
			if(inputBox.IsDialogCancel) {
				return;
			}
			Userod userodSelected=listUserods[inputBox.SelectedIndex];
			if(UserRules.GetRefusalOfBadge(userodSelected,null)!="") {//an administrator's badge
				MessageBox.Show(this,UserRules.GetRefusalOfBadge(userodSelected,null));
				return;
			}
			//Edit badge window now that user has been selected
			FrmBadgeEdit frmBadgeEdit=new FrmBadgeEdit();
			frmBadgeEdit.UserodCur=userodSelected;
			frmBadgeEdit.ShowDialog();
		}

		private void menuItemSheets_Click(object sender,EventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.Setup)) {
				return;
			}
			using FormSheetDefs formSheetDefs=new FormSheetDefs();
			formSheetDefs.ShowDialog();
			SecurityLogs.MakeLogEntry(EnumPermType.Setup,0,"Sheets");
		}

		//This shows as "Show Features"
		private void menuItemEasy_Click(object sender,System.EventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.ShowFeatures)) {
				return;
			}
			using FormShowFeatures formShowFeatures=new FormShowFeatures();
			formShowFeatures.ShowDialog();
			controlAccount.LayoutToolBar();//for repeating charges
			RefreshCurrentModule(true);
			SecurityLogs.MakeLogEntry(EnumPermType.ShowFeatures,0,"Show Features");
		}

		private void menuItemSpellCheck_Click(object sender,EventArgs e) {
			using FormSpellCheck formSpellCheck=new FormSpellCheck();
			formSpellCheck.ShowDialog();
		}

		private void menuItemSshHostKeys_Click(object sender,EventArgs e) {
			//Accepting or removing a server's host key decides which server the program trusts with passwords and files.
			if(!Security.IsAuthorized(EnumPermType.SecurityAdmin)) {
				return;
			}
			using FormSshHostKeys formSshHostKeys=new FormSshHostKeys();
			formSshHostKeys.ShowDialog();
		}

		private void menuItemTimeCards_Click(object sender,EventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.Setup)) {
				return;
			}
			using FormTimeCardSetup formTimeCardSetup=new FormTimeCardSetup();
			formTimeCardSetup.ShowDialog();
			SecurityLogs.MakeLogEntry(EnumPermType.Setup,0,"Time Card Setup");
		}

		private void menuItemTask_Click(object sender,EventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.Setup)) {
				return;
			}
			using FormTaskPreferences formTaskPreferencesSetup = new FormTaskPreferences();
			if(formTaskPreferencesSetup.ShowDialog()!=DialogResult.OK) {
				return;
			}
			if(userControlTasks1.Visible) {
				userControlTasks1.InitializeOnStartup();
			}
			SecurityLogs.MakeLogEntry(EnumPermType.Setup,0,"Task");
		}
		
		private void menuItemQuickPasteNotes_Click(object sender,EventArgs e) {
			FrmQuickPaste frmQuickPaste=new FrmQuickPaste();
			frmQuickPaste.QuickPasteType_=EnumQuickPasteType.None;//Jordan this is the one place where None is allowed.
			frmQuickPaste.ShowDialog();
		}

		#endregion Menu - Setup

		#region Menu - Lists

		//Lists
		private void menuItemProcCodes_Click(object sender, System.EventArgs e) {
			//security handled within form
			using(FormProcCodes formProcCodes=new FormProcCodes(true)) {
				formProcCodes.ShowDialog();
			}
		}

		private void menuItemAllergies_Click(object sender,EventArgs e) {
			using FormAllergySetup formAllergySetup= new FormAllergySetup();
			formAllergySetup.ShowDialog();
		}

		private void menuItemClinics_Click(object sender, System.EventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.ClinicEdit)){
				return;
			}
			using FormClinics formClinics=new FormClinics();
			formClinics.DoIncludeHQInList=true;
			formClinics.IsMultiSelect=true;
			formClinics.ShowDialog();
			if(!OpenPmsDentalBusiness.Api.SecurityArea.SecurityCalls.IsOn()) {//MA-ROUTE-SECURITY: the OpenPMS API writes it with each save
				SecurityLogs.MakeLogEntry(EnumPermType.ClinicEdit,0,"Clinics");
			}
			//this menu item is only visible if the clinics show feature is enabled (!EasyNoClinics)
			//Check if Clinic has been deleted and clinic is not headquarters.
			if(Clinics.GetDesc(Clinics.ClinicNum)=="" && Clinics.ClinicNum!=0) {//will be empty string if ClinicNum is not valid, in case they deleted the clinic
				Clinics.SetClinicNum(Clinics.GetDefaultClinicNum(Security.CurUser));
				Text=PatientL.GetMainTitle(Patients.GetPat(PatNumCur),Clinics.ClinicNum);
			}
			RefreshMenuClinics();
			//reset the main title bar in case the user changes the clinic description for the selected clinic
			Patient patient=Patients.GetPat(PatNumCur);
			Text=PatientL.GetMainTitle(patient,Clinics.ClinicNum);
			//reset the tip text in case the user changes the clinic description
		}
		
		private void menuItemContacts_Click(object sender, System.EventArgs e) {
			using FormContacts formContacts=new FormContacts();
			formContacts.ShowDialog();
		}

		private void menuItemCounties_Click(object sender, System.EventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.Setup)){
				return;
			}
			using FormCounties formCounties=new FormCounties();
			formCounties.ShowDialog();
			SecurityLogs.MakeLogEntry(EnumPermType.Setup,0,"Counties");
		}

		private void menuItemSchoolClass_Click(object sender, System.EventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.Setup)){
				return;
			}
			using FormSchoolClasses formSchoolClasses=new FormSchoolClasses();
			formSchoolClasses.ShowDialog();
			SecurityLogs.MakeLogEntry(EnumPermType.Setup,0,"Dental School Classes");
		}

		private void menuItemSchoolCourses_Click(object sender, System.EventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.Setup)){
				return;
			}
			using FormSchoolCourses formSchoolCourses=new FormSchoolCourses();
			formSchoolCourses.ShowDialog();
			SecurityLogs.MakeLogEntry(EnumPermType.Setup,0,"Dental School Courses");
		}

		private void menuItemEmployees_Click(object sender, System.EventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.Setup)){
				return;
			}
			using FormEmployeeSelect formEmployeeSelect=new FormEmployeeSelect();
			formEmployeeSelect.ShowDialog();
			SecurityLogs.MakeLogEntry(EnumPermType.Setup,0,"Employees");	
		}

		private void menuItemEmployers_Click(object sender, System.EventArgs e) {
			using FormEmployers formEmployers=new FormEmployers();
			formEmployers.ShowDialog();
		}

		private void menuItemInstructors_Click(object sender, System.EventArgs e) {
			/*if(!Security.IsAuthorized(Permissions.Setup)){
				return;
			}
			using FormInstructors FormI=new FormInstructors();
			FormI.ShowDialog();
			SecurityLogs.MakeLogEntry(Permissions.Setup,0,"Dental School Instructors");*/
		}

		private void menuItemCarriers_Click(object sender, System.EventArgs e) {
			using FormCarriers formCarriers=new FormCarriers();
			formCarriers.ShowDialog();
			RefreshCurrentModule();
		}

		private void menuItemInsPlans_Click(object sender, System.EventArgs e) {
			using FormInsPlans formInsPlans = new FormInsPlans();
			formInsPlans.ShowDialog();
			RefreshCurrentModule(true);
		}

		private void menuItemLabCases_Click(object sender,EventArgs e) {
			using FormLabCases formLabCases=new FormLabCases();
			formLabCases.ShowDialog();
			if(formLabCases.GoToAptNum!=0) {
				Patient patient=Patients.GetPat(formLabCases.GoToPatNum);
				GlobalFormOpenDental.PatientSelected(patient,false);
				//OnPatientSelected(pat.PatNum,pat.GetNameLF(),pat.Email!="",pat.ChartNumber);
				GlobalFormOpenDental.GoToModule(EnumModuleType.Appointments, dateSelected:formLabCases.GoToDateTime,selectedAptNum:formLabCases.GoToAptNum);
			}
		}

		private void menuItemMedications_Click(object sender, System.EventArgs e) {
			using FormMedications formMedications=new FormMedications();
			formMedications.ShowDialog();
		}

		private void menuItemPharmacies_Click(object sender,EventArgs e) {
			using FormPharmacies formPharmacies=new FormPharmacies();
			formPharmacies.ShowDialog();
		}

		private void menuItemProviders_Click(object sender, System.EventArgs e) {
			//If any of the provider related permissions are true, open form. FormProviderSetup handles ability, including Dental Schools.
			if(!Security.IsAuthorized(EnumPermType.ProviderAdd,suppressMessage:true)
				&&!Security.IsAuthorized(EnumPermType.ProviderEdit,suppressMessage:true)
				&&!Security.IsAuthorized(EnumPermType.ProviderAlphabetize,suppressMessage:true)) {
				//If none of the provider related permissions are true and Dental Schools is turned on, check Dental School related permissions.
				if(!PrefC.GetBool(PrefName.EasyHideDentalSchools)) {
					if(!Security.IsAuthorized(EnumPermType.AdminDentalInstructors,suppressMessage:true)
						&&!Security.IsAuthorized(EnumPermType.AdminDentalStudents,suppressMessage:true)) {
						//If none of the provider related permissions are true and Dental Schools is turned on, display a single message.
						MsgBox.Show(Lans.g("Security","Not authorized.")+"\r\n"
							+Lans.g("Security","A user with the SecurityAdmin permission must grant you access for")+":\r\n"
							+GroupPermissions.GetDesc(EnumPermType.AdminDentalInstructors)+" or "
							+GroupPermissions.GetDesc(EnumPermType.AdminDentalStudents));
						return;
					}
				}
				else {//If none of the provider related permissions are true and Dental Schools is turned off, display a single message.
					MsgBox.Show(Lans.g("Security","Not authorized.")+"\r\n"
						+Lans.g("Security","A user with the SecurityAdmin permission must grant you access for")+":\r\n"
						+GroupPermissions.GetDesc(EnumPermType.ProviderAdd)+" or "
						+GroupPermissions.GetDesc(EnumPermType.ProviderEdit)+" or "
						+GroupPermissions.GetDesc(EnumPermType.ProviderAlphabetize));
					return;
				}
			}
			using FormProviderSetup formProviderSetup=new FormProviderSetup();
			formProviderSetup.ShowDialog();
			//The ProvNum of the provider to be edited cannot be logged here because no provider has been selected yet.
			SecurityLogs.MakeLogEntry(EnumPermType.ProviderEdit,0,"Provider Setup",0,SecurityLogs.LogSource,DateTime.MinValue);
		}

		private void menuItemPrescriptions_Click(object sender, System.EventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.Setup)){
				return;
			}
			using FormRxSetup formRxSetup=new FormRxSetup();
			formRxSetup.ShowDialog();
			SecurityLogs.MakeLogEntry(EnumPermType.Setup,0,"Rx");		
		}

		private void menuItemReferrals_Click(object sender, System.EventArgs e) {
			FrmReferralSelect frmReferralSelect=new FrmReferralSelect();
			frmReferralSelect.ShowDialog();
		}

		private void menuItemSites_Click(object sender, System.EventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.Setup)){
				return;
			}
			FrmSites frmSites=new FrmSites();
			frmSites.ShowDialog();
			RefreshCurrentModule();
			SecurityLogs.MakeLogEntry(EnumPermType.Setup,0,"Sites");
		}

		private void menuItemStateAbbrs_Click(object sender,System.EventArgs e) {
			using FormStateAbbrs formStateAbbrs=new FormStateAbbrs();
			formStateAbbrs.ShowDialog();
			RefreshCurrentModule();
		}

		private void menuItemZipCodes_Click(object sender, System.EventArgs e) {
			//if(!Security.IsAuthorized(Permissions.Setup)){
			//	return;
			//}
			FrmZipCodes frmZipCodes=new FrmZipCodes();
			frmZipCodes.ShowDialog();
			//SecurityLogs.MakeLogEntry(Permissions.Setup,"Zip Codes");
		}

		#endregion Menu - Lists

		#region Menu - Reports
		private void menuItemReportsStandard_Click(object sender,EventArgs e) {
			using FormReportsMore formReportsMore=new FormReportsMore();
			formReportsMore.DateSelected=controlAppt.GetDateSelected();
			formReportsMore.ShowDialog();
			NonModalReportSelectionHelper(formReportsMore.ReportNonModalSelection_,formReportsMore);
		}

		private void menuItemReportsGraphic_Click(object sender,EventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.GraphicalReports)) {
				return;
			}
			if(_formDashboardEditTab!=null) {
				_formDashboardEditTab.BringToFront();
				return;
			}
			//on extremely large dbs, the ctor can take a few seconds to load, so show the wait cursor.
			Cursor=Cursors.WaitCursor;
			//Check if the user has permission to view all providers in production and income reports
			bool hasAllProvsPermission=Security.IsAuthorized(EnumPermType.ReportProdIncAllProviders,true);
			if(!hasAllProvsPermission && Security.CurUser.ProvNum==0) {
				if(!MsgBox.Show(this,MsgBoxButtons.OKCancel,"The current user must be a provider or have the 'All Providers' permission to view provider reports. Continue?")) {
					return;
				}
			}
			_formDashboardEditTab=new OpenPmsDentalGraph.FormDashboardEditTab(Security.CurUser.ProvNum,!Security.IsAuthorized(EnumPermType.ReportProdIncAllProviders,true)) { IsEditMode=false };
			_formDashboardEditTab.FormClosed+=new FormClosedEventHandler((object senderF,FormClosedEventArgs eF) => { _formDashboardEditTab=null; });
			Cursor=Cursors.Default;
			_formDashboardEditTab.Show();
		}
				
		private void menuItemReportsUserQuery_Click(object sender,EventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.UserQuery)) {
				return;
			}
			if(DataConnection.DBtype==DatabaseType.Oracle) {
				MsgBox.Show(this,"Not allowed while using Oracle.");
				return;
			}
			if(Security.IsAuthorized(EnumPermType.UserQueryAdmin,true)) {
				SecurityLogs.MakeLogEntry(EnumPermType.UserQuery,0,Lan.g(this,"User query form accessed."));
				if(_formUserQuery==null || _formUserQuery.IsDisposed) {
					_formUserQuery=new FormUserQuery(null);
					_formUserQuery.FormClosed+=new FormClosedEventHandler((object senderF,FormClosedEventArgs eF) => { _formUserQuery=null; });
					_formUserQuery.Show();
				}
				if(_formUserQuery.WindowState==FormWindowState.Minimized) {
					_formUserQuery.WindowState=FormWindowState.Normal;
				}
				_formUserQuery.BringToFront();
			}
			else {
				using FormQueryFavorites formQueryFavorites=new FormQueryFavorites();
				formQueryFavorites.ShowDialog();
				if(formQueryFavorites.DialogResult==DialogResult.OK) {
					ExecuteQueryFavorite(formQueryFavorites.UserQueryCur);
				}
			}
		}

		private void menuItemReportsFilteredClick_Click(object sender,EventArgs e) {
			using FormReportsFiltered formReportsFiltered=new FormReportsFiltered();
			formReportsFiltered.ShowDialog();
			if(formReportsFiltered.DialogResult==DialogResult.OK) {
				StandardReport_Click(formReportsFiltered.DisplayReportCur);
			}
		}

		private void menuItemReportsQueryFavorites_Click(object sender,EventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.UserQuery)) {
				return;
			}
			using FormQueryFavorites formQueryFavorites=new FormQueryFavorites();
			formQueryFavorites.ShowDialog();
			if(formQueryFavorites.DialogResult==DialogResult.OK) {
				ExecuteQueryFavorite(formQueryFavorites.UserQueryCur);
			}
		}

		private void menuItemReportsUnfinalizedPay_Click(object sender,EventArgs e) {
			DisplayReport displayReportUnfinalizedPay=DisplayReports.GetWhere(x => x.InternalName==DisplayReports.ReportNames.UnfinalizedInsPay).FirstOrDefault();
			if(displayReportUnfinalizedPay.IsHidden) {
				MsgBox.Show(this,"The administrator has hidden this report.");
				return;
			}
			if(!GroupPermissions.HasReportPermission(DisplayReports.ReportNames.UnfinalizedInsPay,Security.CurUser)) {
				MsgBox.Show(this,"You do not have permission to run this report.");
				return;
			}
			FormRpUnfinalizedInsPay formRpUnfinalizedInsPay=new FormRpUnfinalizedInsPay();
			formRpUnfinalizedInsPay.Show();
		}

		private void UpdateUnfinalizedPayCount(List<Signalod> listSignalods) {
			if(listSignalods.Count==0) {
				_menuItemUnfinalizedPay.Text=Lan.g(this,"Unfinalized Payments");
				return;
			}
			Signalod signalod=listSignalods.OrderByDescending(x => x.SigDateTime).First();
			_menuItemUnfinalizedPay.Text=Lan.g(this,"Unfinalized Payments")+": "+signalod.MsgValue;
		}

		private void SetMenuQueries() {
			_menuItemUserQuery.Available=FormUserQuery.AreQueriesOffered() && Security.IsAuthorized(EnumPermType.UserQueryAdmin,true);
			_menuItemQueryFavorites.Available=FormUserQuery.AreQueriesOffered() && Security.IsAuthorized(EnumPermType.UserQuery,true);
		}

		private void RefreshMenuReports() {
			SetMenuQueries();
			//Find the index of the last separator which separates the static menu items from the dynamic menu items.
			int separatorIndex=-1;
			for(int i=0;i<_menuItemReports.DropDown.Items.Count;i++) {
				if(_menuItemReports.DropDown.Items[i].Text=="-") {
					separatorIndex=i;
				}
			}
			//Remove dynamic items and separator.  Leave hard coded items.
			if(separatorIndex!=-1) {
				for(int i=_menuItemReports.DropDown.Items.Count-1;i>=separatorIndex;i--) {
					_menuItemReports.DropDown.Items.RemoveAt(i);
				}
			}
			List<ToolButItem> listToolButItems=ToolButItems.GetForToolBar(EnumToolBar.ReportsMenu);
			if(PrefC.HasClinicsEnabled) {
				listToolButItems.RemoveAll(x=>ProgramProperties.GetPropForProgByDesc(x.ProgramNum,ProgramProperties.PropertyDescs.ClinicHideButton,Clinics.ClinicNum)!=null);
			}
			if(listToolButItems.Count==0) {//if there is one or more items, the add button further down will handle the layout.
				MenuStripOD menuStripOD=MenuStripOD.GetMenuStripOD(_menuItemReports);
				if(menuStripOD!=null){
					menuStripOD.LayoutItems();
				}
				return;//Return early to avoid adding a useless separator in the menu.
			}
			//Add separator, then dynamic items to the bottom of the menu.
			_menuItemReports.AddSeparator();//Separator
			int newSeparatorIndex=_menuItemReports.DropDown.Items.Count-1;//Determine the seperator's row by index
			_menuItemReports.DropDown.Items[newSeparatorIndex].Text="-";//Add text to assist with identification of the new separator
			listToolButItems.Sort(ToolButItem.Compare);//Alphabetical order
			for(int i=0;i<listToolButItems.Count;i++) {
				MenuItemOD menuItem=new MenuItemOD(listToolButItems[i].ButtonText,menuReportLink_Click);
				menuItem.Tag=listToolButItems[i];
				_menuItemReports.Add(menuItem);
			}
		}

		private void menuReportLink_Click(object sender,System.EventArgs e) {
			MenuItemOD menuItem=(MenuItemOD)sender;
			ToolButItem toolButItem=((ToolButItem)menuItem.Tag);			
			WpfControls.ProgramL.Execute(toolButItem.ProgramNum,PatNumCur,() => Patients.GetPat(PatNumCur));
		}

		private void menuItemRDLReport_Click(object sender,System.EventArgs e) {
			//This point in the code is only reached if the A to Z folders are enabled, thus
			//the image path should exist.
			using FormReportCustom FormR=new FormReportCustom();
			FormR.SourceFilePath=
				ODFileUtils.CombinePaths(ImageStore.GetPreferredAtoZpath(),PrefC.GetString(PrefName.ReportFolderName),((MenuItemOD)sender).Text+".rdl");
			FormR.ShowDialog();
		}

		private void StandardReport_Click(DisplayReport displayReport) {
			//Permission already validated.
			ReportNonModalSelection reportNonModalSelection=FormReportsMore.OpenReportHelper(displayReport,controlAppt.GetDateSelected(),doValidatePerm:false);
			NonModalReportSelectionHelper(reportNonModalSelection);
		}

		///<summary>Opens the non-modal report chosen. A report opened from Reports > Standard is handed its period (RPT-PERIOD part 2): it opens after
		///that window closed.</summary>
		private void NonModalReportSelectionHelper(ReportNonModalSelection reportNonModalSelection,IReportPeriodSource reportPeriodSource=null) {
			void HandOverPeriod(Form form) {
				if(reportPeriodSource!=null && reportPeriodSource.TryGetReportRange(out DateTime dateFrom,out DateTime dateTo)) {
					ReportPeriodRows.HandOver(form,dateFrom,dateTo);
				}
			}
			switch(reportNonModalSelection) {
				case ReportNonModalSelection.TreatmentFinder:
					FormRpTreatmentFinder formRpTreatmentFinder=new FormRpTreatmentFinder();
					formRpTreatmentFinder.Show();
					break;
				case ReportNonModalSelection.OutstandingIns:
					FormRpOutstandingIns formRpOutstandingIns=new FormRpOutstandingIns();
					HandOverPeriod(formRpOutstandingIns);
					formRpOutstandingIns.Show();
					break;
				case ReportNonModalSelection.UnfinalizedInsPay:
					FormRpUnfinalizedInsPay formRpUnfinalizedInsPay=new FormRpUnfinalizedInsPay();
					formRpUnfinalizedInsPay.Show();
					break;
				case ReportNonModalSelection.UnsentClaim:
					FormRpClaimNotSent formRpClaimNotSent=new FormRpClaimNotSent();
					HandOverPeriod(formRpClaimNotSent);
					formRpClaimNotSent.Show();
					break;
				case ReportNonModalSelection.CustomAging:
					FormRpCustomAging formRpCustomAging=new FormRpCustomAging();
					formRpCustomAging.Show();
					break;
				case ReportNonModalSelection.IncompleteProcNotes:
					FormRpProcNote formRpProcNote=new FormRpProcNote(this);
					HandOverPeriod(formRpProcNote);
					formRpProcNote.Show();
					break;
				case ReportNonModalSelection.ProcNotBilledIns:
					FormRpProcNotBilledIns formRpProcNotBilledIns=new FormRpProcNotBilledIns(this);
					//Both FormRpProcNotBilledIns and FormClaimsSend are non-modal.
					//If both forms are open try and update FormClaimsSend to reflect any newly created claims.
					formRpProcNotBilledIns.OnPostClaimCreation+=() => controlManage.TryRefreshFormClaimSend();
					formRpProcNotBilledIns.FormClosed+=(s,ea) => { ODEvent.Fired-=formProcNotBilled_GoToChanged; };
					ODEvent.Fired+=formProcNotBilled_GoToChanged;
					HandOverPeriod(formRpProcNotBilledIns);
					formRpProcNotBilledIns.Show();//FormProcSend has a GoTo option and is shown as a non-modal window.
					formRpProcNotBilledIns.BringToFront();
					break;
				case ReportNonModalSelection.ODProcsOverpaid:
					FormRpProcOverpaid formRpProcOverpaid=new FormRpProcOverpaid();
					HandOverPeriod(formRpProcOverpaid);
					formRpProcOverpaid.Show();
					break;
				case ReportNonModalSelection.DPPOvercharged:
					if(_formRpDPPOvercharged==null || _formRpDPPOvercharged.IsDisposed) {
						_formRpDPPOvercharged=new FormRpDPPOvercharged();
						HandOverPeriod(_formRpDPPOvercharged);
					}
					_formRpDPPOvercharged.Show();
					if(_formRpDPPOvercharged.WindowState==FormWindowState.Minimized) {
						_formRpDPPOvercharged.WindowState=FormWindowState.Normal;
					}
					_formRpDPPOvercharged.BringToFront();
					break;
				case ReportNonModalSelection.PatPortionUncollected:
					FormRpPatPortionUncollected formRpPatPortionUncollected = new FormRpPatPortionUncollected();
					HandOverPeriod(formRpPatPortionUncollected);
					formRpPatPortionUncollected.Show();
					break;
				case ReportNonModalSelection.EraAutoProcessed:
					FormRpEraAutoProcessed formRpEraAutoProcessed=new FormRpEraAutoProcessed();
					formRpEraAutoProcessed.Show();
					break;
				case ReportNonModalSelection.None:
				default:
					//Do nothing.
					break;
			}
		}

		private void formProcNotBilled_GoToChanged(ODEventArgs e) {
			if(e.EventType!=ODEventType.FormProcNotBilled_GoTo) {
				return;
			}
			Patient patient=Patients.GetPat((long)e.Tag);
			GlobalFormOpenDental.PatientSelected(patient,false);
			GlobalFormOpenDental.GoToModule(EnumModuleType.Account, claimNum:(long)e.Tag);
		}

		private void UserQuery_ClickEvent(object sender,EventArgs e) {
			UserQuery userQuery=(UserQuery) ((ToolStripMenuItem) sender).Tag;
			ExecuteQueryFavorite(userQuery,true);
		}

		private void ExecuteQueryFavorite(UserQuery userQuery,bool doRunPrompt=false) {
			SecurityLogs.MakeLogEntry(EnumPermType.UserQuery,0,Lan.g(this,"User query form accessed."));
			//ReportSimpleGrid report=new ReportSimpleGrid();
			if(doRunPrompt && userQuery.IsPromptSetup && UserQueries.ParseSetStatements(userQuery.QueryText).Count>0) {
				//if the user is not a query admin, they will not have the ability to edit 
				//the query before it is run, so show them the SET statement edit window.
				using FormQueryParser formQueryParser = new FormQueryParser(userQuery);
				formQueryParser.ShowDialog();
				if(formQueryParser.DialogResult!=DialogResult.OK) {
					//report.Query=userQuery.QueryText;
					return;
				}
			}
			if(_formUserQuery!=null) {
				_formUserQuery.textQuery.Text=userQuery.QueryText;
				_formUserQuery.textTitle.Text=userQuery.Description;
				_formUserQuery.SetQuery(userQuery.QueryText);
				_formUserQuery.SubmitQueryThreaded();
				_formUserQuery.BringToFront();
				return;
			}
			_formUserQuery=new FormUserQuery(userQuery.QueryText,true,userQuery);
			_formUserQuery.FormClosed+=new FormClosedEventHandler((object senderF,FormClosedEventArgs eF) => { _formUserQuery=null; });
			_formUserQuery.textQuery.Text=userQuery.QueryText;
			_formUserQuery.textTitle.Text=userQuery.Description;
			_formUserQuery.Show();
		}
		#endregion Menu - Reports

		#region Menu - Tools

		//Tools
		private void menuItemPrintScreen_Click(object sender, System.EventArgs e) {
			try {
				using FormPrntScrn formPrntScrn=new FormPrntScrn();
				formPrntScrn.ShowDialog();
			}
			catch(Exception ex) {
				//Example: Printer spooler is not running
				MsgBox.Show(ex.Message);
			}
		}

		private void menuItemScreenSnip_Click(object sender,EventArgs e) {
			if(!FormClaimAttachment.StartSnipAndSketchOrSnippingTool()) {
				MsgBox.Show(this,"Neither the Snip & Sketch tool nor the Snipping Tool could be launched.");
				return;
			}
		}

		//MiscTools
		//Clear Duplicate Blockouts is the Database Maintenance check SchedulesDeleteDuplicateBlockouts since 26.1.

		private void menuItemCareCreditTrans_Click(object sender,EventArgs e) {
			if(_formCareCreditTransactions==null || _formCareCreditTransactions.IsDisposed) {
				_formCareCreditTransactions=new FormCareCreditTransactions();
				_formCareCreditTransactions.FormClosed+=new FormClosedEventHandler((o,e1) => { _formCareCreditTransactions=null; });
				_formCareCreditTransactions.Show();
			}
			if(_formCareCreditTransactions.WindowState==FormWindowState.Minimized) {
				_formCareCreditTransactions.WindowState=FormWindowState.Normal;
			}
			_formCareCreditTransactions.BringToFront();
		}

		private void menuItemCreateAtoZFolders_Click(object sender,EventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.Setup)) {
				return;
			}
			FrmAtoZFoldersCreate frmAtoZFoldersCreate=new FrmAtoZFoldersCreate();
			frmAtoZFoldersCreate.ShowDialog();
			//Security log entries are made from within the form.
		}

		private void menuItemDatabaseMaintenancePat_Click(object sender,EventArgs e) {
			//Purposefully not checking permissions.  All users need the ability to call patient specific DBMs ATM.
			using FormDatabaseMaintenancePat formDatabaseMaintenancePat=new FormDatabaseMaintenancePat(PatNumCur);
			formDatabaseMaintenancePat.ShowDialog();
		}

		private void menuItemMergeDPs_Click(object sender,EventArgs e) {
			using FormDiscountPlanMerge formDiscountPlanMerge=new FormDiscountPlanMerge();
			formDiscountPlanMerge.ShowDialog();
		}

		private void menuItemEditTestModeOverrides_Click(object sender,EventArgs e) {
			using FormEditTestModeOverrides formEditTestModeOverrides=new FormEditTestModeOverrides();
			formEditTestModeOverrides.ShowDialog();
		}

		private void menuItemMergeBillingType_Click(object sender,EventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.Setup)) {
				return;
			}
			using FormBillingTypeMerge formBillingTypeMerge=new FormBillingTypeMerge();
			formBillingTypeMerge.ShowDialog();
			//Security log entries are made from within the form.
		}

		private void menuItemMergeImageCat_Click(object sender,EventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.Setup)) {
				return;
			}
			using FormImageCatMerge formImageCatMerge=new FormImageCatMerge();
			formImageCatMerge.ShowDialog();
			//Security log entries are made from within the form.
		}

		private void menuItemMergeMedications_Click(object sender,EventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.MedicationMerge)) {
				return;
			}
			using FormMedicationMerge formMedicationMerge=new FormMedicationMerge();
			formMedicationMerge.ShowDialog();
			//Securitylog entries are handled within the form.
		}

		private void menuItemMergePatients_Click(object sender,EventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.PatientMerge)) {
				return;
			}
			using FormPatientMerge formPatientMerge=new FormPatientMerge();
			formPatientMerge.ShowDialog();
			//Security log entries are made from within the form.
		}

		private void menuItemMergeReferrals_Click(object sender,EventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.ReferralMerge)) {
				return;
			}
			using FormReferralMerge formReferralMerge=new FormReferralMerge();
			formReferralMerge.ShowDialog();
			//Security log entries are made from within the form.
		}

		private void menuItemMergeProviders_Click(object sender,EventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.ProviderMerge)) {
				return;
			}
			using FormProviderMerge formProviderMerge=new FormProviderMerge();
			formProviderMerge.ShowDialog();
			//Security log entries are made from within the form.
		}

		private void menuItemMoveSubscribers_Click(object sender,EventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.InsPlanChangeSubsc)) {
				return;
			}
			using FormSubscriberMove formSubscriberMove=new FormSubscriberMove();
			formSubscriberMove.ShowDialog();
			//Security log entries are made from within the form.
		}

		private void menuPatientStatusSetter_Click(object sender,EventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.SecurityAdmin)) {
				return;
			}
			using FormPatientStatusTool formPatientStatusTool = new FormPatientStatusTool();
			formPatientStatusTool.ShowDialog();
			//Security log entries are made from within the form.
		}

		private void menuItemProcLockTool_Click(object sender,EventArgs e) {
			using FormProcLockTool formProcLockTool=new FormProcLockTool();
			formProcLockTool.ShowDialog();
			//security entries made inside the form
			//SecurityLogs.MakeLogEntry(Permissions.Setup,0,"Proc Lock Tool");
		}

		private void menuItemSetupWizard_Click(object sender,EventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.SetupWizard)) {
				return;
			}
			using FormSetupWizard formSetupWizard = new FormSetupWizard();
			formSetupWizard.ShowDialog();
		}

		private void menuItemServiceManager_Click(object sender,EventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.Setup)) {
				return;
			}
			using FormMain formMain=new FormMain();
			formMain.ShowDialog();
		}

		private void menuItemShutdown_Click(object sender,EventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.Setup)) {
				return;
			}
			using FormShutdown formShutdown=new FormShutdown();
			formShutdown.ShowDialog();
			if(formShutdown.DialogResult!=DialogResult.OK) {
				return;
			}
			//turn off signal reception for 5 seconds so this workstation will not shut down.
			Signalods.DateTHighPrioritySignalLastRefreshed=MiscData.GetNowDateTime().AddSeconds(5);
			SetupSaveL.TrySave(() => Computers.ShutDownOthers(ODEnvironment.MachineName));
		}
		
		private void menuTelephone_Click(object sender, System.EventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.Setup)){
				return;
			}
			using FormTelephone formTelephone=new FormTelephone();
			formTelephone.ShowDialog();
			//Security log entries are made from within the form.
		}

		private void menuItemTestLatency_Click(object sender,EventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.Setup)) {
				return;
			}
			using FormTestLatency formTestLatency=new FormTestLatency();
			formTestLatency.ShowDialog();
		}
		
		private void menuItemXChargeReconcile_Click(object sender,EventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.Accounting)) {
				return;
			}
			using FormXChargeReconcile formXChargeReconcile=new FormXChargeReconcile();
			formXChargeReconcile.ShowDialog();
		}
		//End of MiscTools

		private void menuItemAdvertisingPostcards_Click(object sender, System.EventArgs e) {
			VendorDirect.PostcardsMenu.Open();
		}

		private void menuItemAuditTrail_Click(object sender,EventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.AuditTrail)) {
				return;
			}
			using FormAudit formAudit=new FormAudit();
			formAudit.CurPatNum=PatNumCur;
			formAudit.ShowDialog();
			if(!AuditTrails.IsOpeningRecordedByApi()) {
				SecurityLogs.MakeLogEntry(EnumPermType.AuditTrail,0,"Audit Trail");
			}
		}

		private void menuItemFinanceCharge_Click(object sender, System.EventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.Setup)){
				return;
			}
			using FormFinanceCharges formFinanceCharges=new FormFinanceCharges();
			formFinanceCharges.ShowDialog();//The window writes its own Audit Trail entries when it opens and for each run (26.1).
		}

		private void menuItemCCRecurring_Click(object sender,EventArgs e) {
			if(!IsAuthorizedForPaymentLists()) {
				return;
			}
			if(_formCreditRecurringCharges==null || _formCreditRecurringCharges.IsDisposed) {
				_formCreditRecurringCharges=new FormCreditRecurringCharges();
			}
			Cursor=Cursors.WaitCursor;
			_formCreditRecurringCharges.Show();
			Cursor=Cursors.Default;
			if(_formCreditRecurringCharges.WindowState==FormWindowState.Minimized) {
				_formCreditRecurringCharges.WindowState=FormWindowState.Normal;
			}
			_formCreditRecurringCharges.BringToFront();
		}

		private void menuItemCertifications_Click(object sender,EventArgs e) {
			if(_formCertifications==null || _formCertifications.IsDisposed) {
				_formCertifications=new FormCertifications();
			}
			_formCertifications.Show();
			if(_formCertifications.WindowState==FormWindowState.Minimized) {
				_formCertifications.WindowState=FormWindowState.Normal;
			}
			_formCertifications.BringToFront();
		}

		private void menuItemDatabaseMaintenance_Click(object sender, System.EventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.Setup)){
				return;
			}
			using FormDatabaseMaintenance formDatabaseMaintenance=new FormDatabaseMaintenance();
			formDatabaseMaintenance.ShowDialog();
			SecurityLogs.MakeLogEntry(EnumPermType.Setup,0,"Database Maintenance");
		}

		private void menuItemDispensary_Click(object sender,System.EventArgs e) {
			using FormDispensary formDispensary=new FormDispensary();
			formDispensary.ShowDialog();
		}

		private void menuItemEvaluations_Click(object sender,EventArgs e) {
			bool isAllowed;
			if(Security.CurUser.ProvNum==0) {
				isAllowed=Security.IsAuthorized(EnumPermType.AdminDentalEvaluations,true);
			}
			else {
				isAllowed=Providers.GetProv(Security.CurUser.ProvNum).IsInstructor || Security.IsAuthorized(EnumPermType.AdminDentalEvaluations,true);
			}
			if(!isAllowed){
				MsgBox.Show(this,$"Only users with the {EnumPermType.AdminDentalEvaluations.GetDescription()} permission or Instructors may view or edit evaluations.");
				return;
			}
			using FormEvaluations formEvaluations=new FormEvaluations();
			formEvaluations.ShowDialog();
		}

		private void menuItemTerminal_Click(object sender,EventArgs e) {
			if(!OpenPmsDentalBusiness.Api.ImagesArea.Kiosks.IsOn && PrefC.GetLong(PrefName.ProcessSigsIntervalInSecs)==0) {//through the API its events bring what changed
				MsgBox.Show(this,"Cannot open terminal unless process signal interval is set. To set it, go to Setup > Preferences > Main Window - General > Miscellaneous.");
				return;
			}
			using FormTerminal formTerminal=new FormTerminal();
			formTerminal.ShowDialog(); 
			Application.Exit();//always close after coming out of terminal mode as a safety precaution.*/
		}

		private void menuItemTerminalManager_Click(object sender,EventArgs e) {
			if(_formTerminalManager==null || _formTerminalManager.IsDisposed) {
				_formTerminalManager=new FormTerminalManager(isSetupMode:true);
			}
			_formTerminalManager.Show();
			_formTerminalManager.BringToFront();
		}

		private void menuItemTranslation_Click(object sender,System.EventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.Setup)) {
				return;
			}
			using FormTranslationCat formTranslationCat=new FormTranslationCat();
			formTranslationCat.ShowDialog();
			SecurityLogs.MakeLogEntry(EnumPermType.Setup,0,"Translations");
		}

		private void menuItemLateCharges_Click(object sender,EventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.Setup)) {
				return;
			}
			using FormLateCharges formLateCharges=new FormLateCharges();
			formLateCharges.ShowDialog();
			SecurityLogs.MakeLogEntry(EnumPermType.Setup,0,"Late Charges window");
		}

		///<summary>Online Payments and CC Recurring Charges, with the history that opens from it, show patients and amounts: they are for those who may enter payments. Tells the user when not.</summary>
		private static bool IsAuthorizedForPaymentLists() {
			return Security.IsAuthorized(EnumPermType.PaymentCreate,DateTime.Today);
		}

		private void menuItemOnlinePayments_Click(object sender,EventArgs e) {
			if(!IsAuthorizedForPaymentLists()) {
				return;
			}
			FormOnlinePayments formOnlinePayments=new FormOnlinePayments();
			formOnlinePayments.Show();//Non-modal so the user can view the patient's account
		}

		private void menuItemRepeatingCharges_Click(object sender, System.EventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.RepeatChargeTool)) {
				return;
			}
			using FormRepeatChargesUpdate formRepeatChargesUpdate=new FormRepeatChargesUpdate();
			formRepeatChargesUpdate.ShowDialog();
		}

		private void menuItemScreening_Click(object sender,System.EventArgs e) {
			using FormScreenGroups formScreenGroups=new FormScreenGroups();
			formScreenGroups.ShowDialog();
		}

		private void menuItemReqStudents_Click(object sender,EventArgs e) {
			Provider provider=Providers.GetProv(Security.CurUser.ProvNum);
			if(provider==null) {
				MsgBox.Show(this,"The current user is not attached to a provider. Attach the user to a provider to gain access to this feature.");
				return;
			}
			if(!provider.IsInstructor){//if a student is logged in
				//the student always has permission to view their own requirements
				using FormReqStudentOne formReqStudentOne=new FormReqStudentOne();
				formReqStudentOne.ProvNum=provider.ProvNum;
				formReqStudentOne.ShowDialog();
				return;
			}
			if(provider.IsInstructor) {
				using FormReqStudentsMany formReqStudentsMany=new FormReqStudentsMany();
				formReqStudentsMany.ShowDialog();
			}
		}

		private void menuItemXWebTrans_Click(object sender,EventArgs e) {
			if(LedgerCalls.IsOn()) {
				OpenCardTransactions(0,0);
				return;
			}
			if(_formXWebTransactions==null || _formXWebTransactions.IsDisposed) {
				_formXWebTransactions=new FormXWebTransactions();
				_formXWebTransactions.FormClosed+=new FormClosedEventHandler((o,e1) => { _formXWebTransactions=null; });
				_formXWebTransactions.Show();
			}
			if(_formXWebTransactions.WindowState==FormWindowState.Minimized) {
				_formXWebTransactions.WindowState=FormWindowState.Normal;
			}
			_formXWebTransactions.BringToFront();
		}

		private void menuItemZoom_Click(object sender,EventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.Zoom)) {
				return;
			}
			SizeF sizeF96Old=new SizeF(LayoutManager.UnscaleF(Width),LayoutManager.UnscaleF(Height));
			FrmZoom frmZoom=new FrmZoom();
			frmZoom.ShowDialog();
			if(!frmZoom.IsDialogOK){
				return;
			}
			//Don't send WndProc for WM_DPICHANGED because it didn't change.
			if(WindowState==FormWindowState.Maximized){
				LayoutManager.LayoutFormBoundsAndFonts(this);
				LayoutControls();
			}
			else{
				this.Size=new Size(LayoutManager.Scale(sizeF96Old.Width),LayoutManager.Scale(sizeF96Old.Height));
				//This triggers FormODBase.OnResize event handler, which then calls LayoutManager.LayoutFormBoundsAndFonts();
			}
			if(controlImages!=null && controlImages.Visible){
				controlImages.ModuleSelected(PatNumCur);//to reset the font for any floaters
			}
			Plugins.HookAddCode(this,"FormOpenDental.menuItemZoom_Click_end",new object[] { null });//was this.Menu, the form's WinForms MainMenu, which is never set (the main menu is menuMain)
			if(userControlDashboard.Visible){
				MsgBox.Show("Please restart to fix the Dashboard layout.");
			}
		}

		public static void S_TaskNumLoad(long taskNum) {
			FormTaskEdit formTaskEdit=FormTaskEdit.CreateFor(taskNum);
			if(formTaskEdit==null) {
				MsgBox.Show("FormOpenDental","Task does not exist.");
				return;
			}
			formTaskEdit.Show();
		}

		private void menuItemAutoClosePayPlans_Click(object sender,EventArgs e) {
			if(DataConnection.DBtype==DatabaseType.Oracle) {
				MsgBox.Show(this,"Tool does not currently support Oracle.  Please call support to see if you need this fix.");
				return;
			}
			if(!Security.IsAuthorized(EnumPermType.Setup)) {
				return;
			}
			FrmPayPlansClose frmPayPlansClose=new FrmPayPlansClose();
			frmPayPlansClose.ShowDialog();
		}

		private void menuItemOrthoAuto_Click(object sender,EventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.ClaimView)) {//owner, 2026-12-26; the OpenPMS API asks the same for its claims
				return;
			}
			using FormOrthoAutoClaims formOrthoAutoClaims=new FormOrthoAutoClaims();
			formOrthoAutoClaims.ShowDialog();
			//If Ortho Auto Claims has closed and we're in the account module then refresh patient account rows
			//Don't refresh if not in the account module, ModuleSelected is called when opening the account module
			if(controlAccount.Visible) {
				//ModuleSelected refreshes account row data and then calls LayoutPanelsAndRefreshMainGrids to fill rows
				controlAccount.ModuleSelected(PatNumCur);
			}
		}

		#endregion Menu - Tools

		#region Menu - Clinics
		//menuClinics is a dynamic menu that is maintained within RefreshMenuClinics()
		#endregion Menu - Clinics

		#region Menu - Dashboard
		private void RefreshMenuDashboards() {
			List<SheetDef> listSheetDefsDashboards=SheetDefs.GetWhere(x => x.SheetType==SheetTypeEnum.PatientDashboardWidget 
				&& Security.IsAuthorized(EnumPermType.DashboardWidget,x.SheetDefNum,true),true);
			bool isAuthorizedForSetup=Security.IsAuthorized(EnumPermType.Setup,true);
			this.InvokeIfRequired(() => {
				_menuItemPatDashboards.DropDown.Items.Clear();
				if(listSheetDefsDashboards.Count>28) {//This number of items+line+Setup will fit in a 990x735 form.
					_menuItemPatDashboards.Click-=OpenDashboardSelect;//Make sure we only subscribe once.
					_menuItemPatDashboards.Click+=OpenDashboardSelect;
					return;
				}
				List<long> listOpenDashboardsSheetDefNums=userControlDashboard.ListOpenWidgets.Select(x => x.SheetDefWidget.SheetDefNum).ToList();
				MenuItemOD menuItem=new MenuItemOD(Lan.g("MainMenu","Dashboard Setup"),OpenDashboardSetup);
				if(!isAuthorizedForSetup) {
					menuItem.Enabled=false;
				}
				_menuItemPatDashboards.Add(menuItem);
				if(listSheetDefsDashboards.Count>0) {
					_menuItemPatDashboards.AddSeparator();
				}
				for(int i=0;i<listSheetDefsDashboards.Count;i++) {
					menuItem=new MenuItemOD(listSheetDefsDashboards[i].Description,DashboardMenuClick);
					menuItem.Tag=listSheetDefsDashboards[i];
					if(listOpenDashboardsSheetDefNums.Contains(listSheetDefsDashboards[i].SheetDefNum)) {//Currently open Dashboard.
						menuItem.Checked=true;
					}
					_menuItemPatDashboards.Add(menuItem);
				}
			});
		}

		private void OpenDashboardSelect(object sender,EventArgs e) {
			using FormDashboardWidgets formDashboardWidgets=new FormDashboardWidgets();//Open the LaunchDashboard window.
			if(formDashboardWidgets.ShowDialog()==DialogResult.OK && formDashboardWidgets.SheetDefDashboardWidget!=null) {
				TryLaunchPatientDashboard(formDashboardWidgets.SheetDefDashboardWidget);
			}
			RefreshMenuDashboards();
		}

		private void OpenDashboardSetup(object sender,System.EventArgs e) {
			using FormDashboardWidgetSetup formDashboardWidgetSetup=new FormDashboardWidgetSetup();
			formDashboardWidgetSetup.ShowDialog();
			RefreshMenuDashboards();
		}

		///<summary>Opens a UserControlDashboardWidget, closing the previously selected UserControlDashboardWidget if one is already open.  If the user clicked on the menu item corresponding to the currently open Patient Dashboard, this means "Close".</summary>
		private void DashboardMenuClick(object sender,System.EventArgs e) {
			if(sender.GetType()!=typeof(MenuItemOD) || ((MenuItemOD)sender).Tag==null || ((MenuItemOD)sender).Tag.GetType()!=typeof(SheetDef)) {
				return;
			}
			SheetDef sheetDefWidgetNew=(SheetDef)((MenuItemOD)sender).Tag;
			bool opened=TryLaunchPatientDashboard(sheetDefWidgetNew);//Open the newly selected Patient Dashboard.
			if(opened){
				MsgBox.Show(this,"You will probably need to restart to set the layout of the new Dashboard.");
			}
			else{
				//closed existing.
			}
		}

		///<summary>Opens a UserControlDashboardWidget.  The user's permissions should be validated prior to calling this method.</summary>
		private bool TryLaunchPatientDashboard(SheetDef sheetDefWidget) {
			if(userControlDashboard.IsInitialized) {
				if(userControlDashboard.ListOpenWidgets.Any(x => x.Name==POut.Long(sheetDefWidget.SheetDefNum))) {
					//Clicked on the currently open Patient Dashboard.  This means "Close the Patient Dashboard".
					userControlDashboard.CloseDashboard(false);//Causes userodpref to be deleted.
					OnResizeEnd(new EventArgs());
					return false;
				}
				//Changing which Patient Dashboard is being shown.  First add the new one, then close the old, and update user pref.
				//This order of operations helps avoid unnecessary UI flicker and slowness because we don't actually close the entire Dashboard control.
				UserOdPref userOdPrefDashboard=UserOdPrefs.GetByUserAndFkeyType(Security.CurUser.UserNum,UserOdFkeyType.Dashboard).FirstOrDefault();
				List<UserControlDashboardWidget> listUserControlDashboardWidgets=userControlDashboard.ListOpenWidgets;
				userControlDashboard.AddWidget(sheetDefWidget);
				for(int w=0;w<listUserControlDashboardWidgets.Count;w++){
					listUserControlDashboardWidgets[w].CloseWidget();
				}
				ResizeDashboard();
				UserOdPref userOdPref=userOdPrefDashboard.Clone();
				userOdPrefDashboard.Fkey=sheetDefWidget.SheetDefNum;
				if(UserOdPrefs.Update(userOdPrefDashboard,userOdPref)) {
					//Only need to signal cache refresh on change.
					DataValid.SetInvalid(InvalidType.UserOdPrefs);
				}
				RefreshMenuDashboards();
			}
			else {
				UserOdPref userOdPrefDashboard=new UserOdPref() {//If Patient Dashboard was not open, so we need a new user pref for the current user.
					UserNum=Security.CurUser.UserNum,
					Fkey=sheetDefWidget.SheetDefNum,
					FkeyType=UserOdFkeyType.Dashboard,
					ClinicNum=Clinics.ClinicNum
				};
				if(Security.CurUser.UserNum!=0){//If the userNum is 0 for the following command it will delete all Patient Dashboard UserOdPrefs!
					//if any Patient Dashboard UserOdPrefs already exists for this user, remove them. This could happen due to a previous concurrency bug.
					UserOdPrefs.DeleteForValueString(Security.CurUser.UserNum,UserOdFkeyType.Dashboard,"");
				}
				userOdPrefDashboard.UserOdPrefNum=UserOdPrefs.Insert(userOdPrefDashboard);//Pre-insert for PK.
				DataValid.SetInvalid(InvalidType.UserOdPrefs);
				try {
					InitDashboards(Security.CurUser.UserNum,userOdPrefDashboard);
				}
				catch(NotImplementedException niex) {
					MessageBox.Show(this,"Error loading Patient Dashboard:\r\n"+niex.Message+"\r\nCorrect errors in Dashboard Setup.");
				}
				catch(Exception ex) {
					throw new Exception("Unexpected error loading Patient Dashboard: "+ex.Message,ex);//So we get bug submission.
				}
			}
			OnResizeEnd(new EventArgs());
			return userControlDashboard.IsInitialized;
		}

		///<summary>Determines if there is a user preference for which Dashboard to open on startup, and launches it if the user has permissions to launch the dashboard.</summary>
		private void InitDashboards(long userNum,UserOdPref userOdPrefDashboard=null) {
			bool isOpenedManually=(userOdPrefDashboard!=null);
			userOdPrefDashboard=userOdPrefDashboard??UserOdPrefs.GetByUserAndFkeyType(userNum,UserOdFkeyType.Dashboard).FirstOrDefault();
			if(userOdPrefDashboard==null) {
				return;//User didn't have the dashboard open the last time logged out.
			}
			if(userControlTasks1.Visible && ComputerPrefs.LocalComputer.TaskDock==1) {//Tasks are docked right
				this.InvokeIfRequired(() => {
					MsgBox.Show(this,"Dashboards are disabled when Tasks are docked to the right.");
					if(Security.CurUser.UserNum!=0){//If the userNum is 0 for the following command it will delete all Patient Dashboard UserOdPrefs!
						//Stop the Patient Dashboard from attempting to open on next login.
						UserOdPrefs.DeleteForValueString(Security.CurUser.UserNum,UserOdFkeyType.Dashboard,"");
						DataValid.SetInvalid(InvalidType.UserOdPrefs);
					}
				});
				return;
			}
			SheetDef sheetDefDashboard=GetUserDashboard(userOdPrefDashboard);
			if(sheetDefDashboard==null) {//Couldn't find the SheetDef, no sense trying to initialize the Patient Dashboard.
				if(isOpenedManually) {//Only prompt if user attempted to open a Patient Dashboard from the menu.
					this.InvokeIfRequired(() => {
						MsgBox.Show(this,"Patient Dashboard could not be found.");
					});
				}
				return;
			}
			//Pass in SheetDef describing Dashboard layout.
			userControlDashboard.Initialize(sheetDefDashboard,() => { this.InvokeIfRequired(() => LayoutControls()); }
				,() => {//What to do when the user closes the dashboard.
					if(Security.CurUser.UserNum!=0){//If the userNum is 0 for the following command it will delete all Patient Dashboard UserOdPrefs!
						//Stop the Patient Dashboard from attempting to open on next login.
						UserOdPrefs.DeleteForValueString(Security.CurUser.UserNum,UserOdFkeyType.Dashboard,"");
						DataValid.SetInvalid(InvalidType.UserOdPrefs);
					}
					RefreshMenuDashboards();
					if(controlAppt.Visible) {//Ensure appointment view redraws.
						controlAppt.LayoutControls();
					}
				}
			);
			//this.InvokeIfRequired(() => {
				//moving this to LayoutControls, which is a specified action 14 lines up.
				//LayoutControls will malfunction if LayoutManager has not synched the new controls.
			//	LayoutManager.SynchRecursive(userControlDashboard);
			//});
			RefreshMenuDashboards();
		}

		///<summary>Gets the current user's Patient Dashboard SheetDef.  Returns null if the SheetDef linked via userPrefDashboard does not exist.
		///If the Patient Dashboard SheetDef linked via userPrefDashboard no longer exists, userPrefDashboard is deleted.</summary>
		private static SheetDef GetUserDashboard(UserOdPref userOdPrefDashboard) {
			if(userOdPrefDashboard==null) {
				return null;
			}
			long sheetDefDashboardNum=userOdPrefDashboard.Fkey;
			SheetDef sheetDefDashboard=SheetDefs.GetFirstOrDefault(x => x.SheetDefNum==sheetDefDashboardNum);
			if(sheetDefDashboard==null) {
				//The linked Patient Dashboard for this user no longer exists.  Clean up the UserOdPref.
				if(userOdPrefDashboard.UserNum!=0) {//Defensive to ensure all Patient Dashboard userprefs are not deleted.
					UserOdPrefs.DeleteForValueString(userOdPrefDashboard.UserNum,UserOdFkeyType.Dashboard,string.Empty);//All Dashboard userodprefs for this user.
				}
				else {
					UserOdPrefs.Delete(userOdPrefDashboard.UserOdPrefNum);//Otherwise, be safe and only delete this one userpref.
				}
				DataValid.SetInvalid(InvalidType.UserOdPrefs);
			}
			else if(sheetDefDashboard.SheetType==SheetTypeEnum.PatientDashboard && ImagesCalls.IsOn()) {//MA-ROUTE-FORMS: the same, in one step
				try {
					userOdPrefDashboard.Fkey=LayoutSaves.ConvertUserDashboard();
				}
				catch(OpenPmsDentalBusiness.Api.ApiException ex) {//the next sign-in does it
					OpenPmsDentalBusiness.Api.ApiLog.Write("MA-ROUTE-FORMS: the dashboard's old layout was not converted: "+ex.ToLogLine());
					return null;
				}
				DataValid.SetInvalidNoSignal(InvalidType.Sheets,InvalidType.UserOdPrefs);
				return SheetDefs.GetFirstOrDefault(x => x.SheetDefNum==userOdPrefDashboard.Fkey);
			}
			else if(sheetDefDashboard.SheetType==SheetTypeEnum.PatientDashboard) {
				//Previously, users could open multiple Patient Dashboard SheetDefs as UserControlDashboardWidgets within the UserControlDashboard container.
				//These UserControlDashboardWidgets could be arranged by dragging/dropping them around the container, and this layout was saved on a user by
				//user basis.
				//In E13631, we only allow one UserControlDashboardWidget to be open at a time, and in E13629 we removed the drag/drop functionality.  This
				//eliminates the need for a separate SheetDef to save the user's Patient Dashboard layout.  However, we want to as seemlessly as possible
				//transition users away from the multiple Patient Dashboard functionality, ideally without any interruption in user experience.
				//If the user had a saved layout, we will pick the first (hopefully only) UserControlDashboardWidget/SheetDef and use it as the last opened
				//Patient Dashboard, simultaneously removing the user specific layout SheetDef and linking via userPrefDashboard to the first 
				//UserControlDashboard that was previously open. This will allow us to remove the obsolete layout SheetDef, as well as save the selected
				//Patient Dashboard for the user.
				SheetDefs.GetFieldsAndParameters(sheetDefDashboard);
				//FieldValue corresponds to the Patient Dashboard widget SheetDef.SheetDefNum
				long firstWidgetSheetDefNum=PIn.Long(sheetDefDashboard.SheetFieldDefs.FirstOrDefault().FieldValue);
				SheetDefs.DeleteObject(sheetDefDashboard.SheetDefNum);//Delete the layout SheetDef.
				sheetDefDashboard=SheetDefs.GetFirstOrDefault(x => x.SheetDefNum==firstWidgetSheetDefNum);
				UserOdPref userOdPref=userOdPrefDashboard.Clone();
				userOdPrefDashboard.Fkey=firstWidgetSheetDefNum;//May not exist.  Will get cleaned up later.
				if(UserOdPrefs.Update(userOdPrefDashboard,userOdPref)) {
					//Only need to signal cache refresh on change.
					DataValid.SetInvalid(InvalidType.UserOdPrefs);
				}
			}
			return sheetDefDashboard;
		}

		///<summary>Determines if the Dashboard is currently visible.</summary>
		public static bool IsDashboardVisible {
			get {
				return (!_formOpenDentalSingleton.splitContainer.Panel2Collapsed && _formOpenDentalSingleton.userControlDashboard.IsInitialized);
			}
		}
		#endregion Menu - Dashboard

		#region Menu - eServices
		//The eServices main menu was removed. eServices were hosted by Open Dental and are not available in this build.

		///<summary>Supplemental backups were made by Open Dental's eConnector service, which uploaded a copy of the whole database to Open Dental HQ.
		///The preference defaults to on, so this turns it off once, in case an eConnector left behind by an Open Dental install is still running.
		///Never throws.</summary>
		private void TurnOffHqSupplementalBackups() {
			if(WebServiceMainHQProxy.IsHqAvailable) {
				return;
			}
			ODException.SwallowAnyException(() => {
				if(PrefsL.IsOn()) {//MA-ROUTE-PREFS: with its line
					if(PrefC.GetBool(PrefName.SupplementalBackupEnabled)) {
						OpenPmsDentalBusiness.Api.PreferencesArea.PreferenceSave.KeepUntilSignIn(PrefName.SupplementalBackupEnabled,"0");
					}
					return;
				}
				if(Prefs.UpdateBool(PrefName.SupplementalBackupEnabled,false)) {
					SecurityLogs.MakeLogEntry(EnumPermType.SupplementalBackup,0,
						"Supplemental backup has been Disabled, because it uploaded the database to Open Dental HQ, which this build does not use.");
				}
			});
		}

		///<summary>True if a texting integration is enabled. CallFire talks to the vendor directly. Open Dental's hosted Integrated Texting was
		///removed.</summary>
		private bool IsTextingAvailable() {
			return Programs.IsEnabled(ProgramName.CallFire) || IsCrmTextingAvailable();//CRM-2: or the CRM's texting
		}

		#endregion Menu - eServices

		#region Menu - Alerts
		private void menuItemAlerts_Click(object sender,EventArgs e) {
			_formAlerts=new FormAlerts();//Disposed a few lines down. Unusual situation.
			_formAlerts.ListAlertItems=_alertLines.Items.ToList();
			_formAlerts.ListAlertReads=_alertLines.Reads.ToList();
			_formAlerts.AlertListWorkflow=GetAlertListWorkflow();//ALERTS-ONE: the OpenPMS API's workflow alerts in the same list
			_formAlerts.UpdateNotice=_updateNotice;//UPDATE-CHECK: this computer's notice, first
			_formAlerts.ClickAlert+=FormAlerts_Click;
			_formAlerts.ShowDialog();//modal
			if(_formAlerts.ActionTypeCur!=ActionType.OpenForm){
				return;
			}
			_formAlerts.Dispose();
			if(_formAlerts.IsUpdateNoticeOpened) {//UPDATE-CHECK: Open on the notice opens Help > Update
				menuItemUpdate_Click(this,EventArgs.Empty);
				return;
			}
			if(_formAlerts.RecordNameOpened!=null) {//NAMES: a record's name double-clicked in the details
				OpenRecordName(_formAlerts.RecordNameOpened);
				return;
			}
			if(_formAlerts.WorkflowAlertCur!=null) {//ALERTS-ONE: Open on a workflow alert
				OpenWorkflowAlert(_formAlerts.WorkflowAlertCur);
				return;
			}
			//Open form:
			AlertItem alertItem=_formAlerts.AlertItemCur;
			if(alertItem.FormToOpen==FormType.FormOnlinePayments && !IsAuthorizedForPaymentLists()) {//the alert stays for whoever may
				return;
			}
			MarkAlertRead(alertItem);
			CheckAlerts();
			switch(alertItem.FormToOpen) {
				case FormType.FormOnlinePayments:
					FormOnlinePayments formOnlinePayments=new FormOnlinePayments();
					formOnlinePayments.Show();//Non-modal so the user can view the patient's account
					formOnlinePayments.FormClosed+=this.alertFormClosingHelper;
					break;
				case FormType.FormRadOrderList:
					List<FormRadOrderList> listFormRadOrderLists=Application.OpenForms.OfType<FormRadOrderList>().ToList();
					if(listFormRadOrderLists.Count > 0) {
						listFormRadOrderLists[0].RefreshRadOrdersForUser(Security.CurUser);
						listFormRadOrderLists[0].BringToFront();
					}
					else {
						FormRadOrderList formRadOrderList=new FormRadOrderList(Security.CurUser);
						formRadOrderList.Show();
						formRadOrderList.FormClosed+=this.alertFormClosingHelper;
					}
					break;
				case FormType.FormApptEdit:
					Appointment appointment=Appointments.GetOneApt(alertItem.FKey);
					if(appointment==null) {
						MsgBox.Show(this,"Appointment has been deleted, so it's not available.");
						return;
					}
					Patient patient=Patients.GetPat(appointment.PatNum);
					GlobalFormOpenDental.PatientSelected(patient,false);
					FormApptEdit formApptEdit=new FormApptEdit(appointment.AptNum);//Dispose below due to local variable.
					formApptEdit.ShowDialog();
					formApptEdit.Dispose();
					break;
				case FormType.FormPatientEdit:
					if(!Security.IsAuthorized(EnumPermType.PatientEdit)) {
						return;
					}
					patient=Patients.GetPat(alertItem.FKey);
					if(patient==null) {
						MsgBox.Show(this,"The patient no longer exists.");
						return;
					}
					Family family=PatientEditReads.IsOn() ? null : Patients.GetFamily(patient.PatNum);
					GlobalFormOpenDental.PatientSelected(patient,false);
					using(FormPatientEdit formPatientEdit=new FormPatientEdit()) {
						formPatientEdit.Patient=patient;
						formPatientEdit.Family=family;
						formPatientEdit.ShowDialog();
					}
					break;
				case FormType.FormDoseSpotAssignUserId:
				case FormType.FormDoseSpotAssignClinicId:
					//Alerts left from the previous vendor's DoseSpot provisioning. The office now gets its IDs from DoseSpot (or its contract holder)
					//and enters them itself, so there is nothing to assign here.
					MsgBox.Show(this,"DoseSpot clinic and user IDs are now entered directly: clinic IDs in Setup, Program Links, eRx, and user IDs in each "
						+"user's settings in Setup, Users and Security, Security.");
					break;
				case FormType.FormEmailAddresses:
					//A mailbox has to sign in again. Who may do that is the same as when an email cannot be sent (FormEmailMessageEdit.OpenAddressSetup): the
					//user for the address of their own, as from File, User Email Address; for any other, Setup.
					if(!Security.IsAuthorized(EnumPermType.Setup,true)
						&& OpenPmsDentalBusiness.Microsoft365.Microsoft365Session.IsSignInAlertFor(alertItem,EmailAddresses.GetForUserDb(Security.CurUser.UserNum)))
					{
						menuItemUserEmailAddress_Click(this,EventArgs.Empty);
						return;
					}
					if(!Security.IsAuthorized(EnumPermType.Setup)) {
						return;
					}
					//Will open the email addresses window that is usually opened from email inbox setup.
					using(FormEmailAddresses formEmailAddresses=new FormEmailAddresses()) {
						formEmailAddresses.FormClosed+=this.alertFormClosingHelper;
						formEmailAddresses.ShowDialog();
					}
					break;
				case FormType.FormCareCreditTransactions:
					FormCareCreditTransactions formCareCreditTransactions=new FormCareCreditTransactions();
					formCareCreditTransactions.FormClosed+=this.alertFormClosingHelper;
					formCareCreditTransactions.Show();
					break;
				case FormType.FormModuleSetup:
					LaunchPrerencesWithMenuItem((int)alertItem.FKey);
					break;
				case FormType.FormMaintenanceBoard://Routine maintenance (fork only): the due and overdue board.
					using(FormMaintBoard formMaintBoard=new FormMaintBoard()) {
						formMaintBoard.ShowDialog();
					}
					CheckAlerts();
					break;
				case FormType.FormMedLabEdit://A medical lab whose message has another name or birth date than the chart.
					OpenMedLab(alertItem.FKey);
					break;
				case FormType.FormSupplyInventory://Inventory tracking: low-stock and expiring alerts.
					using(FormSupplyInventory formSupplyInventory=new FormSupplyInventory()) {
						formSupplyInventory.ShowDialog();
					}
					break;
			}
		}

		private void OpenMedLabThroughApi(long medLabNum) {
			if(!FormMedLabEdit.TryRead(this,medLabNum,out MedLabReportData medLabReportData)) {
				return;
			}
			if(medLabReportData.Patient!=null) {
				if(!FormMedLabEdit.TryGetPatient(this,medLabReportData.Patient.PatNum,out Patient patient)) {
					return;
				}
				if(patient!=null) {
					GlobalFormOpenDental.PatientSelected(patient,false);
				}
			}
			using FormMedLabEdit formMedLabEdit=new FormMedLabEdit();
			formMedLabEdit.SetReport(medLabReportData);
			formMedLabEdit.ShowDialog();
		}

		///<summary>The lab of an alert, with the other orders of its specimen, and its patient selected, as Medical Labs opens it.</summary>
		private void OpenMedLab(long medLabNum) {
			if(!Security.IsAuthorized(EnumPermType.ChartModule)) {
				return;
			}
			if(MedLabReads.IsOn()) {
				OpenMedLabThroughApi(medLabNum);
				return;
			}
			MedLab medLab=MedLabs.GetOne(medLabNum);
			if(medLab==null) {
				MsgBox.Show(this,"This medical lab was deleted.");
				return;
			}
			Patient patient=Patients.GetPat(medLab.PatNum);
			if(patient!=null) {
				GlobalFormOpenDental.PatientSelected(patient,false);
			}
			using FormMedLabEdit formMedLabEdit=new FormMedLabEdit();
			formMedLabEdit.PatCur=patient;
			formMedLabEdit.ListMedLabs=MedLabs.GetForPatAndSpecimen(medLab.PatNum,medLab.SpecimenID,medLab.SpecimenIDFiller);
			formMedLabEdit.ShowDialog();
		}

		public void FormAlerts_Click(object sender,EventArgs e) {
			AlertItem alertItem=_formAlerts.AlertItemCur;
			ActionType actionType=_formAlerts.ActionTypeCur;
			//The TagOD on the alert is the list of AlertItemNums for all alerts that are its duplicate.
			List<long> listAlertItemNums=(List<long>)alertItem.TagOD;
			if(actionType==ActionType.MarkAsRead) {
				MarkAlertRead(alertItem);
				CheckAlerts();
				ShowAlertsInWindow();
				return;
			}
			if(actionType==ActionType.Delete) {
				if(TaskCalls.IsOn()) {//MA-ROUTE-TASKS
					using OpenPmsDentalBusiness.Api.ApiSaveScope apiSaveScope=OpenPmsDentalBusiness.Api.ApiSaveScope.For(_apiScreenRefreshAlerts);//READS-TASKS B6: the answer has the alerts
					SetupListsL.TrySave(() => AlertItems.Delete(listAlertItemNums));
				}
				else {
					AlertItems.Delete(listAlertItemNums);
				}
				CheckAlerts();
				ShowAlertsInWindow();
				return;
			}
			if(actionType==ActionType.ShowItemValue) {
				MarkAlertRead(alertItem);
				CheckAlerts();
				ShowAlertsInWindow();
				MsgBoxCopyPaste msgBoxCopyPaste=new MsgBoxCopyPaste($"{alertItem.Description}\r\n\r\n{alertItem.ItemValue}");
				msgBoxCopyPaste.Show();
			}
		}

		///<summary>This is used to force the alert logic to run on the server in OpenDentalService.
		///OpenDentalService Alerts logic will re run on signal update interval time.
		///This could be enhanced eventually only invalidate when something from the form changed.</summary>
		private void alertFormClosingHelper(object sender,FormClosedEventArgs e) {
			if(TaskCalls.IsOn()) {//MA-ROUTE-TASKS: the service it was for is gone; the API makes such alerts itself
				return;
			}
			DataValid.SetInvalid(InvalidType.AlertItems);//THIS IS NOT CACHED. But is used to make server run the alert logic in OpenDentalService.
		}

		///<summary>For the signed-in user, with all alerts that say the same.</summary>
		private void MarkAlertRead(AlertItem alertItem) {
			List<long> listAlertItemNumsNew=_alertLines.GetNumsUnread(alertItem);
			if(TaskCalls.IsOn()) {//MA-ROUTE-TASKS
				if(listAlertItemNumsNew.Count>0) {
					using OpenPmsDentalBusiness.Api.ApiSaveScope apiSaveScope=OpenPmsDentalBusiness.Api.ApiSaveScope.For(_apiScreenRefreshAlerts);//READS-TASKS B6: the answer has the alerts
					SetupListsL.TrySave(() => AlertSaves.MarkRead(listAlertItemNumsNew));
				}
				return;
			}
			AlertReads.MarkRead(Security.CurUser.UserNum,listAlertItemNumsNew);
		}
		#endregion Menu - Alerts

		#region Menu - Help
		//Online Support, Training Videos, Request Features, Support Status, Remote Support and the online help (documentation and search)
		//were Open Dental Software, Inc. services and have been removed.

		private void MenuItemQueryMonitor_Click(object sender,EventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.QueryMonitor)) {
				return;
				}
			SecurityLogs.MakeLogEntry(EnumPermType.QueryMonitor,0,"Query Monitor opened.");
			new FormQueryMonitor().Show();//Mildly annoying because this tool cannot be interacted with when other windows utilize ShowDialog()...
			/*********************************************************************************************************************************
				//The following code does not work.  Well, technically it works but ODGrid.OnPaint() is not thread safe so it crashes after a while.
				ODThread threadQueryMonitor=new ODThread((o) => {
					using FormQueryMonitor FormQM=new FormQueryMonitor();
					Application.Run(FormQM);//FormQM.ShowDialog() closes as soon as a button is clicked.  Give the query monitor its own OS Message Queue.
				});
				threadQueryMonitor.AddExceptionHandler((ex) => ex.DoNothing());
				threadQueryMonitor.SetApartmentState(ApartmentState.STA);
				threadQueryMonitor.Name=$"QueryMonitorThread_{DateTime.Now.Ticks}";
				threadQueryMonitor.Start();
			**********************************************************************************************************************************/
		}

		private void menuItemUpdate_Click(object sender, System.EventArgs e) {
			//Opens the local update window (update history, update setup, copying program files into the database for other workstations).
			//It no longer checks Open Dental's servers for new versions.
			using FormUpdate formUpdate = new FormUpdate();
			formUpdate.ShowDialog();
			SecurityLogs.MakeLogEntry(EnumPermType.Setup,0,"Opened Update Window.");
		}

		private void menuItemAbout_Click(object sender, System.EventArgs e) {
			using FormAbout formAbout=new FormAbout();
			formAbout.ShowDialog();
		}
		#endregion Menu - Help

		#region LogOn
		///<summary>Logs on a user using the passed in credentials or Active Directory or the good old-fashioned log on window.</summary>
		private void LogOnOpenDentalUser(string odUser,string odPassword,string domainUserFromCmd) {
			if(StartWithoutDatabase.IsOn) {
				LogOnWithoutDatabase(odUser,odPassword,domainUserFromCmd);
				return;
			}
			//CurUser will be set if using web service because login from ChooseDatabase window.
			if(Security.CurUser!=null) {
				if(!CheckForPasswordReset()) {
					return;
				}
				Security.IsUserLoggedIn=true;
				AccessLog.SignInOrOut(Lan.g(this,"User:")+" "+Security.CurUser.UserName+" "+Lan.g(this,"has logged on."));
				return;
			}
			#region eCW Tight or Full
			//Leave Security.CurUser null if a user was passed in on the commandline.  If starting OD manually, it continues below.
			if(Programs.UsingEcwTightOrFullMode() && odUser!="") {
				//Purposefully leave Security.CurUser as null.
				Security.IsUserLoggedIn=true;//This might be wrong.  We set to true for backward compatibility.
				return;
			}
			#endregion
			#region Command Line Args
			//Both a username and password was passed in via command line arguments.
			if(odUser!="" && odPassword!="") {
				try {
					bool isEcwTightOrFullMode=Programs.UsingEcwTightOrFullMode();
					Security.CurUser=Userods.CheckUserAndPassword(odUser,odPassword,isEcwTightOrFullMode);
					OpenPmsDentalBusiness.Api.ApiConnection.NoteSignIn(Security.CurUser,OpenPmsDentalBusiness.Api.ApiAuthMethod.Password);
					OpenPmsDentalBusiness.Api.ApiConnection.OpenSessionSoon();//READS-L5
					if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
						string pw=odPassword;
						if(isEcwTightOrFullMode) {//ecw requires hash, but non-ecw requires actual password
							pw=Authentication.HashPasswordMD5(pw,true);
						}
						Security.PasswordTyped=pw;
					}
				}
				catch(Exception ex) {
					MessageBox.Show(ex.Message);
					Application.Exit();
					return;
				}
				if(!CheckForPasswordReset()) {
					return;
				}
				AccessLog.SignInOrOut(Lan.g(this,"User:")+" "+Security.CurUser.UserName+" "+Lan.g(this,"has logged on via command line."));
			}
			#endregion
			#region Good Old-fashioned Log On
			if(Security.CurUser==null) {//Security.CurUser could be set if valid command line arguments were passed in.
				#region Admin User No Password
				if(!Userods.HasSecurityAdminUserNoCache()) {
					MsgBox.Show(this,"There are no users with the SecurityAdmin permission.  Call support.");
					Application.Exit();
					return;
				}
				long userNumFirstAdminNoPass=Userods.GetFirstSecurityAdminUserNumNoPasswordNoCache();
				if(userNumFirstAdminNoPass > 0) {
					Security.CurUser=Userods.GetUserNoCache(userNumFirstAdminNoPass);
					if(!CheckForPasswordReset()) {
						return;
					}
					AccessLog.SignInOrOut(Lan.g(this,"User:")+" "+Security.CurUser.UserName+" "+Lan.g(this,"has logged on."));
				}
				#endregion
				#region Domain Login
				else if(DomainLogin.IsEnabled()) {//Domain login on, with a path. The shared helper (DomainLogin.cs) also serves the change-user prompts.
					try {
						Logger.LogToPath("Domain Login",LogPath.Startup,LogPhase.Start);
						//The Windows user who runs the program, in the domain of the LDAP Path, while the domain says that the account is active. The Central Manager's DomainUser signs in that user only.
						SerializableDictionary<long,string> dictDomainUserNumsAndNames=DomainLogin.GetStartupUsers(domainUserFromCmd,Environment.UserName);
						Logger.LogToPath("Domain Login",LogPath.Startup,LogPhase.End);
						if(dictDomainUserNumsAndNames.Count==0) { //Log on normally
							ShowLogOn();
						}
						else if(dictDomainUserNumsAndNames.Count > 1) { //Select a user if multiple users linked to the current domain user
							InputBox inputBox=new InputBox(Lan.g(this,"Select an Open PMS - Dental user to log in with:"),dictDomainUserNumsAndNames.Select(x => x.Value).ToList());
							inputBox.ShowDialog();
							if(inputBox.IsDialogOK) {
								Security.CurUser=Userods.GetUserNoCache(dictDomainUserNumsAndNames.Keys.ElementAt(inputBox.SelectedIndex));
								OpenPmsDentalBusiness.Api.ApiConnection.NoteSignIn(Security.CurUser,OpenPmsDentalBusiness.Api.ApiAuthMethod.OperatingSystem);
								OpenPmsDentalBusiness.Api.ApiConnection.OpenSessionSoon();//READS-L5
								if(!CheckForPasswordReset()) {
									return;
								}
								AccessLog.WindowsSignIn();
							}
							else {
								ShowLogOn();
							}
						}
						else { //log on automatically if only one user is linked to current domain user
							Security.CurUser=Userods.GetUserNoCache(dictDomainUserNumsAndNames.Keys.First());
							OpenPmsDentalBusiness.Api.ApiConnection.NoteSignIn(Security.CurUser,OpenPmsDentalBusiness.Api.ApiAuthMethod.OperatingSystem);
							OpenPmsDentalBusiness.Api.ApiConnection.OpenSessionSoon();//READS-L5
							if(!CheckForPasswordReset()) {
								return;
							}
							AccessLog.WindowsSignIn();
						}
					}
					catch(Exception ex) {
						Logger.LogToPath("Domain Login Failed: "+ex.Message,LogPath.Startup,LogPhase.Unspecified);
						ShowLogOn();
						Security.IsUserLoggedIn=Security.CurUser!=null;
						return;
					}
				}
				#endregion
				#region Manual LogOn Window
				else {
					ShowLogOn();
				}
				#endregion
			}
			#endregion
			Security.IsUserLoggedIn=Security.CurUser!=null;//Logged in at this point, unless the log on window was cancelled: the program is closing then.
		}

		///<summary>Show the log on window.</summary>
		private void ShowLogOn(bool doClearCaches=false) {
			Logger.LogToPath("ShowLogOn",LogPath.Startup,LogPhase.Start);
			Userods.SetIsCacheAllowed(false);
			using FormLogOn formLogOn=new FormLogOn(doRefreshSecurityCache:false,doClearCaches:doClearCaches);
			formLogOn.ShowDialog(this);
			if(formLogOn.DialogResult!=DialogResult.OK) {
				//Using FormLogOn_.DialogResult==DailogResult.CANCEL previously resulted in a null user/UE.
				CloseOpenForms(isForceClose:true);
				Cursor=Cursors.Default;
				Application.Exit();
			}
			if(!DomainLogin.IsWindowsAccountsOnly) {
				CheckForPasswordReset(formLogOn.IsAdminWithoutPassword);
			}
			Userods.SetIsCacheAllowed(true);
			if(StartWithoutDatabase.IsOn && (Security.CurUser==null || !WaitForListsOfUser())) {
				return;//cancelled: the program is closing
			}
			if(formLogOn.RefreshSecurityCache) {//Refresh the cache if we need to since cache allowed was just set to true
				DataValid.SetInvalid(InvalidType.Security);
			}
			RefreshMenuFrontDesk();//API-1: the signed-in user may differ.
			Logger.LogToPath("ShowLogOn",LogPath.Startup,LogPhase.End);
		}

		///<summary>Checks to see if the currently logged-in user needs to reset their password.  If they do, then this method will force the user to reset the password otherwise the program will exit.
		///isAdminWithoutPassword: the log on window let in an administrator without a password, who must choose one whatever else is stored.
		///False when the user cancelled: nobody is logged in then, and the program is closing.</summary>
		private bool CheckForPasswordReset(bool isAdminWithoutPassword=false) {
			if(Security.CurUser==null) {
				return true;
			}
			string passwordTyped="";
			PasswordResetStatus passwordResetStatus=UserLogOn.ResetPasswordIfRequired(Security.CurUser,() => {
				NewPassword newPassword=SecurityL.AskNewPassword();
				passwordTyped=newPassword?.Typed;
				return newPassword;
			},out string message,isAdminWithoutPassword:isAdminWithoutPassword);
			bool isNotLoggedOn=passwordResetStatus==PasswordResetStatus.Cancelled || passwordResetStatus==PasswordResetStatus.ChangeInCentralManager
				|| passwordResetStatus==PasswordResetStatus.SignInAnotherWay
				|| (isAdminWithoutPassword && passwordResetStatus!=PasswordResetStatus.Changed);
			if(isNotLoggedOn && message!="") {
				MessageBox.Show(message);
			}
			if(isNotLoggedOn) {
				CloseOpenForms(isForceClose:true);//as when the log on window is cancelled, so that no other window can keep the program open
				OpenPmsDentalBusiness.Api.ApiConnection.EndSession();//of somebody who is not logged on after all
				Security.CurUser=null;
				Security.IsUserLoggedIn=false;
				Cursor=Cursors.Default;
				Application.Exit();
				return false;
			}
			if(passwordResetStatus==PasswordResetStatus.Changed) {
				DataValid.SetInvalid(InvalidType.Security);
				Security.PasswordTyped=passwordTyped;//Update the last typed in for middle tier refresh
				Security.CurUser=Userods.GetUserNoCache(Security.CurUser.UserNum);//UpdatePassword() changes multiple fields.  Refresh from db.
			}
			if(isAdminWithoutPassword) {//the log on window leaves both to this method
				Security.IsUserLoggedIn=true;
				AccessLog.SignInOrOut(Lan.g(this,"User:")+" "+Security.CurUser.UserName+" "+Lan.g(this,"has logged on."));
			}
			if(passwordResetStatus==PasswordResetStatus.NotSaved) {
				MessageBox.Show(message);//They are asked again at the next log on.
			}
			//Record last login time always, regardless of if we are changing password or not.
			//This catches domain logins, middle-tier, regular login, and logging in with passwords disabled.
			try {
				Security.CurUser.DateTLastLogin=DateTime.Now;
				Userods.UpdateDateTLastLogin(Security.CurUser);
				//Do not send a Signalod with DataValid.SetInvalid because that creates too much network traffic in a large org.
				//It's ok if DateTLastLogin is stale on other workstations because it's not used for anything.
			}
			catch(Exception ex) {
				MessageBox.Show(ex.Message);
			}
			return true;
		}
		#endregion LogOn

		#region Logoff

		///<summary>Returns a list of forms that are currently open, excluding FormOpenDental, FormLogOn, and duplicates. This method is typically called in order to close any open forms except the aforementioned ones.  Therefore, the list returned is ordered with the intent that the calling method will close children first and then parents last.</summary>
		private List<Form> GetOpenForms() {
			if(this.InvokeRequired) {
				return (List<Form>)this.Invoke(new Func<List<Form>>(() => GetOpenForms()));
			}
			List<Form> listFormsOpen=new List<Form>();
			for(int f=Application.OpenForms.Count-1;f>=0;f--) {//Loop backwards assuming children are added later in the collection.
				Form formOpen=Application.OpenForms[f];
				if(listFormsOpen.Contains(formOpen)){//MS list has duplicates
					continue;
				}
				if(formOpen==this) {// main form
					continue;
				}
				if(formOpen.Name=="FormLogOn") {
					continue;
				}
				if(formOpen is FormModuleWindow) {//FB-2c: a module's own window is the main window's; it puts the module back itself (5.10)
					continue;
				}
				listFormsOpen.Add(Application.OpenForms[f]);
			}
			return listFormsOpen;
		}

		///<summary>Enumerates open forms and saves work for those forms which have a save handler.  Some forms are closed as part of saving work.</summary>
		private bool SaveWork(bool isForceClose) {
			if(this.InvokeRequired) {
				return (bool)this.Invoke(new Func<bool>(() => SaveWork(isForceClose)));
			}
			List<Form> listFormsOpen=GetOpenForms();
			for(int i=0;i<listFormsOpen.Count;i++) {
				//If force closing, we HAVE to forcefully close everything related to Open Dental, regardless of plugins.  Otherwise, give plugins a chance to stop the log off event.
				if(!isForceClose) {
					//This hook was moved into this method so that the form closing loop could be shared.
					//It is correctly named and was not updated to say "FormOpenDental.CloseOpenForms" on purpose for backwards compatibility.
					if(Plugins.HookMethod(this,"FormOpenDental.LogOffNow_loopingforms",listFormsOpen[i])) {
						continue;//if some criteria are met in the hook, don't close a certain form
					}
				}
				if(listFormsOpen[i].Name=="FormWikiEdit") {
					if(!isForceClose) {
						if(!MsgBox.Show(this,MsgBoxButtons.OKCancel,"You are currently editing a wiki page and it will be saved as a draft.  Continue?")) {
							return false;//This form needs to stay open and the close operation should be aborted.
						}
					}
				}
			}
			ODEvent.Fire(ODEventType.Shutdown,isForceClose);//just for CC recurring charges
			if(listFormsOpen.Exists(x => x.Name=="FormCommItem")) {//the name a WPF window's frame gets from FrmCommItem
				//Once: every open commlog hears it and saves itself when it should (FrmCommItem.IsSavedOnClose).
				ODEvent.Fire(ODEventType.CommItemSave,isForceClose ? "ShutdownAllWorkstations" : null);
			}
			for(int i=0;i<listFormsOpen.Count;i++) {
				if(listFormsOpen[i].Name=="FormWikiEdit") {
					ODEvent.Fire(ODEventType.WikiSave);
				}
			}
			if(listFormsOpen.Exists(x => x is FormEmailMessageEdit)) {
				ODEvent.Fire(ODEventType.EmailSave,isForceClose);//once: every open e-mail hears it
				if(!isForceClose && listFormsOpen.Exists(x => x is FormEmailMessageEdit formEmailMessageEdit && formEmailMessageEdit.IsDraftNotSaved)) {
					return false;//TYPED-TEXT: its window has said why, and stays open with what was typed
				}
			}
			return true;
		}

		///<summary>Do not call this function inside of an invoke, or else the form closing events will not return from ShowDialog() calls in time.
		///Closes all open forms except FormOpenDental.  Set isForceClose to true if you want to close all forms asynchronously.  Set 
		///forceCloseTimeoutMS when isForceClose is set to true to specify a timeout value for forms that take too long to close, e.g. a form hanging in 
		///a FormClosing event on a MessageBox.  If the timeout value is reached, the program will exit.  E.g. FormWikiEdit will ask users on closing if 
		///they are sure they want to discard unsaved work.  Returns false if there is an open form that requests attention, thus needs to stop the 
		///closing of the forms.</summary>
		public bool CloseOpenForms(bool isForceClose,int forceCloseTimeoutMS=15000,bool isSnip=false) {
			if(!SaveWork(isForceClose)) {
				return false;
			}
			if(!isForceClose && !PatientWindows_TryCloseAll()) {//FB-2d: the windows beside the program, the ortho charts with them.
				return false;
			}
			if(!isForceClose && !FormOrthoChart.PromptCloseAllForLogOff()) {//25.3: ortho charts can be open in the background with unsaved edits.
				return false;
			}
			if(isForceClose && !isSnip) {//25.3: forced, so open ortho charts close without asking. Any other close of one is a user close that asks.
				FormOrthoChart.MarkAllForForcedClose();
				this.InvokeIfRequired(() => _dictationHost?.KeepRecording());//SCRIBE-1c: its window and the note's would ask what to do with the recording
			}
			List<Form> listFormsToClose=GetOpenForms();
			#region Close forms and quit threads.  Some form closing events rely on the closing events of parent forms.
			if(controlImages!=null) {//null if the program closes before start-up has created the Images module
				controlImages.InvokeIfRequired(() => controlImages.CloseFloaters());
			}
			while(listFormsToClose.Count > 0) {
				Form formToClose=listFormsToClose[0];
				if(isSnip) {
					if(!formToClose.Modal) {
						listFormsToClose.Remove(formToClose);//don't close windows that are not dialogs
						continue;
					}
				}
				bool hasShown=false;
				while(!hasShown) {
					hasShown=true;//In case not inherited ODForm.
					if(formToClose is FormODBase) {
						hasShown=((FormODBase)formToClose).HasShown;
					}
					else if(formToClose.GetType().GetProperty("HasShown")!=null) {
						//Is a Form and has property HasShown => Assume is an ODForm.  Ex FormHelpBrowser is not an ODForm.
						hasShown=(bool)formToClose.GetType().GetProperty("HasShown").GetValue(formToClose);
					}
					//Window handle has not been created yet.  Calling formToClose.Invoke() will throw an InvalidOperationException.
					//GetOpenForms() will return a subset of forms which are in the Application.OpenForms array.
					//A form can only be placed into the Application.OpenForms array if Show() or ShowDialog() is called on it.
					//The fact that Show() or ShowDialog() was called on the form, means that the form constructor ran completely before showing,
					//therefore nothing in the constructor could cause the loop to lock up here.					
					//When Show() or ShowDialog() is called, the form will fire the Load() event followed by the Shown() event.
					//Therefore, a form returned by GetOpenForms() will fire the Load() event of the form, then the Shown() event.
					//If the form gets stuck in the Load() event due to an infinite or very long waiting period (ex Lan.F() lost connection to database),
					//then the main thread will lock up and CloseOpenForms() thread will not fire and we will never get here anyway,
					//unless CloseOpenForms() is called from a thread, in which case sleeping will not affect the main loop.
					//Finally, since we are here and the form will eventually fire the Shown() event, we can count on HasShown quickly becoming true.
					if(!hasShown) {
						Thread.Sleep(100);//Check 10 times per second.
					}
				}
				if(isForceClose) {
					ODThread threadCloseForm=new ODThread((o) => {
						if(!IsDisposedOrClosed(formToClose)) {
							formToClose.Invoke(formToClose.Close);
						}
					});
					threadCloseForm.Name="ForceCloseForm";
					bool hasError=false;
					threadCloseForm.AddExceptionHandler((ex) => {
						hasError=true;
						ODException.SwallowAnyException(() => {
							//A FormClosing() or FormClosed() event caused an exception.  Try to submit the exception so that we are made aware.
							BugSubmissions.SubmitException(new ODException(
									"Form failed to close when force closing.\r\n"
									+"FormName: "+formToClose.Name+"\r\n"
									+"FormType: "+formToClose.GetType().FullName+"\r\n"
									+"FormIsODForm: "+((formToClose is FormODBase)?"Yes":"No")+"\r\n"
									+"FormIsDiposed: "+(FormODBase.IsDisposedOrClosed(formToClose)?"Yes":"No")+"\r\n"
									,"",ex),
								threadCloseForm.Name);
						});
					});
					threadCloseForm.Start();
					bool hasJoined=threadCloseForm.Join(1000);//Give the form a limited amount of time to close, and continue if not responsive.
					this.Invoke(Application.DoEvents);//Run on main thread so that ShowDialog() for the form will continue in the parent context immediately.
					if(!hasJoined) {
						//Join no longer aborts the thread (net10-plan, S3a-1). It is usually still waiting for the main thread to run its Close, which the
						//DoEvents above has just done, so it gets one more limited wait to finish before the check below. That wait does not make an error
						//reported: once the first Join has timed out, ODThread no longer passes the thread's exceptions to the handler above (hasError stays
						//false, nothing is submitted) but logs them (ODCancellation.Log, S3a-1b). A form that is still open after it is disposed below like
						//a form that failed to close, and the thread ends on its own (it is a background thread now).
						threadCloseForm.Join(1000);
					}
					if(hasError || !IsDisposedOrClosed(formToClose)) {
						formToClose.Invoke(formToClose.Dispose);//If failed to close, kill window so that the ShowDialog() call can continue in parent context.
					}
					//In case the form we just closed created new popup forms inside the FormClosing or FormClosed event,
					//we need to check for newly created forms and add them to the queue of forms to close.
					//Any new forms will be closed next, so that child forms are closed as soon as possible before closing any parent forms.
					List<Form> listFormsNew=GetOpenForms();
					for(int i=0;i<listFormsToClose.Count;i++) {
						listFormsNew.Remove(listFormsToClose[i]);
					}
					for(int i=0;i<listFormsNew.Count;i++) {
						listFormsToClose.Insert(0,listFormsNew[i]);
					}
				}
				else {//User manually chose to logoff/shutdown.  Gracefully close each window.
					//If the window which showed the messagebox popup causes the form to stay open, then stop the log off event, because the user chose to.
					formToClose.InvokeIfRequired(() => formToClose.Close());//Attempt to close the form, even if created in another thread (ex FormHelpBrowser).
					//Run Applicaiton.DoEvents() to allow the FormClosing/FormClosed events to fire in the form before checking if they have closed below.
					Application.DoEvents();//Required due to invoking.  Otherwise FormClosing/FormClosed will not fire until after we exit CloseOpenForms.
					if(!IsDisposedOrClosed(formToClose)) {
						//E.g. The wiki edit window will ask users if they want to lose their work or continue working.  This will get hit if they chose to continue working.
						return false;//This form needs to stay open and stop all other forms from being closed.
					}
				}
				listFormsToClose.Remove(formToClose);
			}
			#endregion
			return true;//All open forms have been closed at this point.
		}

		private void LogOffNow() {
			bool isForceClose=PrefC.LogOffTimer>0;
			LogOffNow(isForceClose);
		}

		public void LogOffNow(bool isForced) {
			if(isForced) {
				PatientNoteL.IsLogOffForced=true;//TYPED-TEXT: until somebody signs in (TellWaiting). A log-off by hand leaves it: the program's own can be at work already
			}
			long generationSignIn=OpenPmsDentalBusiness.Api.ApiConnection.GetGenerationSignIn();
			try {
				if(!CloseOpenForms(isForced)) {
					return;//A form is still open.  Do not continue to log the user off.
				}
				if(IsLoggedOffMeanwhile(generationSignIn)) {
					return;
				}
				FinishLogOff(isForced);
			}
			finally {
				//Still signed in (a form stayed open, something went wrong) or signed in again. Not by a log-off by hand whose question the program's own has just closed: that one goes on, and asks nothing.
				if(Security.CurUser!=null && (isForced || generationSignIn!=OpenPmsDentalBusiness.Api.ApiConnection.GetGenerationSignIn())) {
					PatientNoteL.IsLogOffForced=false;
				}
			}
		}

		///<summary>TYPED-TEXT: while a question of a log-off by hand stood on the screen, the program logged the user off by itself, and somebody may be signed in again: this log-off is over, and must not log them off.</summary>
		private bool IsLoggedOffMeanwhile(long generationSignIn) {
			if(generationSignIn==OpenPmsDentalBusiness.Api.ApiConnection.GetGenerationSignIn()) {
				return false;
			}
			if(Security.CurUser!=null) {
				this.InvokeIfRequired(SetModuleSelected);//this log-off can have emptied what they see
			}
			return true;
		}

		private void FinishLogOff(bool isForced) {
			if(this.InvokeRequired) {
				this.Invoke(() => { FinishLogOff(isForced); });
				return;
			}
			Plugins.HookAddCode(this,"FormOpenDental.FinishLogOff_start",isForced);//perform logoff 
			NullUserCheck("FinishLogOff");
			long generationSignIn=OpenPmsDentalBusiness.Api.ApiConnection.GetGenerationSignIn();
			if(!isForced) {
				ClaimPrints_WaitForAll();
			}
			ModuleWindows_PutBackAll();//FB-2c (5.10): every module back, remembered for the next sign-in
			_moduleTypeLast=moduleBar.SelectedModule;
			moduleBar.SelectedModule=EnumModuleType.None;
			moduleBar.Invalidate();
			UnselectActive(true);
			AllNeutral();
			controlChart.UserLogOffCommited();//Ensures that we refresh view when user logs back on or a new user logs on.
			if(IsLoggedOffMeanwhile(generationSignIn)) {//one of the modules showed something
				return;
			}
			if(userControlTasks1.Visible) {
				userControlTasks1.ClearLogOff();
			}
			if(isForced) {
				AccessLog.SignInOrOut("User: "+Security.CurUser.UserName+" has auto logged off.");
			}
			else {
				AccessLog.SignInOrOut("User: "+Security.CurUser.UserName+" has logged off.");
			}
			Clinics.LogOff();
			//CRM-1: the CRM stops (its refresh, its windows, its buttons) before the session it uses ends (docs/specs/crm.md, 11.1).
			StopCrm();
			StopDictation();//SCRIBE-1c: a recording under way is kept on this computer
			EndApiEvents();//API-EVENTS: the main window's subscriptions end before the session (and with it the stream)
			OpenPmsDentalBusiness.Api.PatientsArea.BackgroundSaves.Shared.WaitForClosing(PatientNoteL.TimeSpanLogOffMax);//TYPED-TEXT: a note that was just typed is on its way in this session
			controlImages.UserLeaves();//TYPED-TEXT: what was drawn on an image, too
			if(IsLoggedOffMeanwhile(generationSignIn)) {
				return;
			}
			PatientNoteL.IsLogOffForced=true;//nobody's text shows at the log-on window
			//API-0: the user's OpenPMS API session ends with the sign-in, when one was opened (docs/specs/openpms-api-mode.md, 3.5). Never throws.
			OpenPmsDentalBusiness.Api.ApiConnection.EndSession();
			EndWorkflow();//API-2: the Workflow window and the alert monitor end with the sign-in (3.7.1)
			CloseCameraSetup();//UI-ORG-1: Setup > Imaging > Camera's window lets the camera go
			Userod userod=Security.CurUser;
			Security.CurUser=null;
			_listTasksReminders=null;
			_listTaskNumsNormal=null;
			controlAppt.RefreshReminders(new List<Task>());
			RefreshTasksNotification();
			Security.IsUserLoggedIn=false;
			Text=PatientL.GetMainTitle(null,0);
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Security.CurUser=userod;//so that the queries in FormLogOn() will work for the web service, since the web service requires a valid user to run queries.
			}
			SetTimersAndThreads(false);//Safe to stop timers since this method was invoked on the main thread if required.
			userControlDashboard.CloseDashboard(true);
			ShowLogOn(doClearCaches:true);//Clear all caches upon showing the login window, so that there's no stale data sitting in them while logged off or right after logging in.
			if(Security.CurUser==null) {
				return;//Cancelled: nobody is logged in and the program is closing.
			}
			PatientNoteL.IsLogOffForced=false;//somebody is here again
			SignalsTick(isAllInvalidTypes:false); //Update SignalLastRefreshed and only refresh high priority caches
			//If a different user logs on and they have clinics enabled, and they don't want data to persist, then clear the patient drop down history
			//since the current user may not have permission to access patients from the same clinic(s) as the old user
			if(userod.UserNum==Security.CurUser.UserNum || !PrefC.HasClinicsEnabled) {
				//continue //we do not need to blank out patient or menu
			}
			else if(!PrefC.GetBool(PrefName.PatientMaintainedOnUserChange)) {//not the same user and clinics are enabled. 
				PatNumCur=0;
				PatientL.RemoveAllFromMenu(menuPatient);
			}
			else {
				//Preserve data if new user is allowed to access the same clinics
				List<Clinic> listClinicsForUser=Clinics.GetAllForUserod(Security.CurUser);
				List<Patient> listPatientsMenuLim=PatientL.GetPatientsLimFromMenu();
				for(int i=0;i<listPatientsMenuLim.Count;i++) {
					if(!listClinicsForUser.Select(x => x.ClinicNum).Contains(listPatientsMenuLim[i].ClinicNum)) {
						//user is not allowed to access the clinic this patient is located in, remove.
						PatientL.RemoveFromMenu(listPatientsMenuLim[i].PatNum);
						if(PatNumCur==listPatientsMenuLim[i].PatNum) {
							PatNumCur=0;
						}
					}
				}
			}
			//CRM-1: Security.GetModule knows modules 0 to 6; a user whose last module was the CRM gets the first module they may open (the CRM, if it is
			//there for them, appears after the check below).
			moduleBar.SelectedIndex=Security.GetModule(_moduleTypeLast==EnumModuleType.Crm ? -1 : moduleBar.IndexOf(_moduleTypeLast));
			moduleBar.Invalidate();
			if(PrefC.HasClinicsEnabled) {
				Clinics.LoadClinicNumForUser();
				RefreshMenuClinics();
			}
			if(PatNumCur!=0 && userod.UserNum!=Security.CurUser.UserNum) {
				//The patient stays loaded for a different user, so the PatNumCur setter does not run: the new user's Patient Selected entry (25.4).
				PatientSelectedAudit.LogIfEnabled(PatNumCur);
			}
			SetModuleSelected();
			Patient patient=Patients.GetPat(PatNumCur);//pat could be null
			Text=PatientL.GetMainTitle(patient,Clinics.ClinicNum);//handles pat==null by not displaying pat name in title bar
			FillPatientButton(patient);
			if(userControlTasks1.Visible) {
				userControlTasks1.InitializeOnStartup();
			}
			BeginODDashboardStarterThread();
			SetTimersAndThreads(true);//Safe to start timers since this method was invoked on the main thread if required.
			ImagesWaitingL.TellAtSignIn(this);
			BeginInvoke((Action)PatientNoteL.TellWaiting);//TYPED-TEXT: what this user typed before, and nobody else's
			StartCrm();//CRM-1: the next user's CRM, decided on a background thread
			StartDictation();//SCRIBE-1c
			BeginInvoke((Action)ModuleWindows_Restore);//FB-2c (5.8): the user's module windows open again
			//User logged back in so log on form is no longer the active window.
			_isFormLogOnLastActive=false;
			Security.DateTimeLastActivity=DateTime.Now;
			if(moduleBar.SelectedModule==EnumModuleType.None) {
				MsgBox.Show(this,"You do not have permission to use any modules.");
			}
		}

		///<summary>Call this method in places where Security.CurUser should not be null in order to
		///log additional information locally when a null Security.CurUser is detected.  Does nothing if CurUser is not null.</summary>
		private void NullUserCheck(string methodName) {
			if(Security.CurUser!=null) {
				return;
			}
			StringBuilder stringBuilder=new StringBuilder("OpenForms:");
			for(int i=0;i<Application.OpenForms.Count;i++) {
				stringBuilder.Append($"\r\n  {(Application.OpenForms[i]==null ? "Unknown" : Application.OpenForms[i].Name)}");
			}
			ODException.SwallowAnyException(() => BugSubmissions.SubmitException(new ODException("Null user detected during log off.\r\n"
				+$"Method: {methodName}\r\n"
				+$"ActiveForm.Name: {(FormODBase.ActiveForm==null ? "Unknown" : FormODBase.ActiveForm.Name)}\r\n"
				+stringBuilder.ToString()))
			);
		}
		#endregion Logoff

		#region Closing
		///<summary>Called when a shutdown signal is found. why: what the user reads first, when this program may not go on (READS-L5).</summary>
		private void InitiateShutdown(bool doShutdownAll=true,string why="") {
			//If no user is logged in, simply process the kill command immediately.
			if(Security.CurUser==null) {
				Logger.WriteLine("Shutdown signal found while logged out. Closing Open PMS - Dental.","Signals");
				ProcessKillCommand();
				return;
			}
			if(timerSignals.Tag?.ToString()=="shutdown") {
				//We have already responded to the shutdown signal.
				return;
			}
			timerSignals.Enabled=false;//quit receiving signals.
			timerSignals.Tag="shutdown";
			string msg = "";
			if(!doShutdownAll) {
				msg="Your instance of Open PMS - Dental ";
			}
			else if(ProgramNames.IsProgramProcessName(Process.GetCurrentProcess().ProcessName)) {
				msg+="All copies of Open PMS - Dental ";
			}
			else {
				msg+=Process.GetCurrentProcess().ProcessName+" ";
			}
			msg+=Lan.g(this,"will shut down in 15 seconds.  Quickly click OK on any open windows with unsaved data.");
			if(why!="") {
				msg=why+"\r\n\r\n"+msg;
			}
			MsgBoxCopyPaste msgBoxCopyPaste = new MsgBoxCopyPaste(msg);
			msgBoxCopyPaste.Size=new Size(300,300);
			msgBoxCopyPaste.TopMost=true;
			msgBoxCopyPaste.Show();
			BeginShutdownThread();
			return;
		}

		///<summary></summary>
		public void ProcessKillCommand() {
			//It is crucial that every form be forcefully closed so that they do not stay connected to a database that has been updated to a more recent version.
			CloseOpenForms(true);
			Application.Exit();//This will call FormOpenDental's closing event which will clean up all threads that are currently running.
		}

		///<summary></summary>
		public static void S_ProcessKillCommand() {
			_formOpenDentalSingleton.ProcessKillCommand();
		}

		private void SystemEvents_SessionSwitch(object sender,SessionSwitchEventArgs e) {
			Visits_SessionSwitch(e.Reason);//SCRIBE-8b: a visit's recording is paused while nobody can see that it records
			if(e.Reason!=SessionSwitchReason.SessionLock) {
				return;
			}
			//CurUser will be null if Open Dental is already in a 'logged off' state.  Check Security.IsUserLoggedIn as well because Middle Tier does not 
			//set CurUser to null when logging off.
			//Also catches the case where Open Dental has NEVER connected to a database yet and checking PrefC would throw an exception (no db conn).
			if(Security.CurUser==null || !Security.IsUserLoggedIn) {
				return;
			}
			if(!PrefC.GetBool(PrefName.SecurityLogOffWithWindows)) {
				return;
			}
			LogOffNow(true);
		}

		private void FormOpenDental_Deactivate(object sender,EventArgs e) {
			//There is a chance that the user has gone to a non-modal form (e.g. task) and can change the patient from that form.
			//We need to save the Treatment Note in the chart module because the "on leave" event might not get fired for the text box.
			//FB-2c (5.7): a module window saves its own module's notes (ModuleWindows_SaveNotes)
			if(!ModuleWindows_IsInWindow(EnumModuleType.Chart) && controlChart.IsTreatmentNoteChanged) {
				controlChart.UpdateTreatmentNote(EnumNoteSave.Unasked);
			}
			if(!ModuleWindows_IsInWindow(EnumModuleType.Account)) {
				if(controlAccount.canUpdateUrgFinNote()) {
					controlAccount.UpdateUrgFinNote(EnumNoteSave.Unasked);
				}
				if(controlAccount.canUpdateFinNote()) {
					controlAccount.UpdateFinNote(EnumNoteSave.Unasked);
				}
			}
			if(!ModuleWindows_IsInWindow(EnumModuleType.TreatPlan) && controlTreat.HasNoteChanged) {
				controlTreat.UpdateTPNoteIfNeeded();
			}
		}

		private void FormOpenDental_FormClosing(object sender,FormClosingEventArgs e) {
			if(e.CloseReason==CloseReason.UserClosing && !_isClosingAfterSoftphone && Security.CurUser!=null && Security.IsUserLoggedIn) {//Checking if User clicked the 'X' button
				if(!AreYouSurePrompt(Security.CurUser.UserNum,Lan.g(this,"Are you sure you would like to close?"))) {
					e.Cancel=true;
					return;
				}
			}
			//CRM-3a: the softphone unregisters before the program closes (the close is held and comes again, FormOpenDentalSoftphone.cs).
			if(HoldCloseForSoftphone(e)) {
				return;
			}
			try {
				FormOpenDentalClosing(sender,e);
			}
			catch(Exception ex) {
				try {
					//Allow the program to close quietly, but send us at HQ a bug report so we can look into the problem.
					BugSubmissions.SubmitException(ex,patNumCur:PatNumCur);
				}
				catch(Exception exp) {
					exp.DoNothing();
				}
			}
		}

		private void FormOpenDentalClosing(object sender,FormClosingEventArgs e) {
			//ExitCode will only be set if trying to silently update.  
			//If we start using ExitCode for anything other than silently updating, this can be moved towards the bottom of this closing.
			//If moved to the bottom, all of the clean up code that this closing event does needs to be considered in regards to updating silently from a CEMT computer.
			if(ExitCode!=0) {
				Environment.Exit(ExitCode);
			}
			List<Form> listFormsToClose=GetOpenForms();
			bool hadMultipleFormsOpen=listFormsToClose.Count>0;
			//CloseOpenForms should have already been called with isForceClose=true if we are force closing Open Dental
			//In that scenario, calling CloseOpenForms with isForceClose=false should not leave the program open.
			//However, if Open Dental is closing from any other means, we want to give all forms the opportunity to stop closing.
			//Example, if you have FormWikiEdit open, it will attempt to save it as a draft unless the user wants to back out.
			if(!CloseOpenForms(false)) {
				e.Cancel=true;
				return;
			}
			if(hadMultipleFormsOpen) {
				//If this form is closing because someone called Application.Exit, then the call above to CloseOpenForms would cause an exception later in 
				//Application.Exit because CloseOpenForms altered a collection inside a foreach loop inside of Application.Exit. We still want to exit, but
				//we need to start afresh in order to not cause an exception.
				e.Cancel=true;
				this.BeginInvoke(() => Application.Exit());
				return;
			}
			//Put any meaningful code below this point. The hadMultipleFormsOpen check above can lead to this method being invoked twice.
			//The first invoke only exists to invoke the second invoke.
			if(e.CloseReason==CloseReason.UserClosing || e.CloseReason==CloseReason.ApplicationExitCall) {//not when Windows ends the session
				ODException.SwallowAnyException(ClaimPrints_WaitForAll);
			}
			ODException.SwallowAnyException(ModuleWindows_PutBackAll);//FB-2c (5.10): notes saved, layout kept, windows closed
			if((e.CloseReason==CloseReason.UserClosing || e.CloseReason==CloseReason.ApplicationExitCall) && timerSignals.Tag?.ToString()!="shutdown") {//somebody is there to answer
				ODException.SwallowAnyException(controlChart.ProgramCloses);
				ODException.SwallowAnyException(controlAccount.ProgramCloses);
				ODException.SwallowAnyException(controlTreat.UpdateTPNoteIfNeeded);
				ODException.SwallowAnyException(controlImages.UserLeaves);
				ODException.SwallowAnyException(PatientNoteL.TellUnderWay);//last: what still has no answer
			}
			try {
				Programs.ScrubExportedPatientData();//Required for EHR module d.7.
			}
			catch {
				//Can happen if cancel is clicked in Choose Database window.
			}
			try {
				EndWorkstation();//READS-L5
				Computers.ClearHeartBeat(ODEnvironment.MachineName);
			}
			catch { }
			ODException.SwallowAnyException(Clinics.SaveClinicOfComputerBeforeSessionEnds);//MA-ROUTE-1
			//CRM-1: the CRM stops before the session it uses ends (docs/specs/crm.md, 11.1).
			StopCrm();
			ODException.SwallowAnyException(StopDictation);//SCRIBE-1c
			ODException.SwallowAnyException(EndApiEvents);//API-EVENTS
			//API-0: sign out the user's OpenPMS API session, when one was opened (docs/specs/openpms-api-mode.md, 3.5). Never throws.
			OpenPmsDentalBusiness.Api.ApiConnection.EndSession();
			ODException.SwallowAnyException(EndWorkflow);//API-2 (3.7.1)
			try {
				if(!OpenPmsDentalBusiness.Api.ApiRouting.IsReadOn()) {//READS-MAIN: else the session that ended above was this program's row, and the API drops old ones itself
					List<ActiveInstance> listActiveInstances=ActiveInstances.GetAllOldInstances();
					if(ActiveInstances.GetActiveInstance()!=null) {
						listActiveInstances.Add(ActiveInstances.GetActiveInstance());
					}
					ActiveInstances.DeleteMany(listActiveInstances);
				}
			}
			catch { }
			ODThread.QuitSyncAllOdThreads();
			if(Security.CurUser!=null) {
				try {
					AccessLog.SignInOrOut("User: "+Security.CurUser.UserName+" has logged off.");
					Clinics.LogOff();
				}
				catch(Exception ex) {
					ex.DoNothing();
				}
			}
			//Per https://docs.microsoft.com/en-us/dotnet/api/microsoft.win32.systemevents.sessionswitch?view=netframework-4.7.2 we need to unsubscribe 
			//from the SessionSwitch event "Because this is a static event, you must detach your event handlers when your application is disposed, or 
			//memory leaks will result."
			SystemEvents.SessionSwitch-=new SessionSwitchEventHandler(SystemEvents_SessionSwitch);
			SystemEvents.PowerModeChanged-=Visits_PowerModeChanged;
			//if(PrefC.GetBool(PrefName.DistributorKey)) {//for OD HQ
			//  for(int f=Application.OpenForms.Count-1;f>=0;f--) {
			//    if(Application.OpenForms[f]==this) {// main form
			//      continue;
			//    }
			//    Application.OpenForms[f].Close();
			//  }
			//}
			if(PrefC.AtoZfolderUsed==DataStorageType.SftpAtoZ) {
				OpenPmsDentalStorage.Sftp.Download.CleanupStashes(true);//Cleanup current stash as well as stashes which are no longer in use.
			}
			string tempPath="";
			string[] stringArrayFileNames;
			List <string> listDirectories;
			try {
				tempPath=PrefC.GetTempFolderPath();
				stringArrayFileNames=Directory.GetFiles(tempPath,"*.*",SearchOption.AllDirectories);//All files in the current directory plus all files in all subdirectories.
				listDirectories=new List<string>(Directory.GetDirectories(tempPath,"*",SearchOption.AllDirectories));//All subdirectories.
			}
			catch {
				//We will only reach here if we error out of getting the temp folder path
				//If we can't get the path, then none of the stuff below matters
				Plugins.HookAddCode(null,"FormOpenDental.FormClosing_end");
				return;
			}
			for(int i=0;i<stringArrayFileNames.Length;i++) {
				try {
					//All files related to updates need to stay.  They do not contain PHI information and will not harm anything if left around.
					if(stringArrayFileNames[i].Contains(ProgramNames.UpdateFileCopierExeFileName)) {
						continue;//Skip any files related to updates.
					}
					//When an update is in progress, the binaries will be stored in a subfolder called UpdateFiles within the temp directory.
					if(stringArrayFileNames[i].Contains("UpdateFiles")) {
						continue;//Skip any files related to updates.
					}
					//The UpdateFileCopier will create temporary backups of source and destination setup files so that it can revert if copying fails.
					if(stringArrayFileNames[i].Contains(ProgramNames.UpdateFileCopierTempFolderName)) {
						continue;//Skip any files related to updates.
					}
					File.Delete(stringArrayFileNames[i]);
				}
				catch {
					//Do nothing because the file could have been in use or there were not sufficient permissions.
					//This file will most likely get deleted next time a temp file is created.
				}
			}
			listDirectories.Sort();//We need to sort so that we know for certain which directories are parent directories of other directories.
			for(int i=listDirectories.Count-1;i>=0;i--) {//Easier than recursion.  Since the list is ordered ascending, then going backwards means we delete subdirectories before their parent directories.
				try {
					//When an update is in progress, the binaries will be stored in a subfolder called UpdateFiles within the temp directory.
					if(listDirectories[i].Contains("UpdateFiles")) {
						continue;//Skip any files related to updates.
					}
					//The UpdateFileCopier will create temporary backups of source and destination setup files so that it can revert if copying fails.
					if(listDirectories[i].Contains(ProgramNames.UpdateFileCopierTempFolderName)) {
						continue;//Skip any files related to updates.
					}
					Directory.Delete(listDirectories[i]);
				}
				catch {
					//Do nothing because the folder could have been in use or there were not sufficient permissions.
					//This folder will most likely get deleted next time Open Dental closes.
				}
			}
			Plugins.HookAddCode(null,"FormOpenDental.FormClosing_end");
		}

		private void FormOpenDental_FormClosed(object sender,FormClosedEventArgs e) {
			//S0-F: nothing from here on can cancel the exit or waits for the user, so the process must end. The watchdog ends it if this closing is held
			//up before Windows ends the process (not inside ExitProcess, see ExitWatchdog) and writes down the step it stood at, and an exception in the
			//disposal no longer skips Environment.Exit below.
			ExitWatchdog.Program.Start("FormClosed: closing the browsers of the main window");
			//The browsers (WebView2: the Imaging module's PDF viewer, the eCW panel) close while their windows still exist, as the windows that have one
			//close theirs; Dispose below destroys every window handle first and disposes the controls after.
			ODException.SwallowAnyException(() => DisposeWebViews(this));
			ExitWatchdog.Program.SetStep("FormClosed: disposing the main window");
			//Cleanup all resources related to the program which have their Dispose methods properly defined.
			//This helps ensure that the chart module and its tooth chart wrapper are properly disposed of in particular.
			//This step is necessary so that graphics memory does not fill up.
			try {
				Dispose();
			}
			catch(Exception ex) {
				ODException.SwallowAnyException(() => Logger.WriteException(ex,"Exit"));
			}
			ExitWatchdog.Program.SetStep("FormClosed: Environment.Exit");
			//"=====================================================
			//https://msdn.microsoft.com/en-us/library/system.environment.exit%28v=vs.110%29.aspx
			//Environment.Exit Method:
			//Terminates this process and gives the underlying operating system the specified exit code.
			//For the exitCode parameter, use a non-zero number to indicate an error. In your application, you can define your own error codes in an
			//enumeration, and return the appropriate error code based on the scenario. For example, return a value of 1 to indicate that the required file
			//is not present and a value of 2 to indicate that the file is in the wrong format. For a list of exit codes used by the Windows operating
			//system, see System Error Codes in the Windows documentation.
			//Calling the Exit method differs from using your programming language's return statement in the following ways:
			//*Exit always terminates an application. Using the return statement may terminate an application only if it is used in the application entry
			//	point, such as in the Main method.
			//*Exit terminates an application immediately, even if other threads are running. If the return statement is called in the application entry
			//	point, it causes an application to terminate only after all foreground threads have terminated.
			//*Exit requires the caller to have permission to call unmanaged code. The return statement does not.
			//*If Exit is called from a try or finally block, the code in any catch block does not execute. If the return statement is used, the code in the
			//catch block does execute.
			//====================================================="
			//Call Environment.Exit() to kill all threads which we forgot to close.  Also sends exit code 0 to the command line to indicate success.
			//If a thread needs to be gracefully quit, then it is up to the designing engineer to Join() to that thread before we get to this point.
			//We considered trying to get a list of active threads and logging debug information for those threads, but there is no way
			//to get the list of managed threads from the system.  It is our responsibility to keep track of our own managed threads.  There is a way
			//to get the list of unmanaged system threads for our application using Process.GetCurrentProcess().Threads, but that does not help us enough.
			//See http://stackoverflow.com/questions/466799/how-can-i-enumerate-all-managed-threads-in-c.  To keep track of a managed thread, use ODThread.
			//Environment.Exit requires permission for unmanaged code, which we have explicitly specified in the solution already.
			Environment.Exit(0);//Guaranteed to kill any threads which are still running.
		}

		///<summary>S0-F: disposes every browser control (ODWebView2) inside control, so each closes its browser while the window it shows in still exists.
		///Each is named as the exit watchdog's step, so a browser that holds the closing up is named in the log.</summary>
		private static void DisposeWebViews(Control control) {
			for(int i=control.Controls.Count-1;i>=0;i--) {
				Control controlChild=control.Controls[i];
				if(controlChild is CodeBase.Controls.ODWebView2 odWebView2) {
					ExitWatchdog.Program.SetStep("FormClosed: closing the browser "+odWebView2.Name+" in "+control.Name);
					odWebView2.Dispose();
					continue;
				}
				DisposeWebViews(controlChild);
			}
		}

		
	}
	#endregion
	#region Classes
	public class PopupEvent:IComparable{
		public long PopupNum;
		///<summary>Disable this popup until this time.</summary>
		public DateTime DateTimeDisableUntil;
		///<summary>The last time that this popup popped up.</summary>
		public DateTime DateTimeLastViewed;

		public int CompareTo(object obj) {
			PopupEvent popupEvent=(PopupEvent)obj;
			return DateTimeDisableUntil.CompareTo(popupEvent.DateTimeDisableUntil);
		}

		public override string ToString() {
			return PopupNum.ToString()+", "+DateTimeDisableUntil.ToString();
		}
	}

	///<summary>This is a global class because it must run at the application level in order to catch application level system input events. WM_KEYDOWN (0x0100) message details: https://msdn.microsoft.com/en-us/library/windows/desktop/ms646280(v=vs.85).aspx.  WM_MOUSEMOVE (0x0200) message details: https://msdn.microsoft.com/en-us/library/windows/desktop/ms645616(v=vs.85).aspx. ///</summary>
	public class ODGlobalUserActiveHandler:IMessageFilter {
		///<summary>Compare position of mouse at the time of the message to the previously stored mouse position to correctly identify a mouse movement. In testing, a mouse will sometimes fire a series of multiple MouseMove events with the same position, possibly due to wireless mouse chatter.  Comparing to previous position allows us to only update the last activity timer when the mouse actually changes position.</summary>
		private Point _pointPrevMousePos;
		///<summary>READS-L5: told of each input, after the time of the last activity is set.</summary>
		private readonly Action _actionInput;

		public ODGlobalUserActiveHandler(Action actionInput=null) {
			_actionInput=actionInput;
		}

		///<summary>Returning false guarantees that the message will continue to the next filter control.  Therefore this method inspects the messages, but the messages are not consumed.</summary>
		public bool PreFilterMessage(ref Message m) {
			if(m.Msg==0x0100) {//Any keyboard input (WM_KEYDOWN=0x0100).
				Security.DateTimeLastActivity=DateTime.Now;
				_actionInput?.Invoke();
			}
			else if(m.Msg==0x0200 && _pointPrevMousePos!=Cursor.Position) {//Mouse input (WM_MOUSEMOVE=0x0200) and position changed since last checked.
				_pointPrevMousePos=Cursor.Position;
				Security.DateTimeLastActivity=DateTime.Now;
				_actionInput?.Invoke();
			}
			return false;//Always allow the message to continue to the next filter control
		}
	}

	public class CommandLineArgs {
		///<summary>Command line arguments passed in when program starts.</summary>
		public string[] ArrayCommandLineArgs;
		public string AptNum;
		public string ChartNumber;
		public string ClinicNum;
		public string DatabaseName;
		///<summary>Not in manual</summary>
		public string DomainUser;
		public string UseDynamicMode;
		public string EcwConfigPath;
		public string JSESSIONID;
		public string JSESSIONIDSSO;
		///<summary>Not in manual</summary>
		public string LBSESSIONID;
		public string IsSilentUpdate;
		public string Module;
		public string MySqlUser;
		public string MySqlPassHash;
		public string MySqlPassObfuscated;
		public string MySqlPassword;
		public string OdPassword;
		public string OdPassObfuscated;
		public string PassHash;
		public string PatNum;
		public string ServerName;
		public string Show;
		public string SSN;
		public string UserId;
		public string UserName;
		public string WebServiceUri;
		public string WebServiceIsEcw;

		public CommandLineArgs(string[] arrayCommandLineArgs) {
			FillArguments(arrayCommandLineArgs);
		}

		///<summary>Fill method for getting the arguments from the command line for dynamic mode.</summary>
		public void FillArguments(string[] arrayCommandLineArgs) {
			ArrayCommandLineArgs=arrayCommandLineArgs;
			if(arrayCommandLineArgs==null || arrayCommandLineArgs.Length==0) {
				return;
			}
			AptNum=GetArgFromCommandLineArgs("AptNum=",arrayCommandLineArgs);
			ChartNumber=GetArgFromCommandLineArgs("ChartNumber=",arrayCommandLineArgs);
			ClinicNum=GetArgFromCommandLineArgs("ClinicNum=",arrayCommandLineArgs);
			DatabaseName=GetArgFromCommandLineArgs("DatabaseName=",arrayCommandLineArgs);
			DomainUser=GetArgFromCommandLineArgs("DomainUser=",arrayCommandLineArgs);
			string dynamicModeValue=GetArgFromCommandLineArgs("DynamicMode=",arrayCommandLineArgs);
			if(!dynamicModeValue.IsNullOrEmpty()) {
				UseDynamicMode=dynamicModeValue.ToLower();
			}
			EcwConfigPath=GetArgFromCommandLineArgs("EcwConfigPath=",arrayCommandLineArgs);
			JSESSIONID=GetArgFromCommandLineArgs("JSESSIONID=",arrayCommandLineArgs);
			JSESSIONIDSSO=GetArgFromCommandLineArgs("JSESSIONIDSSO=",arrayCommandLineArgs);
			LBSESSIONID=GetArgFromCommandLineArgs("LBSESSIONID=",arrayCommandLineArgs);
			string isSilentUpdateValue=GetArgFromCommandLineArgs("IsSilentUpdate=",arrayCommandLineArgs);
			if(!isSilentUpdateValue.IsNullOrEmpty()) {
				IsSilentUpdate=isSilentUpdateValue.ToLower();
			}
			string moduleValue=GetArgFromCommandLineArgs("module=",arrayCommandLineArgs);
			if(!moduleValue.IsNullOrEmpty()) {
				Module=moduleValue.ToLower();
			}
			MySqlUser=GetArgFromCommandLineArgs("MySqlUser=",arrayCommandLineArgs);
			MySqlPassHash=GetArgFromCommandLineArgs("MySqlPassHash=",arrayCommandLineArgs);
			MySqlPassObfuscated=GetArgFromCommandLineArgs("MySqlPassObfuscated=",arrayCommandLineArgs);
			MySqlPassword=GetArgFromCommandLineArgs("MySqlPassword=",arrayCommandLineArgs);
			OdPassword=GetArgFromCommandLineArgs("OdPassword=",arrayCommandLineArgs);
			OdPassObfuscated=GetArgFromCommandLineArgs("OdPassObfuscated=",arrayCommandLineArgs);
			PassHash=GetArgFromCommandLineArgs("PassHash=",arrayCommandLineArgs);
			PatNum=GetArgFromCommandLineArgs("PatNum=",arrayCommandLineArgs);
			ServerName=GetArgFromCommandLineArgs("ServerName=",arrayCommandLineArgs);
			string showValue=GetArgFromCommandLineArgs("show=",arrayCommandLineArgs);
			if(!showValue.IsNullOrEmpty()) {
				Show=showValue.ToLower();
			}
			SSN=GetArgFromCommandLineArgs("SSN=",arrayCommandLineArgs);
			UserId=GetArgFromCommandLineArgs("UserId=",arrayCommandLineArgs);
			UserName=GetArgFromCommandLineArgs("UserName=",arrayCommandLineArgs);
			WebServiceUri=GetArgFromCommandLineArgs("WebServiceUri=",arrayCommandLineArgs);
			string isECWValue=GetArgFromCommandLineArgs("WebServiceIsEcw=",arrayCommandLineArgs);
			if(!isECWValue.IsNullOrEmpty()) {
				WebServiceIsEcw=isECWValue.ToLower();
			}
		}

		///<summary>Returns the value without double quotes if the argument being searched for is found within the array of command line arguments. Returns null if not found.</summary>
		private string GetArgFromCommandLineArgs(string argSearch,string[] arrayCommandLineArgs) {
			argSearch=argSearch.ToLower();
			string match=arrayCommandLineArgs.FirstOrDefault(x => x.ToLower().StartsWith(argSearch) && x.Length>argSearch.Length);
			if(match==null) {
				return match;
			}
			return match.Substring(argSearch.Length).Trim('"');
		}

		///<summary>Returns a single string of all the retrieved command line arguments. Returns an empty string if no arguments are present.</summary>
		public string GetCommandLineArgs() {
			if(ArrayCommandLineArgs.Length==0) {
				return "";
			}
			string arguments="";
			if(AptNum!=null) {
				arguments+="AptNum=\""+AptNum+"\" ";
			}
			if(ChartNumber!=null) {
				arguments+="ChartNumber=\""+ChartNumber+"\" ";
			}
			if(ClinicNum!=null) {
				arguments+="ClinicNum=\""+ClinicNum+"\" ";
			}
			if(EcwConfigPath!=null) {
				arguments+="EcwConfigPath=\""+EcwConfigPath+"\" ";
			}
			if(DatabaseName!=null) {
				arguments+="DatabaseName=\""+DatabaseName+"\" ";
			}
			if(DomainUser!=null) {
				arguments+="DomainUser=\""+DomainUser+"\" ";
			}
			if(UseDynamicMode!=null) {
				arguments+="DynamicMode=\""+UseDynamicMode.Contains("true")+"\" ";
			}
			if(JSESSIONID!=null) {
				arguments+="JSESSIONID=\""+JSESSIONID+"\" ";
			}
			if(JSESSIONIDSSO!=null) {
				arguments+="JSESSIONIDSSO=\""+JSESSIONIDSSO+"\" ";
			}
			if(LBSESSIONID!=null) {
				arguments+="LBSESSIONID=\""+LBSESSIONID+"\" ";
			}
			if(IsSilentUpdate!=null) {
				arguments+="IsSilentUpdate=\""+IsSilentUpdate+"\" ";
			}
			if(Module!=null) { 
				arguments+="Module=\""+Module+"\" ";
			}			
			if(MySqlUser!=null) {
				arguments+="MySqlUser=\""+MySqlUser+"\" ";
			}
			if(MySqlPassHash!=null) {
				arguments+="MySqlPassHash=\""+MySqlPassHash+"\" ";
			}
			if(MySqlPassword!=null) {
				arguments+="MySqlPassword=\""+MySqlPassword+"\" ";
			}
			if(MySqlPassObfuscated!=null) {
				arguments+="MySqlPassObfuscated=\""+MySqlPassObfuscated+"\" ";
			}
			if(OdPassword!=null) {
				arguments+="OdPassword=\""+OdPassword+"\" ";
			}
			if(OdPassObfuscated!=null) {
				arguments+="OdPassObfuscated=\""+OdPassObfuscated+"\" ";
			}
			if(PassHash!=null) {
				arguments+="PassHash=\""+PassHash+"\" ";
			}
			if(PatNum!=null) {
				arguments+="PatNum=\""+PatNum+"\" ";
			}
			if(ServerName!=null) {
				arguments+="ServerName=\""+ServerName+"\" ";
			}
			if(Show!=null) {
				arguments+="Show=\""+Show+"\" ";
			}
			if(SSN!=null) {
				arguments+="SSN=\""+SSN+"\" ";
			}
			if(UserId!=null) {
				arguments+="UserId=\""+UserId+"\" ";
			}
			if(UserName!=null) {
				arguments+="UserName=\""+UserName+"\" ";
			}
			if(WebServiceUri!=null) {
				arguments+="WebServiceUri=\""+WebServiceUri+"\" ";
			}
			if(WebServiceIsEcw!=null) {
				arguments+="WebServiceIsEcw=\""+WebServiceIsEcw+"\" ";
			}
			return arguments;
		}
	}
	#endregion Classes
}
