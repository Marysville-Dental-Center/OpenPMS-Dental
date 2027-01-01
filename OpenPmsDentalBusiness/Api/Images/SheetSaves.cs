// MA-ROUTE-FORMS (docs/specs/api-images-forms.md, 3.9, 3.10 and 4.4): sheets through the OpenPMS API: Fill Sheet's save, whole, with what was done in its signature
// boxes; sheets sent to the kiosk or kept from a batch; the kiosk's queue; delete; the lines of what was printed or copied. The API writes the fields, seals the
// signatures over the values as they are stored, and writes the security log and the refresh signals.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using CodeBase;
using OpenPmsDentalBusiness.Api.Rows;

namespace OpenPmsDentalBusiness.Api.ImagesArea {
	///<summary>What one save of Fill Sheet is for.</summary>
	public sealed class SheetSaveOptions {
		///<summary>The answers may be changed in the window: it was not signed when it opened, or somebody pressed Unlock. Only then do its signatures go with the first changed answer.</summary>
		public bool IsUnlocked { get; set; }
		///<summary>Nobody could change the answers in the window. After somebody else's save they stay as they are stored, with the signature made over them.</summary>
		public bool IsLocked { get; set; }
		///<summary>To be printed, sent or put in the kiosk, although something required may be missing.</summary>
		public bool IsRequiredSkipped { get; set; }
		///<summary>Put at the end of the patient's queue.</summary>
		public bool IsToKiosk { get; set; }
		///<summary>The patient fills it, in the kiosk.</summary>
		public bool IsInKiosk { get; set; }
	}

	///<summary>One Fill Sheet window's saves. Not thread-safe.</summary>
	public sealed class SheetWindowSave {
		public const string What="sheet";
		private const string _pathName="SheetNum";
		///<summary>What Fill Sheet changes of a sheet that exists; the rest is as it was when the sheet was made.</summary>
		private static readonly string[] _arrayColumnsSheet=new[] { nameof(Sheet.PatNum),nameof(Sheet.DateTimeSheet),nameof(Sheet.FontSize),nameof(Sheet.FontName),
			nameof(Sheet.InternalNote),nameof(Sheet.Description),nameof(Sheet.ShowInTerminal),nameof(Sheet.IsDeleted),nameof(Sheet.DateTimeSubmitted) };
		private static readonly string[] _arrayColumnsField=new[] { nameof(SheetField.FieldValue),nameof(SheetField.FontSize),nameof(SheetField.FontName),nameof(SheetField.XPos),
			nameof(SheetField.YPos),nameof(SheetField.Width),nameof(SheetField.Height) };
		private readonly bool _isDeletedAsLoaded;
		private DateTime _dateTEditedSeen;
		private bool _isOverwriting;
		///<summary>The sheet without its fields as the window got it: loaded, or as its last save was answered. Only what differs from it was changed here.</summary>
		private Sheet _sheetSeen;
		///<summary>The sheet's columns that the last save sent.</summary>
		private List<string> _listColumnsSent=new List<string>();
		///<summary>The sheet and its fields as the API has them, read for the save to come; null when they must be read.</summary>
		private Sheet? _sheetStored;
		private List<SheetField> _listSheetFieldsStored=new List<SheetField>();
		private string _eTag="";
		///<summary>Of the last save sent: its new fields in the order sent (null for a parameter), and who signed.</summary>
		private List<SheetField?> _listFieldsNewSent=new List<SheetField?>();
		private readonly BoxSignatures _boxSignatures=new BoxSignatures();
		private List<ApiSigner> _listSignersSent=new List<ApiSigner>();

		///<summary>sheet: as it was loaded.</summary>
		public SheetWindowSave(Sheet sheet) {
			_dateTEditedSeen=sheet.DateTSheetEdited;
			_isDeletedAsLoaded=sheet.IsDeleted;
			_sheetSeen=new Sheet();
			SheetSaves.TakeColumns(_sheetSeen,sheet);
		}

