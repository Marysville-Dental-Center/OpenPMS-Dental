using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Windows.Forms;
using CodeBase;
using DataConnectionBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;

namespace OpenPmsDental{
	///<summary>Form can be found at Help Tab->About</summary>
	public partial class FormAbout : FormODBase{

		///<summary></summary>
		public FormAbout(){
			InitializeComponent();
			InitializeLayoutManager();
			Lan.F(this);
		}

		private void FormAbout_Load(object sender, System.EventArgs e) {
			//Fork identity (decoupling Phase 4). The product name and the attribution are not translated: they are a name and a legal notice.
			//The Open Dental and reseller logos are no longer shown; this program is not Open Dental's product. Its own logo (branding/logo-256.png)
			//sits at the upper right, in the space beside the version and above the connection box.
			pictureLogo.Image=BrandAssets.GetLogo();
			labelProductName.Text=AboutBoxInfo.ProductName;
			labelAttribution.Text=AboutBoxInfo.Attribution;
			Assembly assemblyProgram=typeof(FormAbout).Assembly;
			labelVersion.Text=Lan.g(this,"Version:")+" "+AboutBoxInfo.GetReleaseVersion(assemblyProgram);
			UpdateHistory updateHistory=AboutBoxInfo.GetUpdateHistory(assemblyProgram);
			if(updateHistory!=null) {
				labelVersion.Text+="  "+Lan.g(this,"Since:")+" "+updateHistory.DateTimeUpdated.ToShortDateString();
			}
			//The program's own copyright line. Open Dental's copyright is credited once, in labelAttribution (owner, 2026-11-26: Open Dental is
			//named only where its licence needs it). Never built from the SoftwareName preference, which an office may change.
			labelCopyright.Text=AboutBoxInfo.GetCopyright(DateTime.Now);
			labelMySQLCopyright.Text=Lan.g(this,"MySQL - Copyright 1995-")+DateTime.Now.ToString("yyyy")+Lan.g(this,", www.mysql.com");
			labelMariaDBCopyright.Text=Lan.g(this,"MariaDB - Copyright 2009-")+DateTime.Now.ToString("yyyy")+Lan.g(this,", www.mariadb.com");
			//Database Server----------------------------------------------------------		
			List<string> listServiceInfo=Computers.GetServiceInfo();
			labelName.Text+=listServiceInfo[2].ToString();//MiscData.GetODServer();//server name
			labelService.Text+=listServiceInfo[0].ToString();//service name
			labelService.Visible=listServiceInfo[0]!="";//READS-SETUP: the OpenPMS API does not tell it
			labelMySqlVersion.Text+=listServiceInfo[3].ToString();//service version
			labelServComment.Text+=listServiceInfo[1].ToString();//service comment
			labelMachineName.Text+=Environment.MachineName.ToUpper();//current client or remote application machine name
			labelDatabase.Text+=listServiceInfo[4].ToString();//database name
			//API-0b (docs/specs/openpms-api-mode.md, section 3.9): what the OpenPMS API serves, read-only, when it is configured and this sign-in's
			//session is open (the capabilities read when it opened; nothing is sent from here).
			ShowApiSummary(ApiAboutSummary.GetLinesForThisSession());
			Plugins.HookAddCode(this,"FormAbout.Load_end");
		}

