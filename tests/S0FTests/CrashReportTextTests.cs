// CRASH-FOLDER (docs/specs/crash-report-folder.md, section 3): what of a crash report leaves the computer. A made-up name stands in every place where an exception can have one: it is in the report on the
// computer and nowhere in the copy, while the kinds, the stacks and the names of types are in both.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using System.Xml;
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;

namespace S0FTests {
	[TestClass]
	public class CrashReportTextTests {
		private const string NAME="Zzyzx";

		[TestInitialize]
		public void TestInitialize() {
			CrashReportMask.FuncDescribe=CrashFolder.Describe;
			CrashReport.FuncAppState=() => new List<string> { "Module: Imaging","PatNum: 42" };
		}

		[TestCleanup]
		public void TestCleanup() {
			CrashReportMask.FuncDescribe=null;
			CrashReport.FuncAppState=null;
		}

		private static Exception Catch(Action action) {
			try {
				action();
			}
			catch(Exception ex) {
				return ex;
			}
			throw new AssertFailedException("Nothing was thrown.");
		}

		private static string GetCopy(Exception exception,string source="Unhandled exception") {
			return CrashReport.GetTextCopy(exception,source,false,DateTime.Now,"crash-1.txt");
		}

		///<summary>Messages that .NET makes itself: of the sentences that are known the words stay and the value goes; any other is left out.</summary>
		[TestMethod]
		public void WhatDotNetQuotes_IsNotInTheCopy() {
			DataTable table=new DataTable();
			table.Columns.Add("Num",typeof(int));
			Dictionary<string,int> dict=new Dictionary<string,int> { [NAME+" Ann"]=1 };
			(Action action,string kept)[] arrayCases=new (Action,string)[] {
				(() => File.ReadAllText(Path.Combine(Path.GetTempPath(),NAME+" Ann.pdf")),"Could not find file"),
				(() => File.ReadAllText(Path.Combine(Path.GetTempPath(),"no such folder",NAME+"'s letter.pdf")),"Could not find a part of the path"),
				(() => int.Parse(NAME,CultureInfo.InvariantCulture),"was not in a correct format"),
				(() => DateTime.Parse("born "+NAME,CultureInfo.InvariantCulture),CrashReportMask.TextLeftOut),
				(() => dict.Add(NAME+" Ann",2),"has already been added"),
				(() => dict["'"+NAME].ToString(),"The given key"),
				(() => Enum.Parse(typeof(DayOfWeek),NAME),CrashReportMask.TextLeftOut),
				(() => table.Select(NAME+"=1"),CrashReportMask.TextLeftOut),
				(() => new XmlDocument().LoadXml("<"+NAME+"></Other>"),CrashReportMask.TextLeftOut),
				(() => JsonSerializer.Deserialize<Dictionary<string,int>>("{\""+NAME+"\":\"x\"}"),CrashReportMask.TextLeftOut),
				(() => table.Rows.Add(NAME),CrashReportMask.TextLeftOut),//"Couldn't store <Zzyzx> in Num Column."
				(() => System.ComponentModel.TypeDescriptor.GetConverter(typeof(int)).ConvertFromString(NAME),CrashReportMask.TextLeftOut),
				(() => CultureInfo.GetCultureInfo(NAME+" !"),CrashReportMask.TextLeftOut),
				(() => ((string)null!).ToString(),"Object reference not set to an instance of an object."),
				(() => ((object)NAME).Equals((System.Text.StringBuilder)(object)NAME),"Unable to cast object of type 'System.String' to type 'System.Text.StringBuilder'."),
				(() => new List<int>().GetRange(-1,0),"(Parameter 'index')"),
				(() => ((object)"x").Equals(((IComparable)1).CompareTo(NAME)),CrashReportMask.TextLeftOut),
			};
			foreach((Action action,string kept) in arrayCases) {
				Exception exception=Catch(action);
				string text=GetCopy(new AggregateException(exception));
				Assert.IsFalse(text.Contains(NAME,StringComparison.OrdinalIgnoreCase),exception.Message+"\r\n"+text);
				StringAssert.Contains(text,kept,exception.Message);
				StringAssert.Contains(text,"Type: "+exception.GetType().FullName);
				StringAssert.Contains(text,"Method: ");
			}
		}

		///<summary>Whatever else has words of its own: none of them, wherever they stand, and the report on the computer has all.</summary>
		[TestMethod]
		public void WhatTheProgramOrALibrarySays_IsNotInTheCopy() {
			TaskCompletionSource<int> taskCompletionSource=new TaskCompletionSource<int>();
			taskCompletionSource.SetException(new InvalidOperationException("Patient "+NAME));
			Exception exceptionData=Catch(() => throw new IOException("x"));
			exceptionData.Data[NAME]=1;
			exceptionData.Data["Patient"]=NAME;
			exceptionData.Source=NAME;
			Exception[] arrayExceptions=new[] {
				Catch(() => throw new ApplicationException("The claim of "+NAME+" is gone.")),
				Catch(() => throw new InvalidOperationException("The claim of "+NAME+" is gone.")),
				Catch(() => throw new ODException(NAME)),
				Catch(() => Newtonsoft.Json.JsonConvert.DeserializeObject<int>("\""+NAME+"\"")),
				Catch(() => throw new Exception(NAME,new ArgumentException(NAME+" (Parameter 'x')"))),
				Catch(() => throw new System.Runtime.InteropServices.COMException(NAME)),
				Catch(() => taskCompletionSource.Task.GetAwaiter().GetResult()),
				Catch(() => throw new AggregateException(NAME,new Exception(NAME),new TimeoutException(NAME))),
				new InvalidOperationException(NAME),
				exceptionData,
			};
			foreach(Exception exception in arrayExceptions) {
				string text=GetCopy(exception);
				Assert.IsFalse(text.Contains(NAME,StringComparison.OrdinalIgnoreCase),text);
				StringAssert.Contains(text,CrashReportMask.TextLeftOut);
				StringAssert.Contains(text,"Type: "+exception.GetType().FullName);
				StringAssert.Contains(text,"HResult: 0x");
				StringAssert.Contains(CrashReport.GetText(exception,"Unhandled exception",false,DateTime.Now),NAME,"Whole on the computer.");
			}
			StringAssert.Contains(GetCopy(exceptionData),"Data: 2 (only in the report on the computer)");
		}