		///<summary>First of a save: whether somebody else saved the sheet since the window loaded it, or deleted it, so that the user is asked whether to go on (Overwrite).
		///A save that got no answer before is finished here first, so that it is not taken for somebody else's.</summary>
		public bool IsChangedElsewhere(Sheet sheet) {
			ApiResponse<JsonObject>? apiResponse=ImagesCalls.FinishKept(this,ApiOperations.SaveSheet,_listSignersSent);
			if(apiResponse!=null) {
				List<long> listNumsBefore=_listSheetFieldsStored.Select(x => x.SheetFieldNum).ToList();
				TakeStored(apiResponse.Value!,apiResponse.ETag,ApiOperations.SaveSheet);
				_dateTEditedSeen=_sheetStored!.DateTSheetEdited;
				//Only what that save sent is this window's own now. The rest is stored as somebody else may have changed it since, and the window still has what it had.
				Sheet sheetSeen=new Sheet();
				SheetSaves.TakeColumns(sheetSeen,_sheetSeen);
				SheetSaves.TakeColumns(sheetSeen,_sheetStored,_listColumnsSent);
				_sheetSeen=sheetSeen;
				List<long> listNumsNew=_listSheetFieldsStored.Select(x => x.SheetFieldNum).Except(listNumsBefore).OrderBy(x => x).ToList();
				if(listNumsNew.Count!=_listFieldsNewSent.Count) {
					throw ApiRowValues.MakeInvalidAnswer(ApiOperations.SaveSheet.OperationId,"Fields");
				}
				for(int i=0;i<listNumsNew.Count;i++) {
					if(_listFieldsNewSent[i]!=null) {
						_listFieldsNewSent[i]!.SheetFieldNum=listNumsNew[i];
					}
				}
				sheet.SheetNum=_sheetStored.SheetNum;
				sheet.IsNew=false;
				return false;
			}
			_boxSignatures.Forget();
			if(sheet.IsNew) {
				return false;
			}
			(JsonObject answer,string eTag)=ImagesCalls.WhileThere(What,() => ImagesCalls.ReadWhole(ApiOperations.GetSheetWhole,_pathName,sheet.SheetNum));
			TakeStored(answer,eTag,ApiOperations.GetSheetWhole);
			return !_isOverwriting && (_sheetStored!.DateTSheetEdited>_dateTEditedSeen || (_sheetStored.IsDeleted && !_isDeletedAsLoaded && !sheet.IsDeleted));
		}

		///<summary>The user goes on: the answers and signatures that somebody else changed since are written over by this save. Their note, name, date, patient and place in the kiosk's queue stay unless they
		///were changed here too (MakeChange).</summary>
		public void Overwrite() {
			_isOverwriting=true;
		}

		///<summary>Saves the sheet with its fields, after IsChangedElsewhere. Throws ApiException, with nothing stored unless the answer was lost: the window stays open. Then
		///the sheet and its fields are as they are stored. Nothing changed: nothing is sent, and false is returned.</summary>
		public bool Save(Sheet sheet,List<FormBoxSave> listBoxes,SheetSaveOptions options) {
			if(!sheet.IsNew && _sheetStored==null) {
				throw new InvalidOperationException("The sheet was not read before its save.");
			}
			JsonObject body=sheet.IsNew ? MakeNew(sheet,listBoxes,out List<ApiSigner> listSigners) : MakeChange(sheet,listBoxes,options,out listSigners);
			if(options.IsInKiosk) {
				body["InKiosk"]=true;
			}
			if(options.IsToKiosk) {
				body["ToKiosk"]=true;
				body["Sheet"]!.AsObject().Remove(nameof(Sheet.ShowInTerminal));//the API gives it the next number
			}
			if(options.IsRequiredSkipped) {
				body["RequiredSkipped"]=true;
			}
			bool isSent=sheet.IsNew || options.IsToKiosk || IsChange(body);
			if(isSent) {
				_listSignersSent=listSigners;
				_listColumnsSent=GetColumns(body);
				ApiResponse<JsonObject> apiResponse=ImagesCalls.Save<JsonObject>(this,ApiOperations.SaveSheet,body,eTag:sheet.IsNew ? "" : _eTag,what:What,
					listSigners:listSigners);
				TakeStored(apiResponse.Value!,apiResponse.ETag,ApiOperations.SaveSheet);
				if(PatientFormsReads.IsOn) {
					FormReads.TakeBeside(sheet,ApiOperations.SaveSheet,apiResponse.Value!);
				}
			}
			SheetSaves.Take(sheet,_sheetStored!,_listSheetFieldsStored);
			_dateTEditedSeen=_sheetStored!.DateTSheetEdited;
			_sheetSeen=_sheetStored;
			_isOverwriting=false;
			_boxSignatures.Forget();
			_sheetStored=null;//read again for the next save
			return isSent;
		}