		///<summary>API-0b: the OpenPMS API's summary (ApiAboutSummary) in a box of its own under the connection box, laid out as that box is (a line
		///every 22 pixels); the window grows by it at the bottom and the lines below move down with it. Nothing for no lines.</summary>
		public void ShowApiSummary(List<string> listLines) {
			if(listLines==null || listLines.Count==0) {
				return;
			}
			UI.GroupBox groupApi=new UI.GroupBox();
			groupApi.Name="groupApi";
			groupApi.Text=ApiAboutSummary.Title;
			for(int i=0;i<listLines.Count;i++) {
				Label label=new Label();
				label.Name="labelApi"+i;
				label.Text=listLines[i];
				label.TextAlign=System.Drawing.ContentAlignment.MiddleLeft;
				label.AutoEllipsis=true;
				label.Bounds=new System.Drawing.Rectangle(LayoutManager.Scale(8),LayoutManager.Scale(23+22*i),groupBox3.Width-LayoutManager.Scale(16),
					LayoutManager.Scale(20));
				groupApi.Controls.Add(label);
			}
			int height=LayoutManager.Scale(23+22*(listLines.Count-1)+20+8);
			groupApi.Bounds=new System.Drawing.Rectangle(groupBox3.Left,groupBox3.Bottom+LayoutManager.Scale(8),groupBox3.Width,height);
			LayoutManager.Add(groupApi,this);
			Height+=height+LayoutManager.Scale(8);//The controls under the connection box are anchored to the bottom: they move down by as much.
		}

		private void butDiagnostics_Click(object sender,EventArgs e) {
			//25.4: more details (date and time, hardware). Gathered on this computer and from this office's database server only (LocalDiagnostics).
			string diagnostics=LocalDiagnostics.GetDiagnostics(FormOpenDental.PatNumCur);
			using MsgBoxCopyPaste msgBoxCopyPaste=new MsgBoxCopyPaste(diagnostics);
			msgBoxCopyPaste.Text=Lans.g(this,"Diagnostics");
			msgBoxCopyPaste.ShowDialog();
		}

		private void butLicense_Click(object sender,EventArgs e) {
			using FormLicense formLicense=new FormLicense();
			formLicense.ShowDialog();
		}

	}

	///<summary>The fork identity the About box shows: product name, attribution to Open Dental, and release version. Kept apart from the form
	///so it can be tested without a database or a window (except the methods that say they read the preferences or the database).</summary>
	public static class AboutBoxInfo {
		///<summary>The product name. The assemblies carry its code name, OpenPmsDental. The MainWindowTitle and SoftwareName preferences keep
		///their stored values; GetDisplayName shows this name in place of Open Dental's defaults.</summary>
		public const string ProductName=CodeBase.VendorDirect.ProductIdentity.ProductName;
		///<summary>The values of the MainWindowTitle and SoftwareName preferences that are shown as ProductName: Open Dental's defaults ("Open
		///Dental", "Open Dental Software"; an adopted database keeps them) and the two values the Benco branding switch, since removed from
		///FrmBencoSetup, wrote. The preference rows are never changed (adoption may change no other row, AdoptionRowCheck).</summary>
		private static readonly string[] _arrayDefaultProductNames=new string[] {
			"Open Dental",
			"Open Dental Software",
			"Benco Practice Management powered by Open Dental",
			"Benco Practice Management",
		};
		///<summary>The attribution to Open Dental that the GPL needs, also at the top of NOTICE (which the setup's information page shows). The only
		///place the About box names Open Dental. Never translated or shortened.</summary>
		public const string Attribution="Open PMS - Dental is a fork of Open Dental (c) Open Dental Software, Inc. and contributors, licensed under "
			+"the GNU GPL v2. It is not affiliated with or endorsed by Open Dental Software, Inc.";

		///<summary>The year the program's own copyright starts: the fork's first release.</summary>
		public const int CopyrightYearFirst=2026;

		///<summary>The program's own copyright line (owner, 2026-11-29: About mentions Open PMS's copyright), the same holder as the setup's
		///AppCopyright: "Copyright (C) 2026 Open PMS - Dental contributors", with a range from 2027 on. A legal notice, so never translated.</summary>
		public static string GetCopyright(DateTime dateTimeNow) {
			string years=dateTimeNow.Year>CopyrightYearFirst
				? CopyrightYearFirst.ToString(CultureInfo.InvariantCulture)+"-"+dateTimeNow.Year.ToString(CultureInfo.InvariantCulture)
				: CopyrightYearFirst.ToString(CultureInfo.InvariantCulture);
			return "Copyright (C) "+years+" Open PMS - Dental contributors";
		}

