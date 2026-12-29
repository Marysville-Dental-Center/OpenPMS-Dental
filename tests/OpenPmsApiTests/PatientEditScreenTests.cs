// READS-EDITPAT (docs/specs/api-reads.md, section 15; docs/port-notes/READS-EDITPAT.md): Edit Patient and the referral windows it opens, with a scratch database and the stand-in of the API. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using BPROCTests;
using CodeBase;
using DataConnectionBase;
using GroupNoteTests;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class PatientEditScreenTests {
		private static readonly string _dbName=ScratchDb.NewName();
		private static string? _skipReason;
		private static FamilyDb _familyDb=null!;

		[ClassInitialize]
		public static void ClassInitialize(TestContext testContext) {
			_skipReason=ScratchDb.GetSkipReason();
			if(_skipReason!=null) {
				return;
			}
			if(!Prefs.DictIsNull()) {
				Prefs.ClearCache();//the tests without a database may have filled it with a few values
			}
			ScratchDb.Create(_dbName);
			Cache.Refresh(InvalidType.AllLocal);
			_familyDb=FamilyDb.Fill();
		}

		[ClassCleanup]
		public static void ClassCleanup() {
			if(_skipReason==null) {
				ScratchDb.Drop(_dbName);
			}
			Prefs.ClearCache();//the other tests of this assembly have no database
			Security.CurUser=null;
		}

		[TestInitialize]
		public void TestInitialize() {
			if(_skipReason!=null) {
				Assert.Inconclusive(_skipReason);
			}
		}

		///<summary>What this thread asks the database.</summary>
		private static List<string> GetCommands(Action action) {
			List<string> listCommands=new List<string>();
			QueryMonitor queryMonitor=new QueryMonitor { IsMonitoring=true };
			queryMonitor.Fired+=e => {
				if(e.Tag is DbQueryObj dbQueryObj) {
					lock(listCommands) {
						listCommands.Add(dbQueryObj.Command);
					}
				}
			};
			QueryMonitor.Monitor=queryMonitor;
			try {
				action();
			}
			finally {
				QueryMonitor.Monitor=null;
			}
			return listCommands;
		}

		[TestMethod]
		[Timeout(240000)]
		public void Measure() {
			WindowRig.Run(() => {
				ScratchDb.Connect(_dbName);
				Security.CurUser=Userods.GetFirstOrDefault(x => !x.IsHidden);
				RefAttach refAttach=RefAttaches.Refresh(_familyDb.Anna.PatNum)[0];
				void Report(string what,Action actionOpen) {
					actionOpen();//what is read once per start is read
					List<string> listCommands=GetCommands(actionOpen);
					Console.WriteLine("=== "+what+": "+listCommands.Count);
					listCommands.ForEach(x => Console.WriteLine("  "+(x.Length>170 ? x.Substring(0,170) : x).Replace("\r"," ").Replace("\n"," ")));
				}
				Report("Edit Patient",() => {
					Family family=Patients.GetFamily(_familyDb.Anna.PatNum);
					using FormPatientEdit formPatientEdit=new FormPatientEdit { Patient=family.GetPatient(_familyDb.Anna.PatNum),Family=family,StartPosition=FormStartPosition.Manual,Location=new Point(-6000,0),ShowInTaskbar=false };
					formPatientEdit.Show();
					formPatientEdit.DialogResult=DialogResult.OK;
				});
				Report("The patient's referrals",() => WpfGalleryKit.RaiseLoad(new FrmReferralsPatient { PatNum=_familyDb.Anna.PatNum }));
				Report("Edit Referral Attachment",() => WpfGalleryKit.RaiseLoad(new FrmRefAttachEdit { RefAttachCur=refAttach.Copy() }));
				Report("Edit Referral",() => WpfGalleryKit.RaiseLoad(new FrmReferralEdit(Referrals.GetReferral(refAttach.ReferralNum))));
				Report("Edit Referral, a new one of a patient",() => WpfGalleryKit.RaiseLoad(new FrmReferralEdit(new Referral { PatNum=_familyDb.Olga.PatNum }) { IsNew=true }));
				FrmReferralSelect frmReferralSelect=new FrmReferralSelect();
				Report("Select Referral",() => WpfGalleryKit.RaiseLoad(new FrmReferralSelect()));
				WpfGalleryKit.RaiseLoad(frmReferralSelect);
				Report("Select Referral, a letter typed",() => ((WpfControls.UI.TextBox)frmReferralSelect.FindName("textSearch")).Text+="r");
			});
		}
	}
}
