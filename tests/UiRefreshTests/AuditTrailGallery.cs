// The gallery of SECLOGHASH (docs/specs/remove-security-log-hash.md, docs/port-notes/SECLOGHASH.md): the Audit Trail (FormAudit) with synthetic
// entries, before (an entry without a matching securityloghash row in red, as the window drew it) and after (every entry in the grid's default
// colour), at 100% and 150%. FitGallery runs no Load and has no database, so the grid is filled here, only when the gallery's variable asks for
// it: FormAudit's other pictures stay as they are. Nothing is shown; no database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;

namespace UiRefreshTests {
	///<summary>The gallery's preparation of FormAudit (FitGallery, after its sample content).</summary>
	public static class AuditTrailGallery {
		///<summary>"before" or "after": FormAudit's grid is filled with the synthetic entries, coloured as before or after SECLOGHASH. Unset: the
		///window is drawn as FitGallery draws it otherwise (an empty grid).</summary>
		public const string VARIABLE_ENTRIES="OPMS_UI_AUDIT_GALLERY_ENTRIES";
		public const string WINDOW="OpenPmsDental.FormAudit";

		///<summary>One synthetic entry, and whether it had a matching securityloghash row (the window drew it black) or not (red).</summary>
		private class SampleEntry {
			public SecurityLog SecurityLog;
			public string UserName;
			public bool HadMatchingHash;
		}

		private static List<SampleEntry> GetSampleEntries() {
			List<SampleEntry> listEntries=new List<SampleEntry>();
			void Add(int minutes,EnumPermType permType,string patient,string userName,string compName,string logText,LogSources logSource,bool hadMatchingHash) {
				listEntries.Add(new SampleEntry {
					SecurityLog=new SecurityLog {
						SecurityLogNum=listEntries.Count+1,
						PermType=permType,
						LogDateTime=new DateTime(2026,11,20,8,0,0).AddMinutes(minutes),
						LogText=logText,
						PatientName=patient,
						CompName=compName,
						LogSource=logSource,
						DateTPrevious=DateTime.MinValue,
					},
					UserName=userName,
					HadMatchingHash=hadMatchingHash,
				});
			}
			//Written by the program before this version (a matching hash row), by the OpenPMS API or after this version (none), and one changed
			//outside the program (a hash row that no longer matches): the before pictures show the last two kinds in red.
			Add(2,EnumPermType.UserLogOnOff,"","synthfront","WORKSTATION1","User: synthfront has logged on.",LogSources.None,true);
			Add(5,EnumPermType.FamilyModule,"12-Synthetic, Pat","synthfront","WORKSTATION1","",LogSources.None,true);
			Add(9,EnumPermType.PatientEdit,"12-Synthetic, Pat","synthfront","WORKSTATION1","Patient preferred name changed from '' to 'Pat'.",LogSources.None,true);
			Add(14,EnumPermType.AppointmentCreate,"12-Synthetic, Pat","synthfront","WORKSTATION1","Appointment created for 11/24/2026 10:00 AM.",LogSources.None,false);
			Add(21,EnumPermType.ChartModule,"14-Example, Sam","synthdoc","OPERATORY2","",LogSources.None,false);
			Add(26,EnumPermType.ProcComplEdit,"14-Example, Sam","synthdoc","OPERATORY2","D1110 completed, fee 95.00.",LogSources.None,false);
			Add(33,EnumPermType.PatientEdit,"15-Sample, Lee","synthfront","WORKSTATION1","Patient clinic changed from 'NORTH' to 'SOUTH'.",LogSources.None,true);
			Add(40,EnumPermType.Setup,"","synthadmin","SERVER1","Setup changed: practice title.",LogSources.None,false);
			Add(47,EnumPermType.UserQuery,"","synthadmin","SERVER1","SELECT PatNum,LName,FName FROM patient WHERE PatStatus=0 ORDER BY LName",LogSources.None,false);
			Add(52,EnumPermType.UserLogOnOff,"","synthfront","WORKSTATION1","User: synthfront has logged off.",LogSources.None,false);
			return listEntries;
		}

