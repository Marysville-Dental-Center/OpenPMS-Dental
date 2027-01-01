// MA-ROUTE-FORMS (docs/specs/api-images-forms.md, 3.11 and 4.5): eForms through the OpenPMS API: Fill eForm's save, one request with the changed answers and what was
// done in the signature boxes, and delete. The API updates the answers in place, seals the signatures over them as they are stored, and writes the security log.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using CodeBase;
using OpenPmsDentalBusiness.Api.Rows;

namespace OpenPmsDentalBusiness.Api.ImagesArea {
	///<summary>What one save of Fill eForm is for.</summary>
	public sealed class EFormSaveOptions {
		///<summary>The answers may be changed in the window: it was not signed when it opened, or somebody pressed Unlock. Only then do its signatures go with a changed answer.</summary>
		public bool IsUnlocked { get; set; }
		///<summary>As SheetSaveOptions.IsLocked.</summary>
		public bool IsLocked { get; set; }
		///<summary>None is checked under the medication list; it is kept nowhere.</summary>
		public bool IsMedicationNone { get; set; }
	}

	///<summary>One Fill eForm window's saves. Not thread-safe.</summary>
	public sealed class EFormWindowSave {
		public const string What="eForm";
		private const string _pathName="EFormNum";
		///<summary>What Fill eForm changes of a form that exists.</summary>
		private static readonly string[] _arrayColumnsForm=new[] { nameof(EForm.PatNum),nameof(EForm.DateTimeShown),nameof(EForm.Description),nameof(EForm.SaveImageCategory),
			nameof(EForm.DateTimeSubmitted) };
		private readonly BoxSignatures _boxSignatures=new BoxSignatures();
		private DateTime _dateTEditedSeen;
		private bool _isOverwriting;
		///<summary>The form and its fields as the API has them, read for the save to come; null when they must be read.</summary>
		private EForm? _eFormStored;
		private List<EFormField> _listEFormFieldsStored=new List<EFormField>();
		private string _eTag="";
		private bool _isAutoImportDue;

		///<summary>eForm: as it was loaded.</summary>
		public EFormWindowSave(EForm eForm) {
			_dateTEditedSeen=eForm.DateTEdited;
		}

		///<summary>First of a save: whether somebody else saved the form since the window loaded it, so that the user is asked whether to go on (Overwrite). A save that got no
		///answer before is finished here first, so that it is not taken for somebody else's.</summary>
		public bool IsChangedElsewhere(EForm eForm) {
			ApiResponse<JsonObject>? apiResponse=ImagesCalls.FinishKept(this,ApiOperations.SaveEForm);
			if(apiResponse!=null) {
				TakeStored(apiResponse.Value!,apiResponse.ETag,ApiOperations.SaveEForm);
				_dateTEditedSeen=_eFormStored!.DateTEdited;
				TakeNumbers(eForm);
				return false;
			}
			_boxSignatures.Forget();
			if(eForm.IsNew) {
				return false;
			}
			(JsonObject answer,string eTag)=ImagesCalls.WhileThere(What,() => ImagesCalls.ReadWhole(ApiOperations.GetEFormWhole,_pathName,eForm.EFormNum));
			TakeStored(answer,eTag,ApiOperations.GetEFormWhole);
			return !_isOverwriting && _eFormStored!.DateTEdited>_dateTEditedSeen;
		}

		///<summary>The user goes on: what somebody else changed or signed since is written over by this save.</summary>
		public void Overwrite() {
			_isOverwriting=true;
		}