		///<summary>Saves a new referral letter that is kept as a PDF: its document (Sheet.DocNum) and its parameters alone.</summary>
		public void SaveLetter(Sheet sheet,SheetSaveOptions options) {
			_listFieldsNewSent=Sheets.GetParameterFieldsToSave(sheet).Select(x => (SheetField?)null).ToList();
			JsonObject body=new JsonObject { ["Sheet"]=ImagesCalls.ToCreate(sheet),
				["Fields"]=ImagesCalls.ToArray(Sheets.GetParameterFieldsToSave(sheet).Select(x => ImagesCalls.ToCreate(x))) };
			if(options.IsRequiredSkipped) {
				body["RequiredSkipped"]=true;
			}
			_listColumnsSent=GetColumns(body);
			ApiResponse<JsonObject> apiResponse=ImagesCalls.Save<JsonObject>(this,ApiOperations.SaveSheet,body);
			TakeStored(apiResponse.Value!,apiResponse.ETag,ApiOperations.SaveSheet);
			sheet.SheetNum=_sheetStored!.SheetNum;
			sheet.IsNew=false;
			sheet.DateTSheetEdited=_dateTEditedSeen=_sheetStored.DateTSheetEdited;
			_sheetSeen=_sheetStored;
			_sheetStored=null;
		}

		private static List<string> GetColumns(JsonObject body) {
			return body["Sheet"]!.AsObject().Select(x => x.Key).ToList();
		}

		private void TakeStored(JsonObject answer,string eTag,ApiOperation apiOperation) {
			_sheetStored=ImagesCalls.ToRow<Sheet>(answer["Sheet"],apiOperation,"Sheet");
			_listSheetFieldsStored=ImagesCalls.ToRows<SheetField>(answer["Fields"],apiOperation,"Fields");
			_eTag=eTag;
		}

		#region The request
		private JsonObject MakeNew(Sheet sheet,List<FormBoxSave> listBoxes,out List<ApiSigner> listSigners) {
			_listFieldsNewSent=new List<SheetField?>();
			listSigners=new List<ApiSigner>();
			return new JsonObject { ["Sheet"]=ImagesCalls.ToCreate(sheet),
				["Fields"]=SheetSaves.MakeFieldsNew(sheet,true,listBoxes,_listFieldsNewSent,_boxSignatures,listSigners) };
		}