		///<summary>The two kinds whose words the program makes from codes, numbers and the names of its methods.</summary>
		[TestMethod]
		public void TheApisAnswer_IsItsCodes_AndTheMethodWithoutADatabase_IsNamed() {
			string text=GetCopy(Catch(() => throw new ApiException("savePatient",409,"in_use","request-1","The patient "+NAME+" is open.")));
			Assert.IsFalse(text.Contains(NAME),text);
			StringAssert.Contains(text,"Message: savePatient: status=409 code=in_use request=request-1");
			StringAssert.Contains(GetCopy(Catch(() => throw new DataConnectionBase.NoDatabaseException("Patients.GetPat"))),"was asked by Patients.GetPat.");
		}

		[TestMethod]
		[DataRow("Unable to cast object of type 'System.String' to type 'System.Int32'.","Unable to cast object of type 'System.String' to type 'System.Int32'.")]
		[DataRow("Duplicate 'O' Brien' here","Duplicate '...")]
		[DataRow("No line for \"Query \"Zzyzx\" was run\": not served","No line for \"...\": not served")]
		[DataRow("It can't be read and doesn't matter","It can't be read and doesn't matter")]
		[DataRow("“Zzyzx” and \"Zzyzx\" and [Zzyzx] and `Zzyzx`","“...” and \"...\" and [...] and `...`")]
		[DataRow("The value.\nActual value was Zzyzx\nof two lines.","The value.\r\nActual value was ...")]
		[DataRow("Already there. Key: Zzyzx Ann","Already there. Key: ...")]
		[DataRow("Not a number. Path: $.Zzyzx | LineNumber: 0 | BytePositionInLine: 12.","Not a number. Path: ... | LineNumber: 0 | BytePositionInLine: 12.")]
		[DataRow("Not a number. Path: $.a[2]['Zzyzx | Ann'].Zzyzx","Not a number. Path: ...")]
		[DataRow("Copied C:\\Files\\Zzyzx Ann.pdf to there","Copied (path)")]
		[DataRow("Copied \\\\server\\share\\Zzyzx Ann.pdf","Copied (path)")]
		[DataRow("Attachment: Zzyzx Ann.pdf could not be removed","Attachment:(file) could not be removed")]
		[DataRow("Asked https://example.com/find?name=Zzyzx","Asked https://...")]
		[DataRow("Sent to zzyzx@example.com today","Sent to (e-mail) today")]
		[DataRow("getPatient: status=404 code=not_found request=ab12 fields=Items[0]:gone (ApiException)","getPatient: status=404 code=not_found request=ab12 fields=Items[...]:gone (ApiException)")]
		[DataRow("",""),DataRow(null,"")]
		public void AText_LosesItsValues(string? text,string expected) {
			Assert.AreEqual(expected,CrashReportMask.Mask(text));
		}

		///<summary>The last lines of this run, in both; the copy's without a value if one of them ever has one.</summary>
		[TestMethod]
		public void TheLastLinesOfTheApisLog_AreInBoth_AndNoMoreThan200() {
			for(int i=0;i<CrashReport.ApiLinesCount+5;i++) {
				ApiLog.Write("getPatient "+i.ToString(CultureInfo.InvariantCulture)+": status=200");
			}
			ApiLog.Write("The answer could not be read: '"+NAME+"'");
			Exception exception=Catch(() => throw new IOException("x"));
			string text=CrashReport.GetText(exception,"Unhandled exception",false,DateTime.Now);
			string textCopy=GetCopy(exception);
			foreach(string textEither in new[] { text,textCopy }) {
				StringAssert.Contains(textEither,"getPatient 204: status=200");
				StringAssert.Contains(textEither,"getPatient 6: status=200");
				Assert.IsFalse(textEither.Contains("getPatient 5: status=200"),"200 lines.");
			}
			StringAssert.Contains(text,NAME);
			Assert.IsFalse(textCopy.Contains(NAME),textCopy);
		}

		[TestMethod]
		public void TheCopy_NamesTheReport_AndNotTheWindowsUser() {
			string text=GetCopy(Catch(() => throw new IOException("x")),"Unhandled exception on thread '"+NAME+"'");
			StringAssert.Contains(text,"The whole report is on that computer: crash-1.txt");
			StringAssert.Contains(text,"PatNum: 42");
			StringAssert.Contains(text,"Computer: "+Environment.MachineName);
			Assert.IsFalse(text.Contains(NAME),text);
			Assert.IsFalse(text.Contains("user: "),text);
			Assert.IsFalse(text.Contains(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),StringComparison.OrdinalIgnoreCase),text);
		}
	}
}