		///<summary>The release version of the program: the assembly's AssemblyInformationalVersion when it is set, otherwise its assembly version.
		///Returns "0.0" if neither is available.</summary>
		public static string GetReleaseVersion(Assembly assembly) {
			if(assembly==null) {
				return "0.0";
			}
			AssemblyInformationalVersionAttribute attribute=null;
			try {
				attribute=(AssemblyInformationalVersionAttribute)System.Attribute.GetCustomAttribute(assembly,typeof(AssemblyInformationalVersionAttribute));
			}
			catch(Exception) {
				//Fall back to the assembly version.
			}
			if(attribute!=null && !string.IsNullOrWhiteSpace(attribute.InformationalVersion)) {
				return attribute.InformationalVersion.Trim();
			}
			return GetAssemblyVersion(assembly);
		}

		///<summary>The assembly version, for example "24.3.63.0", or "0.0" if it can't be read.</summary>
		public static string GetAssemblyVersion(Assembly assembly) {
			System.Version version=assembly?.GetName().Version;
			return (version==null) ? "0.0" : version.ToString();
		}

		///<summary>The program versions an updatehistory row can be stored under for this build, in the order they are looked up: the release
		///version (PrefL writes it when the update server publishes a release), then the compatibility version, the assembly version (the legacy
		///conversion chain and the development database tool write it). Without duplicates.</summary>
		public static List<string> GetUpdateHistoryVersions(Assembly assembly) {
			List<string> listVersions=new List<string>();
			listVersions.Add(GetReleaseVersion(assembly));
			string versionAssembly=GetAssemblyVersion(assembly);
			if(!listVersions.Contains(versionAssembly)) {
				listVersions.Add(versionAssembly);
			}
			return listVersions;
		}

		///<summary>The updatehistory row that says since when this build's version is installed, or null if there is none (see
		///GetUpdateHistoryVersions).</summary>
		public static UpdateHistory GetUpdateHistory(Assembly assembly) {
			List<string> listVersions=GetUpdateHistoryVersions(assembly);
			List<UpdateHistory> listUpdateHistories=UpdateHistories.GetAllNow();
			for(int i=0;i<listVersions.Count;i++) {
				UpdateHistory updateHistory=listUpdateHistories.OrderBy(x => x.UpdateHistoryNum).FirstOrDefault(x => string.Equals(x.ProgramVersion,listVersions[i],StringComparison.OrdinalIgnoreCase));
				if(updateHistory!=null) {
					return updateHistory;
				}
			}
			return null;
		}

		///<summary>True if the value is one of the stored defaults that are shown as the product name (Open Dental's defaults of MainWindowTitle
		///and SoftwareName, and the removed Benco branding values). Ignores case and surrounding spaces.</summary>
		public static bool IsDefaultProductName(string prefValue) {
			if(prefValue==null) {
				return false;
			}
			string trimmed=prefValue.Trim();
			return _arrayDefaultProductNames.Any(x => string.Equals(x,trimmed,StringComparison.OrdinalIgnoreCase));
		}

		///<summary>The name to show for a stored MainWindowTitle or SoftwareName value (decision D2): ProductName in place of a default
		///(IsDefaultProductName), otherwise the value as stored, so an office's own title is kept. Never changes the preference. Null gives "".</summary>
		public static string GetDisplayName(string prefValue) {
			if(IsDefaultProductName(prefValue)) {
				return ProductName;
			}
			return prefValue??"";
		}

		///<summary>The main window title to show: the MainWindowTitle preference through GetDisplayName. Reads the preference cache.</summary>
		public static string GetMainWindowTitle() {
			return GetDisplayName(PrefC.GetString(PrefName.MainWindowTitle));
		}

		///<summary>The program name to show in messages: the SoftwareName preference through GetDisplayName. Reads the preference cache.</summary>
		public static string GetSoftwareName() {
			return GetDisplayName(PrefC.GetString(PrefName.SoftwareName));
		}
	}
}