		private JsonObject MakeChange(Sheet sheet,List<FormBoxSave> listBoxes,SheetSaveOptions options,out List<ApiSigner> listSigners) {
			JsonObject jsonObjectSheet=ImagesCalls.ToChanges(sheet,_sheetStored!);
			foreach(string name in jsonObjectSheet.Select(x => x.Key).Except(_arrayColumnsSheet).ToList()) {
				jsonObjectSheet.Remove(name);
			}
			if(ImagesCalls.IsSameMinute(sheet.DateTimeSheet,_sheetStored!.DateTimeSheet)) {
				jsonObjectSheet.Remove(nameof(Sheet.DateTimeSheet));//the window has no seconds
			}
			//What nobody changed in this window stays as somebody else saved it since: a newer note is not lost, and a form that was finished does not come back into the kiosk's queue, which changes without
			//the time of the last edit. But a yes restores a sheet that somebody else deleted (DeletedElsewhereSince).
			JsonObject jsonObjectChangedHere=ImagesCalls.ToChanges(sheet,_sheetSeen);
			foreach(string name in jsonObjectSheet.Select(x => x.Key).Where(x => x!=nameof(Sheet.IsDeleted)).ToList()) {
				if(!jsonObjectChangedHere.ContainsKey(name) || (name==nameof(Sheet.DateTimeSheet) && ImagesCalls.IsSameMinute(sheet.DateTimeSheet,_sheetSeen.DateTimeSheet))) {
					jsonObjectSheet.Remove(name);
				}
			}
			if(sheet.IsDeleted) {
				jsonObjectSheet.Remove(nameof(Sheet.IsDeleted));//deleteSheet deletes
			}
			Dictionary<long,SheetField> dictStored=_listSheetFieldsStored.ToDictionary(x => x.SheetFieldNum);
			List<JsonObject> listFields=new List<JsonObject>();
			List<(object field,JsonObject json)> listSigBoxes=new List<(object,JsonObject)>();
			//What the signature's key is made of: the stored rows with their values as they will be, in the order of their numbers, then the new ones.
			List<SheetField> listKey=new List<SheetField>();
			bool isValueChanged=false;
			bool isAnswersKept=_isOverwriting && options.IsLocked && !options.IsInKiosk;
			foreach(SheetField sheetFieldStored in _listSheetFieldsStored) {
				JsonObject jsonObjectField=new JsonObject { [nameof(SheetField.SheetFieldNum)]=sheetFieldStored.SheetFieldNum };
				if(isAnswersKept) {
					listFields.Add(jsonObjectField);
					continue;
				}
				SheetField? sheetField=sheet.SheetFields.Find(x => x.SheetFieldNum==sheetFieldStored.SheetFieldNum);
				if(sheetField==null) {
					if(sheetFieldStored.FieldType.In(SheetFieldType.Drawing,SheetFieldType.PatImage)) {
						isValueChanged=true;
						continue;//erased, or taken off the sheet
					}
					listFields.Add(jsonObjectField);
					listKey.Add(sheetFieldStored);
					continue;
				}
				if(sheetField.FieldType==SheetFieldType.Parameter) {
					listFields.Add(jsonObjectField);
					listKey.Add(sheetFieldStored);
					continue;
				}
				JsonObject jsonObjectChanges=ImagesCalls.ToChanges(sheetField,sheetFieldStored);
				bool isSigBox=SheetSignatureSigners.IsSigBox(sheetField);
				foreach(string name in jsonObjectChanges.Select(x => x.Key).ToList()) {
					if((!_arrayColumnsField.Contains(name) && !(name==nameof(SheetField.FieldName) && sheetField.FieldType==SheetFieldType.PatImage))
						|| (name==nameof(SheetField.FieldValue) && (isSigBox || IsSameLockedText(sheetField,sheetFieldStored))))
					{
						jsonObjectChanges.Remove(name);
					}
				}
				foreach(KeyValuePair<string,JsonNode?> keyValuePair in jsonObjectChanges) {
					jsonObjectField[keyValuePair.Key]=keyValuePair.Value?.DeepClone();
				}
				listFields.Add(jsonObjectField);
				if(isSigBox) {
					listSigBoxes.Add((sheetField,jsonObjectField));
					continue;
				}
				bool isChanged=jsonObjectField.ContainsKey(nameof(SheetField.FieldValue));
				isValueChanged|=isChanged;
				if(isChanged) {
					sheetField.FieldValue=SignedTexts.Value(sheetField.FieldValue);//as it is sent: a signature is made over it
				}
				listKey.Add(isChanged ? sheetField : sheetFieldStored);
			}
			_listFieldsNewSent=new List<SheetField?>();
			foreach(SheetField sheetField in SheetSaves.GetFieldsInSaveOrder(sheet).Where(x => x.SheetFieldNum==0 || !dictStored.ContainsKey(x.SheetFieldNum))) {
				if(sheetField.FieldType==SheetFieldType.Parameter || isAnswersKept) {
					continue;
				}
				JsonObject jsonObjectField=ImagesCalls.ToCreate(sheetField);
				listFields.Add(jsonObjectField);
				_listFieldsNewSent.Add(sheetField);
				if(!SheetSignatureSigners.IsSigBox(sheetField)) {
					sheetField.FieldValue=SignedTexts.Value(sheetField.FieldValue);
					listKey.Add(sheetField);
					isValueChanged=true;
				}
			}
			bool isBoxChanged=_boxSignatures.Put(listSigBoxes,listBoxes,UI.SigBox.GetSignatureKeySheets(listKey),out listSigners);
			JsonObject body=new JsonObject { [_pathName]=sheet.SheetNum,["Sheet"]=jsonObjectSheet };
			if(listFields.Count>0 || _listSheetFieldsStored.Count>0) {//an old sheet can have no fields, and an empty list is refused
				body["Fields"]=ImagesCalls.ToArray(listFields);
			}
			bool isSigned=_listSheetFieldsStored.Any(x => SheetSignatureSigners.IsSigBox(x) && x.FieldValue.Length>1);
			if(isSigned && options.IsUnlocked && !options.IsInKiosk && (isValueChanged || isBoxChanged)) {//without it the API refuses such a save (signed)
				body["ClearSignatures"]=true;
			}
			return body;
		}

