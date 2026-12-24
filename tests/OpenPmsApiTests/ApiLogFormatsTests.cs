// MA-ROUTE-9: a session tells the API how this computer writes dates and amounts (createAuthSession's LogCulture and LogFormat), so that the Audit Trail's lines it writes read as
// the program's: made from a CultureInfo, read back as the API reads it and compared with what .NET writes. Synthetic values only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class ApiLogFormatsTests {
		private CultureInfo _cultureInfoBefore=null!;

		[TestInitialize]
		public void TestInitialize() {
			_cultureInfoBefore=CultureInfo.CurrentCulture;
		}

		[TestCleanup]
		public void TestCleanup() {
			CultureInfo.CurrentCulture=_cultureInfoBefore;
		}

		///<summary>A culture without this computer's own settings, with the short date the program makes of it (four digits of the year).</summary>
		private static CultureInfo MakeCulture(string name,string shortDate="") {
			CultureInfo cultureInfo=(CultureInfo)CultureInfo.GetCultureInfo(name).Clone();
			if(shortDate!="") {
				cultureInfo.DateTimeFormat.ShortDatePattern=shortDate;
			}
			return cultureInfo;
		}

		///<summary>What was sent, as a culture that knows nothing else.</summary>
		private static CultureInfo Read(AuthSessionLogFormat authSessionLogFormat) {
			AuthSessionLogFormat x=JsonSerializer.Deserialize<AuthSessionLogFormat>(JsonSerializer.Serialize(authSessionLogFormat,ApiJson.Options),ApiJson.Options)!;
			CultureInfo cultureInfo=(CultureInfo)CultureInfo.InvariantCulture.Clone();
			DateTimeFormatInfo dateTimeFormatInfo=cultureInfo.DateTimeFormat;
			dateTimeFormatInfo.ShortDatePattern=x.ShortDate!;
			dateTimeFormatInfo.ShortTimePattern=x.ShortTime!;
			dateTimeFormatInfo.LongTimePattern=x.LongTime!;
			dateTimeFormatInfo.DateSeparator=x.DateSeparator!;
			dateTimeFormatInfo.TimeSeparator=x.TimeSeparator!;
			dateTimeFormatInfo.AMDesignator=x.AMDesignator!;
			dateTimeFormatInfo.PMDesignator=x.PMDesignator!;
			NumberFormatInfo numberFormatInfo=cultureInfo.NumberFormat;
			numberFormatInfo.CurrencySymbol=x.CurrencySymbol!;
			numberFormatInfo.CurrencyDecimalDigits=x.CurrencyDecimalDigits!.Value;
			numberFormatInfo.CurrencyDecimalSeparator=x.CurrencyDecimalSeparator!;
			numberFormatInfo.CurrencyGroupSeparator=x.CurrencyGroupSeparator!;
			numberFormatInfo.CurrencyGroupSizes=x.CurrencyGroupSizes!.ToArray();
			numberFormatInfo.CurrencyPositivePattern=x.CurrencyPositivePattern!.Value;
			numberFormatInfo.CurrencyNegativePattern=x.CurrencyNegativePattern!.Value;
			numberFormatInfo.NumberDecimalSeparator=x.NumberDecimalSeparator!;
			numberFormatInfo.NumberGroupSeparator=x.NumberGroupSeparator!;
			numberFormatInfo.NumberGroupSizes=x.NumberGroupSizes!.ToArray();
			numberFormatInfo.NegativeSign=x.NegativeSign!;
			return cultureInfo;
		}

		private static List<string> Write(CultureInfo cultureInfo) {
			List<string> listTexts=new List<string>();
			foreach(DateTime dateTime in new[] { new DateTime(2027,3,4,9,5,7),new DateTime(2027,11,24,17,45,0) }) {
				listTexts.AddRange(new[] { "d","t","T","g","G" }.Select(x => dateTime.ToString(x,cultureInfo)));
			}
			foreach(double amount in new[] { 0,65.5,-65.5,1234567.891,-1234567.891 }) {
				listTexts.Add(amount.ToStringNetFx("C",cultureInfo));
				listTexts.Add(amount.ToStringNetFx("N",cultureInfo));
			}
			return listTexts;
		}

		[TestMethod]
		[DataRow("en-US","MM/dd/yyyy")]
		[DataRow("fr-CA","")]
		[DataRow("de-DE","")]
		[DataRow("en-IN","dd-MM-yyyy")]
		[DataRow("en-US","yyyy.MM.dd")]//the user's own short date
		public void WhatIsSent_WritesDatesAndAmounts_AsTheCultureDoes(string name,string shortDate) {
			CultureInfo cultureInfo=MakeCulture(name,shortDate);
			Assert.AreEqual(name,ApiLogFormats.GetName(cultureInfo));
			CollectionAssert.AreEqual(Write(cultureInfo),Write(Read(ApiLogFormats.Make(cultureInfo))));
		}

		[TestMethod]
		public void TheFields_AreTheComputersOwn() {
			AuthSessionLogFormat authSessionLogFormat=ApiLogFormats.Make(MakeCulture("en-US","MM/dd/yyyy"));
			Assert.AreEqual(("MM/dd/yyyy","h:mm tt","h:mm:ss tt","$"),
				(authSessionLogFormat.ShortDate,authSessionLogFormat.ShortTime,authSessionLogFormat.LongTime,authSessionLogFormat.CurrencySymbol));
			CollectionAssert.AreEqual(new[] { 3 },authSessionLogFormat.CurrencyGroupSizes);
			authSessionLogFormat=ApiLogFormats.Make(MakeCulture("de-DE"));
			Assert.AreEqual(("dd.MM.yyyy","HH:mm",".",",","."),(authSessionLogFormat.ShortDate,authSessionLogFormat.ShortTime,authSessionLogFormat.DateSeparator,
				authSessionLogFormat.CurrencyDecimalSeparator,authSessionLogFormat.CurrencyGroupSeparator));
			CollectionAssert.AreEqual(new[] { 3,2 },ApiLogFormats.Make(MakeCulture("en-IN")).NumberGroupSizes,"Two sizes: 12,34,567.");
			Assert.AreEqual("yyyy.MM.dd",ApiLogFormats.Make(MakeCulture("en-US","yyyy.MM.dd")).ShortDate);
			Assert.IsNull(ApiLogFormats.GetName(CultureInfo.InvariantCulture));
			//What the API does not take is left out, and is then as in en-US.
			CultureInfo cultureInfo=MakeCulture("en-US");
			cultureInfo.NumberFormat.CurrencySymbol=new string('x',21);
			cultureInfo.NumberFormat.CurrencyDecimalDigits=12;
			authSessionLogFormat=ApiLogFormats.Make(cultureInfo);
			Assert.AreEqual((null,9),(authSessionLogFormat.CurrencySymbol,authSessionLogFormat.CurrencyDecimalDigits));
		}

		///<summary>Always, en-US too: a designator that is empty is sent as empty, not left out.</summary>
		[TestMethod]
		public void ASession_SendsThem_FromTheCultureOfItsThread() {
			using FakeApiServer fakeApiServer=ApiTestKit.StartServer();
			using ApiTransport apiTransport=ApiTestKit.CreateTransport(fakeApiServer.Address,new List<string>());
			JsonObject open(CultureInfo cultureInfo) {
				CultureInfo.CurrentCulture=cultureInfo;
				fakeApiServer.ClearRequests();
				ApiSession.Open(apiTransport,TimeProvider.System,7,ApiAuthMethod.Password,"EXAMPLE-WS1");
				return JsonNode.Parse(fakeApiServer.GetRequests().Single().Body)!.AsObject();
			}
			JsonObject jsonObject=open(MakeCulture("en-US","MM/dd/yyyy"));
			Assert.AreEqual("en-US",(string)jsonObject["LogCulture"]!);
			Assert.AreEqual("MM/dd/yyyy",(string)jsonObject["LogFormat"]!["ShortDate"]!);
			Assert.AreEqual(18,jsonObject["LogFormat"]!.AsObject().Count,"Every field.");
			CultureInfo cultureInfoGerman=MakeCulture("de-DE");
			cultureInfoGerman.DateTimeFormat.AMDesignator="";
			jsonObject=open(cultureInfoGerman);
			Assert.AreEqual("de-DE",(string)jsonObject["LogCulture"]!);
			Assert.AreEqual("",(string)jsonObject["LogFormat"]!["AMDesignator"]!);
			Assert.AreEqual(18,jsonObject["LogFormat"]!.AsObject().Count);
		}
	}
}
