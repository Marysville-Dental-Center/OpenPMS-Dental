// READS-FORMS (docs/port-notes/READS-FORMS.md, section 2): the specification's table of what each kind of sheet, label and letter is filled from (fillSheet: "Which records a kind needs"), against what the
// program sends. The stand-in refuses as the API does. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.Json.Nodes;
using BPROCTests;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.ImagesArea;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class FormFillKindsTests {
		private const long SHEET_DEF_NUM=5;
		///<summary>The specification's table. A new kind has to be put here, or among those that FormFills leaves to other operations.</summary>
		private static readonly Dictionary<SheetTypeEnum,string[]> _dictNeeded=new Dictionary<SheetTypeEnum,string[]> {
			[SheetTypeEnum.LabelCarrier]=new[] { "CarrierNum" },
			[SheetTypeEnum.LabelReferral]=new[] { "ReferralNum" },
			[SheetTypeEnum.LabelAppointment]=new[] { "AptNum" },
			[SheetTypeEnum.RoutingSlip]=new[] { "AptNum" },
			[SheetTypeEnum.Rx]=new[] { "RxNums" },
			[SheetTypeEnum.RxInstruction]=new[] { "RxNums" },
			[SheetTypeEnum.RxMulti]=new[] { "RxNums" },
			[SheetTypeEnum.LabSlip]=new[] { "LabCaseNum" },
			[SheetTypeEnum.MedLabResults]=new[] { "MedLabNum" },
			[SheetTypeEnum.Screening]=new[] { "ScreenGroupNum" },
			[SheetTypeEnum.ReferralSlip]=new[] { "PatNum","ReferralNum" },
			[SheetTypeEnum.ReferralLetter]=new[] { "PatNum","ReferralNum" },
			[SheetTypeEnum.LabelPatient]=new[] { "PatNum" },//or Text
			[SheetTypeEnum.Consent]=new[] { "PatNum" },
			[SheetTypeEnum.PatientLetter]=new[] { "PatNum" },
			[SheetTypeEnum.PatientForm]=new[] { "PatNum" },
			[SheetTypeEnum.MedicalHistory]=new[] { "PatNum" },
			[SheetTypeEnum.ExamSheet]=new[] { "PatNum" },
		};
		private readonly List<JsonObject> _listBodies=new List<JsonObject>();
		private FormsKit _formsKit=null!;
		///<summary>Of the practice's own layout, which is asked for by its number.</summary>
		private SheetTypeEnum _sheetTypeOwn;
		///<summary>A label that is filled would go to the printer.</summary>
		private bool _isRefusedAlways;

		[TestInitialize]
		public void TestInitialize() {
			_formsKit=new FormsKit();
			ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.Images;
			SheetFieldDefs.FillCacheFromTable(OpenPmsDentalBusiness.Crud.SheetFieldDefCrud.ListToTable(new List<SheetFieldDef>(),"SheetFieldDef"));
			Carriers.FillCacheFromTable(OpenPmsDentalBusiness.Crud.CarrierCrud.ListToTable(new List<Carrier> { new Carrier { CarrierNum=5,CarrierName="Sample Carrier" },
				new Carrier { CarrierNum=6,CarrierName="Other Carrier" } },"Carrier"));
			_formsKit.Api.Serve(ApiOperations.FillSheet,call => {
				JsonObject body=call.Body.DeepClone().AsObject();
				_listBodies.Add(body);
				SheetTypeEnum sheetType=body["BuiltIn"]==null ? _sheetTypeOwn : SheetsInternal.GetSheetDef(Enum.Parse<SheetInternalType>((string)body["BuiltIn"]!)).SheetType;
				string? missing=sheetType==SheetTypeEnum.LabelPatient && body["Text"]!=null ? null : _dictNeeded[sheetType].FirstOrDefault(x => body[x]==null);
				if(missing!=null) {
					throw new FakeSetupListsApi.Refusal(400,"validation_failed","The request is not valid",problem => problem["errors"]=new JsonArray(
						new JsonObject { ["field"]=missing,["code"]="required",["message"]="a "+sheetType+" is filled from it" }));
				}
				if(_isRefusedAlways) {
					throw new FakeSetupListsApi.Refusal(422,"sample","Not printed in a test.");
				}
				return new JsonObject { ["Sheet"]=new JsonObject { ["Description"]="Filled" },["Fields"]=new JsonArray(),["Grids"]=new JsonArray() };
			});
		}

		[TestCleanup]
		public void TestCleanup() {
			ApiRouting.FuncIsReadRoutedOverride=null;
			SheetFieldDefs.FillCacheFromTable(OpenPmsDentalBusiness.Crud.SheetFieldDefCrud.ListToTable(new List<SheetFieldDef>(),"SheetFieldDef"));
			Carriers.FillCacheFromTable(OpenPmsDentalBusiness.Crud.CarrierCrud.ListToTable(new List<Carrier>(),"Carrier"));
			_formsKit.Dispose();
		}

		///<summary>The messages that were shown.</summary>
		private List<string> Run(Action action) {
			_formsKit.ListShown.Clear();
			_listBodies.Clear();
			List<string> listBoxes=WindowRig.Run(action);
			return listBoxes.Concat(_formsKit.ListShown).ToList();
		}

		private static SheetDef MakeDef(SheetTypeEnum sheetType) {
			return new SheetDef(sheetType) { SheetDefNum=SHEET_DEF_NUM,SheetType=sheetType,Description="The practice's own",FontName="Segoe UI",FontSize=9,Width=850,Height=1100,
				SheetFieldDefs=new List<SheetFieldDef>(),Parameters=SheetParameter.GetForType(sheetType) };
		}

		private static string Join(JsonObject body) {
			return string.Join(" ",body.OrderBy(x => x.Key,StringComparer.Ordinal).Select(x => x.Key+"="+x.Value?.ToJsonString()));
		}

		///<summary>SheetFiller refuses a sheet without one of its required parameters, so a caller sets these at least.</summary>
		[TestMethod]
		public void EachKind_WithItsRequiredParameters_IsSentWithTheRecordsThatItNeeds() {
			SheetTypeEnum[] arraySheetTypes=Enum.GetValues<SheetTypeEnum>().Where(x => FormFills.IsOfApi(x)).ToArray();
			CollectionAssert.AreEquivalent(_dictNeeded.Keys,arraySheetTypes);
			foreach(SheetTypeEnum sheetType in arraySheetTypes) {
				_sheetTypeOwn=sheetType;
				bool isFilled=false;
				List<string> listShown=Run(() => {
					Sheet sheet=SheetUtil.CreateSheet(MakeDef(sheetType));
					foreach(SheetParameter sheetParameter in sheet.Parameters.Where(x => x.IsRequired)) {
						sheetParameter.ParamValue=sheetParameter.ParamName switch {
							"ListRxNums" => new List<RxPat> { new RxPat { RxNum=21 },new RxPat { RxNum=22 } },
							"ListRxSheet" => new List<int> { 1,2 },
							_ => (object)12L
						};
					}
					isFilled=FormOpenL.TryFill(sheet,medLab:sheetType==SheetTypeEnum.MedLabResults ? new OpenPmsDentalBusiness.MedLab { MedLabNum=31 } : null);
				});
				Assert.AreEqual((true,""),(isFilled,string.Join(" ",listShown)),sheetType.ToString());
				CollectionAssert.IsSubsetOf(_dictNeeded[sheetType],_listBodies.Single().Select(x => x.Key).ToArray(),sheetType.ToString());
			}
		}

		///<summary>Each method that prints a label, by what it asks for: one that is added has to be put here.</summary>
		[TestMethod]
		public void EachLabel_IsAskedForWithItsRecord() {
			_isRefusedAlways=true;
			_sheetTypeOwn=SheetTypeEnum.LabelPatient;
			Dictionary<string,(Action action,string asked)> dictLabels=new Dictionary<string,(Action action,string asked)> {
				["PrintPat"]=(() => LabelSingle.PrintPat(10),"BuiltIn=\"LabelPatientMail\" PatNum=10"),
				["PrintCustomPatient"]=(() => LabelSingle.PrintCustomPatient(10,MakeDef(SheetTypeEnum.LabelPatient)),"PatNum=10 SheetDefNum=5"),
				["PrintPatientLFAddress"]=(() => LabelSingle.PrintPatientLFAddress(10),"BuiltIn=\"LabelPatientLFAddress\" PatNum=10"),
				["PrintPatientLFChartNumber"]=(() => LabelSingle.PrintPatientLFChartNumber(10),"BuiltIn=\"LabelPatientLFChartNumber\" PatNum=10"),
				["PrintPatientLFPatNum"]=(() => LabelSingle.PrintPatientLFPatNum(10),"BuiltIn=\"LabelPatientLFPatNum\" PatNum=10"),
				["PrintPatRadiograph"]=(() => LabelSingle.PrintPatRadiograph(10),"BuiltIn=\"LabelPatientRadiograph\" PatNum=10"),
				["PrintTexts"]=(() => LabelSingle.PrintTexts(new List<(string text,string name)> { ("Alex Sample","") }),"BuiltIn=\"LabelText\" Text=\"Alex Sample\""),
				["PrintCarriers"]=(() => LabelSingle.PrintCarriers(new List<long> { 5,6 }),"BuiltIn=\"LabelCarrier\" CarrierNum=5/BuiltIn=\"LabelCarrier\" CarrierNum=6"),
				["PrintCarrier"]=(() => LabelSingle.PrintCarrier(5),"BuiltIn=\"LabelCarrier\" CarrierNum=5"),
				["PrintReferral"]=(() => LabelSingle.PrintReferral(6),"BuiltIn=\"LabelReferral\" ReferralNum=6"),
				["PrintAppointment"]=(() => LabelSingle.PrintAppointment(7),"AptNum=7 BuiltIn=\"LabelAppointment\""),
			};
			CollectionAssert.AreEquivalent(typeof(LabelSingle).GetMethods(BindingFlags.Static|BindingFlags.Public|BindingFlags.DeclaredOnly).Select(x => x.Name).ToArray(),dictLabels.Keys);
			foreach(KeyValuePair<string,(Action action,string asked)> label in dictLabels) {
				List<string> listShown=Run(label.Value.action);
				Assert.AreEqual(label.Value.asked,string.Join("/",_listBodies.Select(Join)),label.Key);
				StringAssert.Contains(listShown.Single(),"Not printed in a test.",label.Key);
			}
		}

		///<summary>A plan without a carrier, or with one that no longer exists: Edit Insurance Plan, a claim and the toolbar's menu come with 0. The API refused it with words that say nothing to staff, and from the
		///database an empty label was printed.</summary>
		[TestMethod]
		public void NoCarrier_IsSaid_AndNothingIsAskedOrPrinted() {
			_isRefusedAlways=true;
			const string TEXT="There is no carrier to print a label for.";
			Assert.AreEqual(TEXT,Run(() => LabelSingle.PrintCarrier(0)).Single());
			Assert.AreEqual(0,_listBodies.Count);
			Assert.AreEqual("Could not be filled now, and left out: 2\r\n"+TEXT,Run(() => LabelSingle.PrintCarriers(new List<long> { 0,0 })).Single());
			Assert.AreEqual(0,_listBodies.Count);
			string shown=Run(() => LabelSingle.PrintCarriers(new List<long> { 0,5 })).Single();
			StringAssert.Contains(shown,"Sample Carrier\r\n"+TEXT);
			Assert.AreEqual("BuiltIn=\"LabelCarrier\" CarrierNum=5",string.Join("/",_listBodies.Select(Join)));
			ApiRouting.FuncIsReadRoutedOverride=null;
			Assert.AreEqual(TEXT,Run(() => LabelSingle.PrintCarrier(0)).Single(),"From the database too.");
		}

		///<summary>An appointment that was deleted meanwhile, or no answer: an error ended the window.</summary>
		[TestMethod]
		public void RoutingSlips_ThatCannotBeFilled_AreLeftOut_AndSaid() {
			_isRefusedAlways=true;
			List<string> listShown=Run(() => {
				using FormRpRouting formRpRouting=new FormRpRouting();
				typeof(FormRpRouting).GetMethod("PrintRoutingSlips",BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(formRpRouting,new object[] { new List<long> { 7,8 },0L });
			});
			Assert.AreEqual("AptNum=7 BuiltIn=\"RoutingSlip\"/AptNum=8 BuiltIn=\"RoutingSlip\"",string.Join("/",_listBodies.Select(Join)));
			string shown=listShown.Single();
			StringAssert.StartsWith(shown,"Could not be filled now, and left out: 2\r\n");
			StringAssert.Contains(shown,"Not printed in a test.");
		}
	}
}