		///<summary>The text of a locked field never changes; the text box writes it back with line ends of its own.</summary>
		private static bool IsSameLockedText(SheetField sheetField,SheetField sheetFieldStored) {
			return sheetFieldStored.IsLocked && ImagesCalls.IsSameButLineEnds(sheetField.FieldValue,sheetFieldStored.FieldValue);
		}

		///<summary>Whether the save would write something.</summary>
		private bool IsChange(JsonObject body) {
			JsonArray jsonArrayFields=body["Fields"]?.AsArray()??new JsonArray();
			return body["Sheet"]!.AsObject().Count>0 || jsonArrayFields.Count!=_listSheetFieldsStored.Count || jsonArrayFields.Any(x => x!.AsObject().Count>1);
		}
		#endregion The request
	}

	///<summary>The saves of sheets without their window.</summary>
	public static class SheetSaves {
		private const int COUNT_PER_CALL=200;

		///<summary>Saves new sheets: sent to the kiosk, or kept from a batch of letters. hasParameters: with what they were made from, as the program keeps it for the kiosk.
		///Each is saved whole; those that are saved are no longer new, so the same call again goes on after them.</summary>
		public static void CreateMany(List<Sheet> listSheets,bool isToKiosk,bool hasParameters) {
			List<Sheet> listNew=listSheets.FindAll(x => x.IsNew);
			for(int i=0;i<listNew.Count;i+=COUNT_PER_CALL) {
				List<Sheet> listSent=listNew.Skip(i).Take(COUNT_PER_CALL).ToList();
				JsonObject body=new JsonObject { ["Sheets"]=ImagesCalls.ToArray(listSent.Select(x => {
					JsonObject jsonObjectSheet=ImagesCalls.ToCreate(x);
					JsonObject jsonObjectItem=new JsonObject { ["Sheet"]=jsonObjectSheet,["Fields"]=MakeFieldsNew(x,hasParameters) };
					if(isToKiosk) {
						jsonObjectSheet.Remove(nameof(Sheet.ShowInTerminal));
						jsonObjectItem["ToKiosk"]=true;
					}
					return jsonObjectItem;
				})) };
				JsonObject answer=ImagesCalls.Save<JsonObject>(listSent[0],ApiOperations.CreateSheets,body,timeout:TimeSpan.FromMinutes(2)).Value!;
				if(!(answer["SheetNums"] is JsonArray jsonArray) || jsonArray.Count!=listSent.Count) {
					throw ApiRowValues.MakeInvalidAnswer(ApiOperations.CreateSheets.OperationId,"SheetNums");
				}
				for(int j=0;j<listSent.Count;j++) {
					listSent[j].SheetNum=ImagesCalls.GetKey(jsonArray[j],ApiOperations.CreateSheets,"SheetNums");
					listSent[j].IsNew=false;
				}
			}
		}

		///<summary>The patient is done, or the kiosk closes.</summary>
		public static void ClearKiosk(long patNum) {
			if(patNum>0) {
				ImagesCalls.Save<ApiEmpty>(new object(),ApiOperations.ClearKioskSheets,new JsonObject { ["PatNum"]=patNum });
			}
		}

		///<summary>Marks the sheet deleted, whoever changed it since; one that is gone is no error.</summary>
		public static void Delete(long sheetNum) {
			ImagesCalls.DeleteWhole(ApiOperations.GetSheetWhole,ApiOperations.DeleteSheet,"SheetNum",sheetNum,SheetWindowSave.What);
		}