		///<summary>Saves the form with its fields, after IsChangedElsewhere. Throws ApiException, with nothing stored unless the answer was lost. Then the form and the same field
		///objects are as they are stored. Nothing changed: nothing is sent. Returns whether the answers that import by themselves are to be taken into the chart: the save that
		///made the form says so, once.</summary>
		public bool Save(EForm eForm,List<FormBoxSave> listBoxes,EFormSaveOptions options) {
			JsonObject? body=eForm.IsNew ? MakeNew(eForm,listBoxes) : MakeChange(eForm,listBoxes,options);
			if(body!=null) {
				if(options.IsMedicationNone) {
					body["IsMedicationNone"]=true;
				}
				ApiResponse<JsonObject> apiResponse=ImagesCalls.Save<JsonObject>(this,ApiOperations.SaveEForm,body,eTag:eForm.IsNew ? "" : _eTag,what:What);
				TakeStored(apiResponse.Value!,apiResponse.ETag,ApiOperations.SaveEForm);
			}
			foreach(ApiRowField apiRowField in FormTables.EForm.Fields) {
				apiRowField.FieldInfo.SetValue(eForm,apiRowField.FieldInfo.GetValue(_eFormStored));
			}
			TakeNumbers(eForm);
			for(int i=0;i<eForm.ListEFormFields.Count;i++) {
				eForm.ListEFormFields[i].ValueString=_listEFormFieldsStored[i].ValueString;
				eForm.ListEFormFields[i].DateTimeSig=_listEFormFieldsStored[i].DateTimeSig;
			}
			_dateTEditedSeen=_eFormStored!.DateTEdited;
			_isOverwriting=false;
			_boxSignatures.Forget();
			_eFormStored=null;//read again for the next save
			bool isAutoImportDue=_isAutoImportDue;
			_isAutoImportDue=false;
			return isAutoImportDue;
		}

		private void TakeStored(JsonObject answer,string eTag,ApiOperation apiOperation) {
			_eFormStored=ImagesCalls.ToRow<EForm>(answer["EForm"],apiOperation,"EForm");
			_listEFormFieldsStored=ImagesCalls.ToRows<EFormField>(answer["Fields"],apiOperation,"Fields");
			_eTag=eTag;
			_isAutoImportDue|=answer["IsAutoImportDue"] is JsonValue jsonValue && jsonValue.TryGetValue(out bool isDue) && isDue;
		}

		///<summary>The stored numbers, by place: no field is ever added, removed or moved.</summary>
		private void TakeNumbers(EForm eForm) {
			if(_listEFormFieldsStored.Count!=eForm.ListEFormFields.Count) {
				throw ApiRowValues.MakeInvalidAnswer(ApiOperations.SaveEForm.OperationId,"Fields");
			}
			eForm.EFormNum=_eFormStored!.EFormNum;
			eForm.IsNew=false;
			for(int i=0;i<eForm.ListEFormFields.Count;i++) {
				eForm.ListEFormFields[i].EFormNum=_eFormStored.EFormNum;
				eForm.ListEFormFields[i].EFormFieldNum=_listEFormFieldsStored[i].EFormFieldNum;
				eForm.ListEFormFields[i].ItemOrder=_listEFormFieldsStored[i].ItemOrder;
			}
		}

		private JsonObject MakeNew(EForm eForm,List<FormBoxSave> listBoxes) {
			List<(object field,JsonObject json)> listFields=new List<(object,JsonObject)>();
			for(int i=0;i<eForm.ListEFormFields.Count;i++) {
				eForm.ListEFormFields[i].ItemOrder=i;
				EFormFields.EnsureEnglishCopies(eForm.ListEFormFields[i]);
				JsonObject field=ImagesCalls.ToCreate(eForm.ListEFormFields[i]);
				if(IsBox(eForm.ListEFormFields[i])) {
					field.Remove(nameof(EFormField.ValueString));
				}
				listFields.Add((eForm.ListEFormFields[i],field));
			}
			_boxSignatures.Put(listFields.FindAll(x => IsBox((EFormField)x.field)),listBoxes,EForms.GetSignatureKeyData(eForm.ListEFormFields),out _);
			return new JsonObject { ["EForm"]=ImagesCalls.ToCreate(eForm),["Fields"]=ImagesCalls.ToArray(listFields.Select(x => x.json)) };
		}

