// MA-ROUTE-FORMS (docs/specs/api-images-forms.md, section 11): what the tests of sheets, eForms, layouts, chart letters, EOBs and screenings share: a session to the fake
// API with the images area routed, and forms kept and signed as the specification says the API does it: values stored as sent, numbers in the order sent, signatures
// sealed over the stored values, a signed form locked. No database exists in this suite, so a routed writer that touches one fails. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.ImagesArea;
using OpenPmsDentalBusiness.Api.PatientsArea;
using OpenPmsDentalBusiness.Api.Rows;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	public sealed class FormsKit:IDisposable {
		public const long UserNumMe=7;
		public static readonly DateTime DateTimeNow=new DateTime(2026,3,4,10,15,0);
		private readonly ApiTransport _transport;
		private readonly PrefsFilled _prefsFilled=new PrefsFilled();
		private readonly B.Userod? _userodWas=B.Security.CurUser;
		private readonly bool _isUnitTestWas=CodeBase.ODBuild.IsUnitTest;
		private readonly BackgroundSaves _backgroundSavesWas=ImagesCalls.Background;
		public FakeApiServer Server { get; }
		public FakeSetupListsApi Api { get; }=new FakeSetupListsApi();
		public List<string> ListLog { get; }=new List<string>();
		///<summary>The texts of the refusals shown.</summary>
		public List<string> ListShown { get; }=new List<string>();

		public FormsKit() {
			Server=ApiTestKit.StartServer();
			Server.SetupLists=Api;
			_transport=ApiTestKit.CreateTransport(Server.Address,ListLog);
			ApiSession apiSession=ApiSession.Open(_transport,TimeProvider.System,UserNumMe,ApiAuthMethod.Password,"WORKSTATION-1",null);
			ApiRows.FuncGetSessionOverride=() => apiSession;
			ApiRouting.FuncIsRoutedOverride=x => x==ApiArea.Images;
			ImagesCalls.Background=new BackgroundSaves(action => action());//at once
			CodeBase.ODBuild.IsUnitTest=true;//a message box fails the test instead of waiting for a click
			SetupListsL.ActionShowOverride=ListShown.Add;
			B.Clinics.FillCacheFromTable(B.Crud.ClinicCrud.ListToTable(new List<B.Clinic>()));
			B.UserGroups.FillCacheFromTable(B.Crud.UserGroupCrud.ListToTable(new List<B.UserGroup> { new B.UserGroup { UserGroupNum=3,Description="Everybody" } },"UserGroup"));
			B.UserGroupAttaches.FillCacheFromTable(B.Crud.UserGroupAttachCrud.ListToTable(new List<B.UserGroupAttach> {
				new B.UserGroupAttach { UserGroupAttachNum=1,UserNum=UserNumMe,UserGroupNum=3 } },"UserGroupAttach"));
			B.GroupPermissions.FillCacheFromTable(B.Crud.GroupPermissionCrud.ListToTable(new[] { B.EnumPermType.SheetEdit,B.EnumPermType.SheetDelete,B.EnumPermType.EFormEdit,
				B.EnumPermType.EFormDelete,B.EnumPermType.Setup,B.EnumPermType.ProcComplCreate,B.EnumPermType.ProcCompleteNote,B.EnumPermType.ImageCreate,B.EnumPermType.ImageDelete,
				B.EnumPermType.ImageEdit }
				.Select((x,i) => new B.GroupPermission { GroupPermNum=i+1,UserGroupNum=3,PermType=x }).ToList(),"GroupPermission"));
			B.Security.CurUser=new B.Userod { UserNum=UserNumMe,UserName="Example" };
			B.Userods.FillCacheFromTable(B.Crud.UserodCrud.ListToTable(new List<B.Userod> { B.Security.CurUser },"Userod"));
			B.Defs.FillCacheFromTable(B.Crud.DefCrud.ListToTable(new List<B.Def>(),"Def"));
			B.AutoNotes.FillCacheFromTable(B.Crud.AutoNoteCrud.ListToTable(new List<B.AutoNote>(),"AutoNote"));
			B.SheetDefs.FillCacheFromTable(B.Crud.SheetDefCrud.ListToTable(new List<B.SheetDef>(),"SheetDef"));
			Server.ClearRequests();
		}

		public void Dispose() {
			B.Security.CurUser=_userodWas;
			ImagesCalls.Background=_backgroundSavesWas;
			CodeBase.ODBuild.IsUnitTest=_isUnitTestWas;
			SetupListsL.ActionShowOverride=null;
			ApiRouting.FuncIsRoutedOverride=null;
			ApiRows.FuncGetSessionOverride=null;
			_prefsFilled.Dispose();
			_transport.Dispose();
			Server.Dispose();
		}

		#region Requests
		///<summary>"METHOD path" of every request since the last call, and forgets them.</summary>
		public List<string> TakeRequests() {
			List<string> listRequests=Server.GetRequests().Select(x => x.Method+" "+x.PathAndQuery.Substring("/api/v1".Length)).ToList();
			Server.ClearRequests();
			return listRequests;
		}

		public void AssertRequests(params string[] arrayRequests) {
			List<string> listRequests=TakeRequests();
			CollectionAssert.AreEqual(arrayRequests,listRequests,string.Join(" | ",listRequests));
		}

		///<summary>The body of the last request that had one, of the requests not taken yet.</summary>
		public JsonObject GetBody() {
			return JsonNode.Parse(Server.GetRequests().Last(x => x.Body!="").Body)!.AsObject();
		}

		///<summary>Expected in single quotes.</summary>
		public static void AssertJson(string expected,JsonNode? jsonNode) {
			ClinicalKit.AssertJson(expected.Replace('\'','"'),jsonNode!.AsObject());
		}
		#endregion Requests

		public static JsonObject ToJson<T>(T row) where T:B.TableBase {
			return ApiRowValues.ToJson(FormTables.Get<T>(),row);
		}

		public static string? ToText(DateTime dateTime) {
			return PracticeClock.ToApiText(dateTime);
		}

		///<summary>The columns of the body put into the row's JSON.</summary>
		public static void Take(JsonObject jsonObjectRow,JsonObject body) {
			foreach(KeyValuePair<string,JsonNode?> keyValuePair in body.Where(x => jsonObjectRow.ContainsKey(x.Key)).ToList()) {
				jsonObjectRow[keyValuePair.Key]=keyValuePair.Value?.DeepClone();
			}
		}

		#region Signatures, as the API seals them
		///<summary>The key of a sheet's or an eForm's signature: all 16 bytes of the MD5 of the values.</summary>
		public static byte[] CipherKey(string keyText) {
			return MD5.HashData(Encoding.UTF8.GetBytes(keyText));
		}

		///<summary>The stored value of a box: 0, or 1 for a pad's, then the signature; "" for none.</summary>
		public static string Seal(JsonObject signature,string keyText) {
			if(signature["Clear"]!=null) {
				return "";
			}
			if(signature["Device"] is JsonObject jsonObjectDevice) {
				if((string?)jsonObjectDevice["KeySha256"]!=FormSignatures.GetKeySha256(keyText)) {
					throw new FakeSetupListsApi.Refusal(409,"key_changed","The form is not as it was signed.");
				}
				return "1"+(string)jsonObjectDevice["Signature"]!;
			}
			if(signature["Digital"]!=null) {
				return "0"+TreatPlansApiKit.Encrypt(CipherKey(keyText),TreatPlansApiKit.Electronic("Digitally Signed by Example (UserNum:7)\r\nDate Signed: "
					+(string)signature["DigitalAt"]!));
			}
			return "0"+TreatPlansApiKit.Encrypt(CipherKey(keyText),TreatPlansApiKit.Points(signature["Strokes"]!.AsArray(),(double)signature["BoxWidth"]!,
				(double)signature["BoxHeight"]!));
		}

		///<summary>Whether the program's own box shows the stored value as a valid signature over the key text.</summary>
		public static bool IsValidInTheProgram(string value,string keyText) {
			if(value.Length<2) {
				return false;
			}
			using SignatureBoxWrapper signatureBoxWrapper=new SignatureBoxWrapper();
			signatureBoxWrapper.FillSignature(false,keyText,value.Substring(1));
			return signatureBoxWrapper.IsValid && !signatureBoxWrapper.SigIsBlank;
		}

		///<summary>Draws in a box of the program, as a pen does.</summary>
		public static void Draw(SignatureBoxWrapper signatureBoxWrapper) {
			signatureBoxWrapper.ClearSignature();
			BPROCTests.WindowRig.Get<SignatureBox>(signatureBoxWrapper,"signatureBox")
				.SetPointList(new List<PointF> { new PointF(20,20),new PointF(80,40),new PointF(0,0),new PointF(160,30),new PointF(170,20) });
		}

		///<summary>What the program itself stores for a drawn signature.</summary>
		public static string SealInTheProgram(string keyText) {
			using SignatureBox signatureBox=new SignatureBox();
			signatureBox.SetAutoKeyData(keyText);
			signatureBox.SetPointList(new List<PointF> { new PointF(5,5),new PointF(9,9) });
			return "0"+signatureBox.GetSigString();
		}
		#endregion Signatures, as the API seals them

		///<summary>What a save says when another computer deleted what the window shows.</summary>
		public void AssertSaysDeletedElsewhere(string what,Action action) {
			ApiDeletedElsewhereException ex=Assert.ThrowsExactly<ApiDeletedElsewhereException>(action);
			Assert.AreEqual("404 This "+what+" was deleted on another computer.",ex.Status+" "+ex.Message);
		}

		#region Sheets, as the API keeps them
		public static string PathSheet(long sheetNum) {
			return "/sheets/"+sheetNum+"/Whole";
		}

		///<summary>Stores the sheet as the database would have it; new fields get numbers.</summary>
		public B.Sheet StoreSheet(B.Sheet sheet) {
			foreach(B.SheetField sheetField in sheet.SheetFields) {
				sheetField.SheetNum=sheet.SheetNum;
				if(sheetField.SheetFieldNum==0) {
					sheetField.SheetFieldNum=Api.NextKey();
				}
			}
			Api.Documents[PathSheet(sheet.SheetNum)]=MakeWholeSheet(ToJson(sheet),sheet.SheetFields.Select(x => ToJson(x)));
			return StoredSheet(sheet.SheetNum);
		}

		public B.Sheet StoredSheet(long sheetNum) {
			JsonObject whole=Api.Documents[PathSheet(sheetNum)];
			B.Sheet sheet=ImagesCalls.ToRow<B.Sheet>(whole["Sheet"],ApiOperations.GetSheetWhole,"Sheet");
			B.SheetFields.GetFieldsAndParameters(sheet,ImagesCalls.ToRows<B.SheetField>(whole["Fields"],ApiOperations.GetSheetWhole,"Fields"));
			return sheet;
		}

		private static JsonObject MakeWholeSheet(JsonObject sheet,IEnumerable<JsonObject> enumerableFields) {
			return new JsonObject { ["Sheet"]=sheet,["Fields"]=ImagesCalls.ToArray(enumerableFields.OrderBy(x => (long)x["SheetFieldNum"]!)),["Signatures"]=new JsonArray() };
		}

		private static bool IsBox(JsonObject field) {
			return ((string)field["FieldType"]!).StartsWith("SigBox",StringComparison.Ordinal);
		}

		private static string KeyTextOfSheet(IEnumerable<JsonObject> enumerableFields) {
			return string.Concat(enumerableFields.Where(x => !IsBox(x)).OrderBy(x => (long)x["SheetFieldNum"]!).Select(x => (string)x["FieldValue"]!));
		}

		///<summary>The sheets that are found by what they were made from, the oldest first, as Sheets.GetLabSlip, GetRx and GetReferralSlips find them in the database: by the numbers that are stored there, a
		///parameter's FieldType 3 among them.</summary>
		public List<long> FindSheets(B.SheetTypeEnum sheetType,long patNum,string parameter,long value) {
			const int FIELD_TYPE_PARAMETER=3;
			return Api.Documents.Where(x => x.Key.StartsWith("/sheets/",StringComparison.Ordinal)).Select(x => x.Value).Where(x => (string)x["Sheet"]!["SheetType"]! ==sheetType.ToString()
				&& (long)x["Sheet"]!["PatNum"]! ==patNum && !(bool)x["Sheet"]!["IsDeleted"]!
				&& x["Fields"]!.AsArray().Any(y => (int)Enum.Parse<B.SheetFieldType>((string)y!["FieldType"]!) ==FIELD_TYPE_PARAMETER && (string)y["FieldName"]! ==parameter
					&& (string)y["FieldValue"]! ==value.ToString(System.Globalization.CultureInfo.InvariantCulture)))
				.Select(x => (long)x["Sheet"]!["SheetNum"]!).OrderBy(x => x).ToList();
		}

		///<summary>Serves the operations on sheets by the rules of the specification that a client must keep.</summary>
		public void ServeSheets() {
			Api.Serve(ApiOperations.SaveSheet,call => SaveSheet(call.Body),call => call.Body["SheetNum"]==null ? "" : PathSheet((long)call.Body["SheetNum"]!));
			Api.Serve(ApiOperations.CreateSheets,call => new JsonObject { ["SheetNums"]=new JsonArray(call.Body["Sheets"]!.AsArray()
				.Select(x => (JsonNode?)JsonValue.Create((long)SaveSheet(x!.AsObject())["Sheet"]!["SheetNum"]!)).ToArray()) });
			Api.Serve(ApiOperations.ClearKioskSheets,call => null);
			Api.Serve(ApiOperations.LogSheetOutput,call => null);
			Api.Serve(ApiOperations.DeleteSheet,call => {
				Api.Documents[PathSheet(long.Parse(call.Values[0]))]["Sheet"]!["IsDeleted"]=true;
				return null;
			},call => PathSheet(long.Parse(call.Values[0])));
		}

		///<summary>A save's answer has the rows of a grid of procedures too.</summary>
		public bool IsGridInAnswers { get; set; }

		private JsonObject SaveSheet(JsonObject body) {
			bool isNew=body["SheetNum"]==null;
			long sheetNum=isNew ? Api.NextKey() : (long)body["SheetNum"]!;
			JsonObject whole=isNew ? MakeWholeSheet(ToJson(new B.Sheet { SheetNum=sheetNum }),new List<JsonObject>())
				: Api.Documents[PathSheet(sheetNum)].DeepClone().AsObject();
			JsonObject sheet=whole["Sheet"]!.DeepClone().AsObject();
			Take(sheet,body["Sheet"]!.AsObject());
			if(body["ToKiosk"]!=null) {
				sheet["ShowInTerminal"]=4L;
			}
			sheet["DateTSheetEdited"]=ToText(DateTimeNow);
			List<JsonObject> listStored=whole["Fields"]!.AsArray().Select(x => x!.DeepClone().AsObject()).ToList();
			List<JsonObject> listFields=new List<JsonObject>();
			List<(JsonObject field,JsonObject signature)> listSignatures=new List<(JsonObject,JsonObject)>();
			bool isValueChanged=false;
			if(body["Fields"]!=null && body["Fields"]!.AsArray().Count==0) {
				throw new FakeSetupListsApi.Refusal(400,"","Fields takes a list of 1 to 5000.");
			}
			if(body["Fields"]==null && !isNew) {
				listFields.AddRange(listStored);//fields that are not sent stay
			}
			foreach(JsonObject sent in (body["Fields"]?.AsArray()??new JsonArray()).Select(x => x!.AsObject())) {
				JsonObject field;
				if(sent["SheetFieldNum"]==null) {
					field=ToJson(new B.SheetField { SheetNum=sheetNum,FieldValue="" });
					Take(field,sent);
					field["SheetFieldNum"]=Api.NextKey();
					isValueChanged|=!IsBox(field);
				}
				else {
					field=listStored.Single(x => (long)x["SheetFieldNum"]! ==(long)sent["SheetFieldNum"]!);
					bool isChanged=sent["FieldValue"]!=null && (string)sent["FieldValue"]!!=(string)field["FieldValue"]!;
					if(isChanged && (bool)field["IsLocked"]!) {
						throw new FakeSetupListsApi.Refusal(422,"field_locked","The text is locked.");
					}
					isValueChanged|=isChanged;
					Take(field,sent);
				}
				listFields.Add(field);
				if(sent["Signature"] is JsonObject signature) {
					listSignatures.Add((field,signature));
				}
			}
			foreach(JsonObject field in listStored.Where(x => !listFields.Contains(x))) {
				if((string)field["FieldType"]!!="Drawing" && (string)field["FieldType"]!!="PatImage") {
					throw new FakeSetupListsApi.Refusal(422,"fields_missing","Fields are missing.");
				}
				isValueChanged=true;
			}
			List<JsonObject> listSigned=listFields.FindAll(x => IsBox(x) && ((string)x["FieldValue"]!).Length>1);
			CheckSigned(body,listSigned,isValueChanged || listSignatures.Any(x => listSigned.Contains(x.field)));
			if(isValueChanged) {
				foreach(JsonObject field in listSigned) {
					field["FieldValue"]="";
					field["DateTimeSig"]=null;
				}
			}
			string keyText=KeyTextOfSheet(listFields);
			foreach((JsonObject field,JsonObject signature) in listSignatures) {
				field["FieldValue"]=Seal(signature,keyText);
				field["DateTimeSig"]=(string)field["FieldValue"]! =="" ? null : ToText(DateTimeNow);
			}
			whole=MakeWholeSheet(sheet,listFields);
			Api.Documents[PathSheet(sheetNum)]=whole;
			whole=whole.DeepClone().AsObject();
			if(IsGridInAnswers) {
				whole["Grids"]=new JsonArray(new JsonObject { ["FieldName"]="ProcsNoFee",
					["Rows"]=new JsonArray(new JsonObject { ["ProcNum"]=3,["ProcDate"]="2026-03-02",["ProcCode"]="D9998",["Descript"]="Sample work",["ToothNum"]="3",["Surf"]="MOD" }) });
			}
			return whole;
		}

		private static void CheckSigned(JsonObject body,List<JsonObject> listSigned,bool isTouched) {
			if(listSigned.Count>0 && isTouched && (body["ClearSignatures"]==null || body["InKiosk"]!=null)) {
				throw new FakeSetupListsApi.Refusal(409,"signed","This form is signed. Unlock it first; its signatures are then cleared.");
			}
		}

		///<summary>Whether the box's signature is valid over the sheet as it is stored, in the program's own box, as Fill Sheet and the printed sheet show it.</summary>
		public bool IsSheetSignatureValid(long sheetNum,string fieldName) {
			B.Sheet sheet=StoredSheet(sheetNum);
			return IsValidInTheProgram(sheet.SheetFields.Single(x => x.FieldName==fieldName).FieldValue,B.Sheets.GetSignatureKey(sheet));
		}
		#endregion Sheets, as the API keeps them

		#region eForms, as the API keeps them
		public static string PathEForm(long eFormNum) {
			return "/eforms/"+eFormNum+"/Whole";
		}

		public B.EForm StoreEForm(B.EForm eForm) {
			for(int i=0;i<eForm.ListEFormFields.Count;i++) {
				eForm.ListEFormFields[i].EFormNum=eForm.EFormNum;
				eForm.ListEFormFields[i].ItemOrder=i;
				if(eForm.ListEFormFields[i].EFormFieldNum==0) {
					eForm.ListEFormFields[i].EFormFieldNum=Api.NextKey();
				}
			}
			Api.Documents[PathEForm(eForm.EFormNum)]=MakeWholeEForm(ToJson(eForm),eForm.ListEFormFields.Select(x => ToJson(x)).ToList(),false);
			return StoredEForm(eForm.EFormNum);
		}

		public B.EForm StoredEForm(long eFormNum) {
			JsonObject whole=Api.Documents[PathEForm(eFormNum)];
			B.EForm eForm=ImagesCalls.ToRow<B.EForm>(whole["EForm"],ApiOperations.GetEFormWhole,"EForm");
			eForm.ListEFormFields=ImagesCalls.ToRows<B.EFormField>(whole["Fields"],ApiOperations.GetEFormWhole,"Fields");
			return eForm;
		}

		private static JsonObject MakeWholeEForm(JsonObject eForm,List<JsonObject> listFields,bool isAutoImportDue) {
			return new JsonObject { ["EForm"]=eForm,["Fields"]=ImagesCalls.ToArray(listFields.OrderBy(x => (long)x["ItemOrder"]!)),["Signatures"]=new JsonArray(),
				["IsAutoImportDue"]=isAutoImportDue };
		}

		public void ServeEForms() {
			Api.Serve(ApiOperations.SaveEForm,call => SaveEForm(call.Body),call => call.Body["EFormNum"]==null ? "" : PathEForm((long)call.Body["EFormNum"]!));
			Api.Serve(ApiOperations.DeleteEForm,call => {
				Api.Documents.Remove(PathEForm(long.Parse(call.Values[0])));
				return null;
			},call => PathEForm(long.Parse(call.Values[0])));
		}

		private JsonObject SaveEForm(JsonObject body) {
			bool isNew=body["EFormNum"]==null;
			long eFormNum=isNew ? Api.NextKey() : (long)body["EFormNum"]!;
			JsonObject whole=isNew ? MakeWholeEForm(ToJson(new B.EForm { EFormNum=eFormNum }),new List<JsonObject>(),false) : Api.Documents[PathEForm(eFormNum)].DeepClone().AsObject();
			JsonObject eForm=whole["EForm"]!.DeepClone().AsObject();
			Take(eForm,body["EForm"]!.AsObject());
			eForm["DateTEdited"]=ToText(DateTimeNow);
			List<JsonObject> listFields=whole["Fields"]!.AsArray().Select(x => x!.DeepClone().AsObject()).ToList();
			List<(JsonObject field,JsonObject signature)> listSignatures=new List<(JsonObject,JsonObject)>();
			bool isValueChanged=false;
			foreach(JsonObject sent in (body["Fields"] as JsonArray??new JsonArray()).Select(x => x!.AsObject())) {
				JsonObject field;
				if(isNew) {
					field=ToJson(new B.EFormField { EFormNum=eFormNum,ValueString="" });
					Take(field,sent);
					field["EFormFieldNum"]=Api.NextKey();
					field["ItemOrder"]=(long)listFields.Count;
					listFields.Add(field);
				}
				else {
					field=listFields.Single(x => (long)x["EFormFieldNum"]! ==(long)sent["EFormFieldNum"]!);
					if(sent["ValueString"]!=null) {
						isValueChanged|=(string)sent["ValueString"]!!=(string)field["ValueString"]!;
						field["ValueString"]=(string)sent["ValueString"]!;
					}
				}
				if(sent["Signature"] is JsonObject signature) {
					listSignatures.Add((field,signature));
				}
			}
			List<JsonObject> listSigned=listFields.FindAll(x => (string)x["FieldType"]! =="SigBox" && ((string)x["ValueString"]!).Length>1);
			CheckSigned(body,listSigned,isValueChanged || listSignatures.Any(x => listSigned.Contains(x.field)));
			if(isValueChanged) {
				foreach(JsonObject field in listSigned) {
					field["ValueString"]="";
					field["DateTimeSig"]=null;
				}
			}
			string keyText=string.Concat(listFields.Where(x => (string)x["FieldType"]!!="SigBox").OrderBy(x => (long)x["ItemOrder"]!).Select(x => (string)x["ValueString"]!));
			foreach((JsonObject field,JsonObject signature) in listSignatures) {
				field["ValueString"]=Seal(signature,keyText);
				field["DateTimeSig"]=(string)field["ValueString"]! =="" ? null : ToText(DateTimeNow);
			}
			Api.Documents[PathEForm(eFormNum)]=MakeWholeEForm(eForm,listFields,false);
			return MakeWholeEForm(eForm.DeepClone().AsObject(),listFields.Select(x => x.DeepClone().AsObject()).ToList(),isNew && listFields.Any(x => (bool)x["AutoImport"]!));
		}

		public bool IsEFormSignatureValid(long eFormNum) {
			B.EForm eForm=StoredEForm(eFormNum);
			return IsValidInTheProgram(eForm.ListEFormFields.Single(x => x.FieldType==B.EnumEFormFieldType.SigBox).ValueString,B.EForms.GetSignatureKeyData(eForm.ListEFormFields));
		}
		#endregion eForms, as the API keeps them
	}
}
