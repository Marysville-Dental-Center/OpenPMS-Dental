// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using SyntheticData.Infrastructure;

namespace AdoptionValidation.Tests {
	///<summary>The made-up practices with which another conversion is compared (ConversionExamples): every row that a step has to change, or to leave, comes out of the program's own steps as the
	///list says, and the files hold them. On scratch databases; inconclusive without a local server.</summary>
	[TestClass]
	public class ConversionExamplesTests {
		private static readonly string _tag=DateTime.UtcNow.ToString("yyMMddHHmmss",CultureInfo.InvariantCulture)+"_"+(Process.GetCurrentProcess().Id%100000).ToString(CultureInfo.InvariantCulture);
		private static readonly string _dir=Path.Combine(Path.GetTempPath(),"ConversionExamplesTests",_tag);

		[ClassCleanup]
		public static void ClassCleanup() {
			if(Directory.Exists(_dir)) {
				Directory.Delete(_dir,true);
			}
		}

		private static ConversionExamples MakeExamples(ConversionExamplesOptions options,string folder) {
			if(!Db.CanConnect(new ServerSettings(),out string error)) {
				Assert.Inconclusive("No local MariaDB/MySQL server: "+error);
			}
			options.OutDir=Path.Combine(_dir,folder);
			options.Prefix="synth_ex"+_tag+"_";
			options.Families=4;
			ConversionExamples examples=new ConversionExamples(options,null);
			examples.Run();
			Assert.AreEqual(0,examples.ListProblems.Count,string.Join("\n",examples.ListProblems));
			return examples;
		}

		private static void AssertEachStepHasACase(ConversionExamples examples) {
			//Every step that is written in C# and can write rows in a database of 25.3.48 or 26.2.
			List<string> listSteps=examples.ListCases.Select(x => x.Step).Distinct().ToList();
			foreach(string step in new[] { StepRecorder.STEP_BEFORE,StepRecorder.STEP_AFTER,ConversionCases.STEP_REPORTS,ConversionCases.STEP_SCHEMA_25_4,ConversionCases.STEP_NOTE,ConversionCases.STEP_SETTINGS,
				ConversionCases.STEP_DXC,ConversionCases.STEP_UDS,ConversionCases.STEP_HISTORY,ConversionCases.STEP_MAINTENANCE,ConversionCases.STEP_STOCK,ConversionCases.STEP_TROJAN,ConversionCases.STEP_ORTHO,
				ConversionCases.STEP_PRESETS,ConversionCases.STEP_NAMES })
			{
				Assert.IsTrue(listSteps.Contains(step),"No case for step "+step+".");
			}
		}

		///<summary>One practice for all that is asked of the usual one, since making its tables is what takes the time: the cases come out as the list says, the files are there and can be read back, and nothing in them is of
		///this run: no time, no computer's name. So the same input gives the same files.</summary>
		[TestMethod]
		public void TheUsualPractice_ComesOutAsTheListSays_AndItsFilesHoldNothingOfTheRun() {
			DateTime dateTimeStart=DateTime.Now;
			AssertEachStepHasACase(MakeExamples(new ConversionExamplesOptions { Source=ExampleSource.V25_3_48,IsEachReadBack=false },"usual"));
			string[] arrayFiles=Directory.GetFiles(Path.Combine(_dir,"usual")).Select(x => Path.GetFileName(x)).OrderBy(x => x,StringComparer.Ordinal).ToArray();
			CollectionAssert.AreEqual(new[] { "25.3.48-usual-1-before.sql","25.3.48-usual-2-after-2026112451.sql","25.3.48-usual-3-after.sql","25.3.48-usual-cases.tsv","25.3.48-usual-steps.tsv","25.3.48-usual-times.tsv" },arrayFiles);
			//Each minute of the run, in local time and in UTC, as the database and as the fork markers write it. Not the day alone: the made-up practice reaches into the year after it.
			DateTime dateTimeEnd=DateTime.Now;
			List<string> listMinutes=new List<string>();
			for(DateTime dateTime=dateTimeStart;dateTime<dateTimeEnd.AddMinutes(1);dateTime=dateTime.AddMinutes(1)) {
				foreach(DateTime dateTimeWritten in new[] { dateTime,dateTime.ToUniversalTime() }) {
					listMinutes.Add(dateTimeWritten.ToString("yyyy-MM-dd HH:mm",CultureInfo.InvariantCulture));
					listMinutes.Add(dateTimeWritten.ToString("yyyy-MM-dd'T'HH:mm",CultureInfo.InvariantCulture));
				}
			}
			foreach(string file in arrayFiles) {
				string text=File.ReadAllText(Path.Combine(_dir,"usual",file));
				Assert.AreEqual("",string.Join(", ",listMinutes.Where(x => text.Contains(x,StringComparison.Ordinal))),file+" has a time of this run.");
			}
		}

		///<summary>The other way through each rule. The practices from 26.2 are checked in the same way by the command that writes the files, each time it runs.</summary>
		[TestMethod]
		public void TheRarePractice_ComesOutAsTheListSays() {
			AssertEachStepHasACase(MakeExamples(new ConversionExamplesOptions { Source=ExampleSource.V25_3_48,Variant=ExampleVariant.Rare,IsExported=false },"rare"));
		}
	}
}
