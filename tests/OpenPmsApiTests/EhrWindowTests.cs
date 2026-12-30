// READS-EHR (docs/port-notes/READS-EHR.md): the EHR windows that say what the OpenPMS API doesn't have, and ask nothing. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Windows.Forms;
using BPROCTests;
using GroupNoteTests;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using static OpenPmsApi.Tests.ListWindowRig;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class EhrWindowTests {
		private static readonly string _dbName=ScratchDb.NewName();
		private static string? _skipReason;
		private static string _folderTemp="";

		private sealed class Rig:ListWindowRig {
			public Rig(bool isApi):base(_dbName,ApiArea.Clinical,isApi) {
			}
		}

		[ClassInitialize]
		public static void ClassInitialize(TestContext testContext) {
			_skipReason=ScratchDb.GetSkipReason();
			if(_skipReason!=null) {
				return;
			}
			if(!Prefs.DictIsNull()) {
				Prefs.ClearCache();//the tests without a database may have filled it with a few values
			}
			_folderTemp=Directory.CreateTempSubdirectory("OpmsEhrWindows").FullName;
			LocalWindowSizes.PathOverride=Path.Combine(_folderTemp,"WindowSizes.txt");//not this computer's own
			ScratchDb.Create(_dbName);
			Cache.Refresh(InvalidType.AllLocal);
		}

		[ClassCleanup]
		public static void ClassCleanup() {
			if(_skipReason==null) {
				ScratchDb.Drop(_dbName);
				LocalWindowSizes.PathOverride=null;
				Directory.Delete(_folderTemp,recursive:true);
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

		private static string Describe(Form form) {
			return Get<Control>(form,"labelProgress").Text+"|"+Get<Control>(form,"butRefresh").Enabled+"|"+Get<Control>(form,"comboProv").Enabled+"|"+Get<Control>(form,"butPrint").Enabled+"|"
				+Get<Control>(form,"butClose").Enabled+"|"+Get<GridOD>(form,"gridMain").ListGridRows.Count;
		}

		private static T Get<T>(Form form,string name) where T:class {
			return WindowRig.Get<T>(form,name);
		}

		private static string Open(bool isApi) {
			using Rig rig=new Rig(isApi);
			string described="";
			List<string> listMessages=WindowRig.Run(() => {
				using FormEhrMeasureCalc form=new FormEhrMeasureCalc { StartPosition=FormStartPosition.Manual,Location=new System.Drawing.Point(-20000,-20000),ShowInTaskbar=false };
				form.Show();
				described=Describe(form);
			});
			Assert.AreEqual("",string.Join(" | ",listMessages));
			if(isApi) {
				Assert.AreEqual("",rig.TakeAsked());
			}
			return described;
		}

		///<summary>With its table of providers taken away, so that a question for them would fail.</summary>
		[TestMethod]
		public void MeasureCalc_ThroughTheApi_SaysThatItIsNotThere_AndAsksNothing() {
			StringAssert.StartsWith(Open(isApi:false),"No provider is marked for EHR reporting.");
			DataCore.NonQ("RENAME TABLE ehrprovkey TO ehrprovkey_away");
			try {
				Assert.AreEqual("The calculation of the measures isn't available through the OpenPMS API yet.|False|False|False|True|0",Open(isApi:true));
				Assert.AreEqual("0",DataCore.GetScalar("SELECT COUNT(*) FROM information_schema.tables WHERE table_schema='"+_dbName+"' AND table_name LIKE 'tempehrmeasure%'"));
			}
			finally {
				DataCore.NonQ("RENAME TABLE ehrprovkey_away TO ehrprovkey");
			}
		}
	}
}
