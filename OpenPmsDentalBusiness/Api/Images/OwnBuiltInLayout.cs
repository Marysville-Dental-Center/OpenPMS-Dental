// A built-in sheet that the OpenPMS API filled: the texts are the API's, the places are this version's. The API has a copy of the built-in layouts of its own, which can be older and have less room.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using CodeBase;
using DbSheet=OpenPmsDentalBusiness.Sheet;
using DbSheetField=OpenPmsDentalBusiness.SheetField;

namespace OpenPmsDentalBusiness.Api.ImagesArea {
	public static class OwnBuiltInLayout {
		///<summary>Puts the fields where this version's built-in layout has them. A practice's own layout stays as it came. So does the whole sheet when the two layouts don't have the same fields, for a mixture of both
		///could lack a part of what is on it: false then, and a line goes into the log.</summary>
		public static bool Apply(DbSheet sheet,List<DbSheetField> listFilled) {
			if(sheet.SheetDefNum!=0 || sheet.InternalType==null) {
				return false;
			}
			List<(DbSheetField field,SheetFieldDef fieldDef)>? listPairs=Pair(listFilled.FindAll(x => x.FieldType!=SheetFieldType.Parameter),
				SheetsInternal.GetSheetDef(sheet.InternalType.Value).SheetFieldDefs.FindAll(x => x.FieldType!=SheetFieldType.Parameter));
			if(listPairs==null) {
				Logger.WriteLine("The API's built-in layout "+sheet.InternalType+" has other fields than this version's: it is used as it came.","Sheets");
				return false;
			}
			foreach((DbSheetField field,SheetFieldDef fieldDef) in listPairs) {
				field.XPos=fieldDef.XPos;
				field.YPos=fieldDef.YPos;
				field.Width=fieldDef.Width;
				field.Height=fieldDef.Height;
				field.FontName=fieldDef.FontName;
				field.FontIsBold=fieldDef.FontIsBold;
				field.TextAlign=fieldDef.TextAlign;
				if(sheet.SheetType==SheetTypeEnum.RxMulti && field.GrowthBehavior==GrowthBehaviorEnum.FillDown && fieldDef.GrowthBehavior!=GrowthBehaviorEnum.FillDown) {
					continue;//the large VOID of an unused place for a prescription, which the filling makes
				}
				field.FontSize=fieldDef.FontSize;
				field.GrowthBehavior=fieldDef.GrowthBehavior;
			}
			return true;
		}

		///<summary>Each field with its own in the layout. Null when one of them has none.</summary>
		private static List<(DbSheetField field,SheetFieldDef fieldDef)>? Pair(List<DbSheetField> listFields,List<SheetFieldDef> listFieldDefs) {
			if(listFields.Count!=listFieldDefs.Count) {
				return null;
			}
			HashSet<long> hashSetNums=listFieldDefs.Select(x => x.SheetFieldDefNum).ToHashSet();
			if(hashSetNums.Count==listFieldDefs.Count && !hashSetNums.Contains(0) && hashSetNums.SetEquals(listFields.Select(x => x.SheetFieldDefNum))) {
				return PairByNum(listFields,listFieldDefs);
			}
			return PairByName(listFields,listFieldDefs);
		}

		///<summary>The numbers are the same in both copies. What they stand for has to be the same too.</summary>
		private static List<(DbSheetField field,SheetFieldDef fieldDef)>? PairByNum(List<DbSheetField> listFields,List<SheetFieldDef> listFieldDefs) {
			Dictionary<long,SheetFieldDef> dictionaryFieldDefs=listFieldDefs.ToDictionary(x => x.SheetFieldDefNum);
			List<(DbSheetField field,SheetFieldDef fieldDef)> listPairs=listFields.ConvertAll(x => (x,dictionaryFieldDefs[x.SheetFieldDefNum]));
			return listPairs.All(x => x.field.FieldType==x.fieldDef.FieldType && (x.field.FieldName??"")==(x.fieldDef.FieldName??"")
				&& (x.field.FieldType!=SheetFieldType.StaticText || SheetLayoutText.IsTextOf(x.fieldDef.FieldValue,x.field.FieldValue))) ? listPairs : null;
		}

		private static List<(DbSheetField field,SheetFieldDef fieldDef)>? PairByName(List<DbSheetField> listFields,List<SheetFieldDef> listFieldDefs) {
			List<(DbSheetField field,SheetFieldDef fieldDef)> listPairs=new List<(DbSheetField field,SheetFieldDef fieldDef)>();
			List<DbSheetField> listLeft=new List<DbSheetField>(listFields);
			foreach(SheetFieldDef fieldDef in listFieldDefs.Where(x => x.FieldType==SheetFieldType.StaticText && SheetLayoutText.HasMark(x.FieldValue))) {
				List<DbSheetField> listSame=listLeft.FindAll(x => x.FieldType==SheetFieldType.StaticText && SheetLayoutText.IsTextOf(fieldDef.FieldValue,x.FieldValue));
				if(listSame.Count!=1) {
					return null;
				}
				listLeft.Remove(listSame[0]);
				listPairs.Add((listSame[0],fieldDef));
			}
			//Several with the same name or text, as the four times "Refills:", are in the same order on both.
			ILookup<string,DbSheetField> lookup=listLeft.OrderBy(x => x.YPos).ThenBy(x => x.XPos).ToLookup(x => GetKey(x.FieldType,x.FieldName,x.FieldValue));
			foreach(IGrouping<string,SheetFieldDef> grouping in listFieldDefs.Except(listPairs.Select(x => x.fieldDef)).OrderBy(x => x.YPos).ThenBy(x => x.XPos).GroupBy(x => GetKey(x.FieldType,x.FieldName,x.FieldValue))) {
				List<DbSheetField> listSame=lookup[grouping.Key].ToList();
				if(listSame.Count!=grouping.Count()) {
					return null;
				}
				listPairs.AddRange(listSame.Zip(grouping,(field,fieldDef) => (field,fieldDef)));
			}
			return listPairs.Count==listFields.Count ? listPairs : null;
		}

		///<summary>A fixed text has no name: it is known by its words.</summary>
		private static string GetKey(SheetFieldType sheetFieldType,string? fieldName,string? fieldValue) {
			return sheetFieldType+"|"+fieldName+"|"+(sheetFieldType==SheetFieldType.StaticText ? (fieldValue??"").Replace("\r\n","\n") : "");
		}
	}
}