		///<summary>Enters in the security log that a PDF of the sheet was made, or that its copy for Images failed in the kiosk. Nobody waits for it.</summary>
		public static void LogOutput(Sheet sheet,bool isKioskCopyFailed=false) {
			JsonObject body=new JsonObject { ["Kind"]=isKioskCopyFailed ? "KioskCopyFailed" : "PdfCreated" };
			if(sheet.SheetNum>0) {
				body["SheetNum"]=sheet.SheetNum;
			}
			else {//made only to be printed: a statement, a payment plan
				body["PatNum"]=sheet.PatNum>0 ? JsonValue.Create(sheet.PatNum) : null;
				body["Description"]=sheet.Description??"";
				if(sheet.DateTimeSheet.Year>1880) {
					body["DateTimeSheet"]=ImagesCalls.ToCreate(sheet)[nameof(Sheet.DateTimeSheet)]?.DeepClone();
				}
			}
			ImagesCalls.Background.Run(() => ImagesCalls.Save<ApiEmpty>(new object(),ApiOperations.LogSheetOutput,body));
		}

		///<summary>The sheet's own columns, without its fields. listColumns: only these; null: all.</summary>
		internal static void TakeColumns(Sheet sheet,Sheet sheetFrom,List<string>? listColumns=null) {
			foreach(ApiRowField apiRowField in FormTables.Sheet.Fields.Where(x => listColumns==null || listColumns.Contains(x.Column.Name))) {
				apiRowField.FieldInfo.SetValue(sheet,apiRowField.FieldInfo.GetValue(sheetFrom));
			}
		}

		///<summary>The sheet and its fields as they are stored; the fields' objects are new ones.</summary>
		internal static void Take(Sheet sheet,Sheet sheetStored,List<SheetField> listSheetFieldsStored) {
			TakeColumns(sheet,sheetStored);
			sheet.IsNew=false;
			SheetFields.GetFieldsAndParameters(sheet,listSheetFieldsStored.OrderBy(x => x.SheetFieldNum).ToList());
		}

		///<summary>The fields but the signature boxes in the order the program's own save writes them (SheetFieldCrud.Sync sorts them so), then the boxes. New ones get their
		///numbers in this order, and the signature's key follows the numbers.</summary>
		internal static List<SheetField> GetFieldsInSaveOrder(Sheet sheet) {
			List<SheetField> listSheetFields=sheet.SheetFields.FindAll(x => !SheetSignatureSigners.IsSigBox(x) && x.FieldType!=SheetFieldType.Parameter);
			listSheetFields.Sort((x,y) => x.SheetFieldNum.CompareTo(y.SheetFieldNum));
			listSheetFields.AddRange(sheet.SheetFields.FindAll(SheetSignatureSigners.IsSigBox));
			return listSheetFields;
		}

		///<summary>Every field of a new sheet, its parameters first. listSent: gets the fields in the order sent, null for a parameter.</summary>
		internal static JsonArray MakeFieldsNew(Sheet sheet,bool hasParameters,List<FormBoxSave>? listBoxes=null,List<SheetField?>? listSent=null,
			BoxSignatures? boxSignatures=null,List<ApiSigner>? listSigners=null)
		{
			List<SheetField> listParameters=hasParameters ? Sheets.GetParameterFieldsToSave(sheet) : new List<SheetField>();
			List<SheetField> listSheetFields=GetFieldsInSaveOrder(sheet);
			foreach(SheetField sheetFieldValue in listParameters.Concat(listSheetFields).Where(x => !SheetSignatureSigners.IsSigBox(x))) {
				sheetFieldValue.FieldValue=SignedTexts.Value(sheetFieldValue.FieldValue);//as it is sent: a signature is made over it
			}
			List<(SheetField sheetField,JsonObject field)> listFields=listParameters.Concat(listSheetFields).Select(x => (x,ImagesCalls.ToCreate(x))).ToList();
			foreach((SheetField sheetField,JsonObject field) in listFields.Where(x => SheetSignatureSigners.IsSigBox(x.sheetField))) {
				field.Remove(nameof(SheetField.FieldValue));
			}
			listSent?.AddRange(listParameters.Select(x => (SheetField?)null).Concat(listSheetFields));
			if(boxSignatures!=null) {
				boxSignatures.Put(listFields.FindAll(x => SheetSignatureSigners.IsSigBox(x.sheetField)).Select(x => ((object)x.sheetField,x.field)).ToList(),
					listBoxes??new List<FormBoxSave>(),UI.SigBox.GetSignatureKeySheets(listParameters.Concat(listSheetFields).ToList()),out List<ApiSigner> listSignersFound);
				listSigners?.AddRange(listSignersFound);
			}
			return ImagesCalls.ToArray(listFields.Select(x => x.field));
		}
	}
}
