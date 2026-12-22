// The model of a mouth the other tests use advances as the program's own Perio Chart grid does (ContrPerio), in both advance sequences, every row, with and
// without skipped teeth. What it proves for the model it proves for the exams in PerioLossTests.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Speech.Readers;

namespace SpeechReaderTests {
	[TestClass]
	public class GridPathTests {
		private static readonly PerioSequenceType[] _arrayRows={ PerioSequenceType.Probing,PerioSequenceType.GingMargin,PerioSequenceType.Furcation,
			PerioSequenceType.MGJ,PerioSequenceType.Mobility };

		private static ContrPerio? _contrPerio;

		[ClassInitialize]
		public static void Initialize(TestContext testContext) {
			//The grid shows tooth numbers in the practice's numbering and the name of its recession row by preference.
			Prefs.FillCacheFromTable(OpenPmsDentalBusiness.Crud.PrefCrud.ListToTable(new[] { PrefName.UseInternationalToothNumbers }
				.Select(x => new Pref { PrefNum=1,PrefName=x.ToString(),ValueString="0" }).ToList()));
			_contrPerio=GridPath.CreateGrid();
		}

		[ClassCleanup]
		public static void Cleanup() {
			_contrPerio?.Dispose();
		}

		[TestMethod]
		[DataRow(false,"")]
		[DataRow(false,"1,16,17,32")]
		[DataRow(false,"3,14,15,16,19,30")]
		[DataRow(false,"17,18")]
		[DataRow(true,"")]
		[DataRow(true,"1,16,17,32")]
		[DataRow(true,"3,14,15,16,19,30")]
		[DataRow(true,"17,18")]
		public void TheModelAdvancesAsTheGrid(bool isFacialsFirst,string skipped) {
			int[] arraySkipped=skipped=="" ? new int[0] : skipped.Split(',').Select(int.Parse).ToArray();
			Mouth mouth=new Mouth(isFacialsFirst,arraySkipped);
			GridPath gridPath=new GridPath(_contrPerio!,isFacialsFirst ? EnumAdvanceSequence.FacialsFirst : EnumAdvanceSequence.MaxFirst,arraySkipped);
			Assert.AreEqual(mouth.Current,gridPath.Current,"Where an exam starts");
			List<string> listDifferences=new List<string>();
			foreach(PerioSequenceType row in _arrayRows) {
				List<PerioSite> listPerioSites=mouth.GetPath(row).FindAll(x => !mouth.IsSkipped(x.Tooth));
				foreach(PerioSite perioSite in listPerioSites) {
					Compare(listDifferences,"first",perioSite,mouth.GetFirst(perioSite.Tooth,perioSite.IsFacial,row),
						gridPath.GetFirst(perioSite.Tooth,perioSite.IsFacial,row));
					Compare(listDifferences,"next",perioSite,mouth.GetNext(perioSite),gridPath.GetNext(perioSite));
				}
			}
			Assert.AreEqual("",string.Join("\n",listDifferences));
			Assert.IsNull(gridPath.GetFirst(3,false,PerioSequenceType.MGJ),"No MGJ on an upper lingual");
			Assert.IsNull(gridPath.GetFirst(3,false,PerioSequenceType.Mobility),"No mobility on a lingual");
		}

		private static void Compare(List<string> listDifferences,string what,PerioSite perioSite,PerioSite? expected,PerioSite? actual) {
			if(actual==perioSite && what=="next") {
				actual=null;//the grid stays where it is at the end of some paths; the reader takes both for the end
			}
			if(expected!=actual) {
				listDifferences.Add(what+" of "+perioSite+": model "+(expected?.ToString()??"none")+", grid "+(actual?.ToString()??"none"));
			}
		}
	}
}