		///<summary>Null when nothing differs from what is stored.</summary>
		private JsonObject? MakeChange(EForm eForm,List<FormBoxSave> listBoxes,EFormSaveOptions options) {
			if(_eFormStored==null) {
				throw new InvalidOperationException("The eForm was not read before its save.");
			}
			TakeNumbersCheck(eForm);
			JsonObject jsonObjectForm=ImagesCalls.ToChanges(eForm,_eFormStored);
			foreach(string name in jsonObjectForm.Select(x => x.Key).Except(_arrayColumnsForm).ToList()) {
				jsonObjectForm.Remove(name);
			}
			if(ImagesCalls.IsSameMinute(eForm.DateTimeShown,_eFormStored.DateTimeShown)) {
				jsonObjectForm.Remove(nameof(EForm.DateTimeShown));//the window has no seconds
			}
			bool isSigned=_listEFormFieldsStored.Any(EFormFields.IsSigned);
			List<(object field,JsonObject json)> listFields=new List<(object,JsonObject)>();
			List<EFormField> listKey=new List<EFormField>();
			bool isValueChanged=false;
			bool isAnswersKept=_isOverwriting && options.IsLocked;
			for(int i=0;i<eForm.ListEFormFields.Count && !isAnswersKept;i++) {
				EFormField eFormField=eForm.ListEFormFields[i];
				EFormField eFormFieldStored=_listEFormFieldsStored[i];
				JsonObject field=new JsonObject { [nameof(EFormField.EFormFieldNum)]=eFormFieldStored.EFormFieldNum };
				listFields.Add((eFormField,field));
				if(IsBox(eFormField)) {
					continue;
				}
				//What was signed stays as it is to the letter: a text box can give the line ends back as its own.
				if(eFormField.ValueString==eFormFieldStored.ValueString || (isSigned && ImagesCalls.IsSameButLineEnds(eFormField.ValueString,eFormFieldStored.ValueString))) {
					listKey.Add(eFormFieldStored);
					continue;
				}
				field[nameof(EFormField.ValueString)]=eFormField.ValueString??"";
				listKey.Add(eFormField);
				isValueChanged=true;
			}
			bool isBoxChanged=_boxSignatures.Put(listFields.FindAll(x => IsBox((EFormField)x.field)),listBoxes,EForms.GetSignatureKeyData(listKey),out _);
			listFields.RemoveAll(x => x.json.Count==1);//a field that is left out keeps its answer
			if(jsonObjectForm.Count==0 && listFields.Count==0) {
				return null;
			}
			JsonObject body=new JsonObject { [_pathName]=eForm.EFormNum,["EForm"]=jsonObjectForm };
			if(listFields.Count>0) {
				body["Fields"]=ImagesCalls.ToArray(listFields.Select(x => x.json));
			}
			if(isSigned && options.IsUnlocked && (isValueChanged || isBoxChanged)) {//without it the API refuses such a save (signed)
				body["ClearSignatures"]=true;
			}
			return body;
		}

		private void TakeNumbersCheck(EForm eForm) {
			if(_listEFormFieldsStored.Count!=eForm.ListEFormFields.Count) {
				throw ApiRowValues.MakeInvalidAnswer(ApiOperations.GetEFormWhole.OperationId,"Fields");
			}
		}

		private static bool IsBox(EFormField eFormField) {
			return eFormField.FieldType==EnumEFormFieldType.SigBox;
		}
	}

	///<summary>The saves of eForms without their window.</summary>
	public static class EFormSaves {
		///<summary>Deletes the form for good, signed or not, whoever changed it since; one that is gone is no error.</summary>
		public static void Delete(long eFormNum) {
			ImagesCalls.DeleteWhole(ApiOperations.GetEFormWhole,ApiOperations.DeleteEForm,"EFormNum",eFormNum,EFormWindowSave.What);
		}
	}
}