		public static void Prepare(Control root,string window) {
			string mode=Environment.GetEnvironmentVariable(VARIABLE_ENTRIES);
			if(window!=WINDOW || (mode!="before" && mode!="after")) {
				return;
			}
			GridOD grid=FinalSweep.Walk(root).OfType<GridOD>().FirstOrDefault(x => x.Name=="grid");
			if(grid==null) {
				throw new InvalidOperationException(WINDOW+" has no grid named grid.");
			}
			grid.BeginUpdate();
			grid.Columns.Clear();
			foreach(GridColumn gridColumn in AuditTrailGrid.GetColumns("TableAudit")) {
				grid.Columns.Add(gridColumn);
			}
			grid.ListGridRows.Clear();
			foreach(SampleEntry sampleEntry in GetSampleEntries()) {
				GridRow row=AuditTrailGrid.MakeRow(AuditTrails.FromLog(sampleEntry.SecurityLog),sampleEntry.UserName);
				if(mode=="before" && !sampleEntry.HadMatchingHash) {
					row.ColorText=Color.Red;//as FormAudit.FillGrid drew an entry whose hash did not match, before SECLOGHASH
				}
				grid.ListGridRows.Add(row);
			}
			grid.EndUpdate();
		}
	}

	[TestClass]
	public class AuditTrailGalleryTests {
		///<summary>Opt-in: OPMS_UI_AUDIT_GALLERY names the folder of the SECLOGHASH pictures. Draws FormAudit with the synthetic entries through
		///FitGallery in the program's font, before and after, at 100% and 150%, into before\windows-100, before\windows-150, after\windows-100 and
		///after\windows-150 (New-UiGallery.ps1's -Before and -After).</summary>
		[TestMethod]
		public void Gallery_SecLogHash_BeforeAndAfter() {
			string folder=Environment.GetEnvironmentVariable("OPMS_UI_AUDIT_GALLERY");
			if(string.IsNullOrEmpty(folder)) {
				Assert.Inconclusive("Opt-in: OPMS_UI_AUDIT_GALLERY names the folder for the SECLOGHASH gallery pictures.");
			}
			string[] arrayVariables=new string[] { FitGallery.VARIABLE_FOLDER,FitGallery.VARIABLE_WINDOWS,FitGallery.VARIABLE_FONT,FitGallery.VARIABLE_SCALE,
				AuditTrailGallery.VARIABLE_ENTRIES };
			Dictionary<string,string> dictBefore=arrayVariables.ToDictionary(x => x,x => Environment.GetEnvironmentVariable(x));
			try {
				foreach(string mode in new[] { "before","after" }) {
					foreach(string scale in new[] { "1","1.5" }) {
						string folderSet=Path.Combine(folder,mode,scale=="1" ? "windows-100" : "windows-150");
						Directory.CreateDirectory(folderSet);
						Environment.SetEnvironmentVariable(FitGallery.VARIABLE_FOLDER,folderSet);
						Environment.SetEnvironmentVariable(FitGallery.VARIABLE_WINDOWS,AuditTrailGallery.WINDOW);
						Environment.SetEnvironmentVariable(FitGallery.VARIABLE_FONT,"program");
						Environment.SetEnvironmentVariable(FitGallery.VARIABLE_SCALE,scale=="1" ? null : scale);
						Environment.SetEnvironmentVariable(AuditTrailGallery.VARIABLE_ENTRIES,mode);
						new FitGallery().Gallery_SliceWindows_InTheNewFont();
						string[] arrayFailed=File.ReadAllLines(Path.Combine(folderSet,"gallery-failed.txt"));
						Assert.AreEqual(0,arrayFailed.Length,folderSet+": "+string.Join("; ",arrayFailed));
					}
				}
			}
			finally {
				foreach(KeyValuePair<string,string> pair in dictBefore) {
					Environment.SetEnvironmentVariable(pair.Key,pair.Value);
				}
			}
		}
	}
}
