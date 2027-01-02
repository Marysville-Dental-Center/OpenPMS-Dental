// What the OpenPMS API 1.0.0 answers for a built-in sheet (crates/api-records/src/routes/core/fill/builtin.json of its public source, AGPL-3.0-or-later): its own layout, with the texts that a test gives.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness;

namespace OpenPmsTests.Shared {
	internal static class ServerSheet {
		///<summary>The fields where the API has them.</summary>
		public static List<SheetField> MakeFields(SheetInternalType sheetInternalType) {
			using Stream stream=typeof(ServerSheet).Assembly.GetManifestResourceStream("server-sheets-1.0.0.json")!;
			return JsonNode.Parse(stream)![sheetInternalType.ToString()]!.AsArray().Select(x => ToField(x!.AsObject())).ToList();
		}

		///<summary>The same with the texts of a sheet that the program itself has filled. An unused place says VOID, in large letters.</summary>
		public static List<SheetField> MakeFilled(Sheet sheet) {
			List<SheetField> listFields=MakeFields(sheet.InternalType!.Value);
			foreach(SheetField field in listFields.Where(x => x.FieldType==SheetFieldType.OutputText)) {
				field.FieldValue=sheet.SheetFields.First(x => x.FieldType==SheetFieldType.OutputText && x.FieldName==field.FieldName).FieldValue;
				if(field.FieldValue=="VOID") {
					(field.FontSize,field.GrowthBehavior)=(50,GrowthBehaviorEnum.FillDown);
				}
			}
			return listFields;
		}

		private static SheetField ToField(JsonObject jsonObject) {
			SheetField field=new SheetField { FieldName="",FieldValue="",RadioButtonGroup="",RadioButtonValue="",ReportableName="",UiLabelMobile="",UiLabelMobileRadioButton="",FontName="" };
			foreach(KeyValuePair<string,JsonNode?> keyValuePair in jsonObject) {
				FieldInfo? fieldInfo=typeof(SheetField).GetField(keyValuePair.Key);
				if(fieldInfo==null || keyValuePair.Value==null) {
					continue;//LayoutMode is the layout's alone
				}
				fieldInfo.SetValue(field,fieldInfo.FieldType.IsEnum ? Enum.Parse(fieldInfo.FieldType,(string)keyValuePair.Value!)
					: fieldInfo.FieldType==typeof(Color) ? Color.FromArgb((int)keyValuePair.Value)
					: fieldInfo.FieldType==typeof(string) ? (string)keyValuePair.Value!
					: fieldInfo.FieldType==typeof(bool) ? (bool)keyValuePair.Value
					: fieldInfo.FieldType==typeof(float) ? (object)(float)keyValuePair.Value : fieldInfo.FieldType==typeof(long) ? (object)(long)keyValuePair.Value : (int)keyValuePair.Value);
			}
			return field;
		}
	}
}
