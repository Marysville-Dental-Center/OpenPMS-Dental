// READS-FORMS (docs/port-notes/READS-FORMS.md, section 8): the tooth chart and the work of the day in a new referral letter. The program draws the chart itself; what it is drawn from comes from the database, or in one
// answer from the OpenPMS API (getLetterToothChart). The rows of the letter's grid come with its filling then.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.SetupLists;
using DbProcedure=OpenPmsDentalBusiness.Procedure;
using DbSheet=OpenPmsDentalBusiness.Sheet;

namespace OpenPmsDentalBusiness.Api.ImagesArea {
	public static class LetterToothCharts {
		private static readonly string _operationId=ApiOperations.GetLetterToothChart.OperationId;

		public static bool HasChart(SheetDef sheetDef) => sheetDef.SheetFieldDefs.Any(x => x.FieldType==SheetFieldType.Special && x.FieldName=="toothChart");

		private static bool HasGrid(SheetDef sheetDef) => sheetDef.SheetFieldDefs.Any(x => x.FieldType==SheetFieldType.Grid && x.FieldName=="ReferralLetterProceduresCompleted");

		///<summary>What the chart of a new letter is drawn from. Null when it comes from the database, or the letter has no chart. Waits for the answer and throws ApiException.</summary>
		public static ToothChartFacts? Read(SheetDef sheetDef,long patNum,TimeSpan? timeout=null) {
			if(!ImageFiles.IsOn || !HasChart(sheetDef)) {
				return null;
			}
			LetterToothChart letterToothChart=SetupListCalls.Send<LetterToothChart>(new ApiCall(ApiOperations.GetLetterToothChart) { PathValues=SetupListCalls.Path("PatNum",patNum),
				Query=new[] { new KeyValuePair<string,string>("SheetDefNum",sheetDef.SheetDefNum.ToString(CultureInfo.InvariantCulture)) },Timeout=timeout }).Value!;
			DateTime date=letterToothChart.Date?.ToDateTime(TimeOnly.MinValue)??DateTime.MinValue;
			List<DbProcedure> listProcedures=letterToothChart.Procedures.Select(x => new DbProcedure { ProcNum=x.ProcNum,PatNum=patNum,ProcDate=date,CodeNum=x.CodeNum,ProcStatus=ToEnum<ProcStat>(x.ProcStatus),ToothNum=x.ToothNum,
				ToothRange=x.ToothRange,Surf=x.Surf,ProvNum=x.ProvNum??0,HideGraphics=x.HideGraphics,MedicalCode="" }).ToList();
			return new ToothChartFacts(listProcedures,letterToothChart.Procedures.Where(x => x.IsLingualClassV).Select(x => x.ProcNum).ToHashSet(),
				letterToothChart.ToothInitials.Select(x => new ToothInitial { ToothInitialNum=x.ToothInitialNum,PatNum=patNum,ToothNum=x.ToothNum,InitialType=ToEnum<ToothInitialType>(x.InitialType),Movement=(float)x.Movement,
					DrawingSegment=x.DrawingSegment,ColorDraw=Color.FromArgb(x.ColorDraw),DrawText=x.DrawText }).ToList(),
				letterToothChart.OrthoHardwares.Select(x => new OrthoHardware { OrthoHardwareNum=x.OrthoHardwareNum,PatNum=patNum,OrthoHardwareType=ToEnum<EnumOrthoHardwareType>(x.OrthoHardwareType),
					OrthoHardwareSpecNum=x.OrthoHardwareSpecNum,ToothRange=x.ToothRange,Note="" }).ToList());
		}

		///<summary>Gives the letter the work of the day and its chart, when its layout has them. toothChartFacts: of Read. funcDraw: draws the chart of these procedures; it stays in the program.</summary>
		public static void SetParameters(DbSheet sheet,SheetDef sheetDef,long patNum,DateTime date,ToothChartFacts? toothChartFacts,Func<List<DbProcedure>,ToothChartFacts?,Image> funcDraw) {
			if(!HasGrid(sheetDef) && !HasChart(sheetDef)) {//Don't fill these params if the sheet doesn't use them.
				return;
			}
			if(ImageFiles.IsOn) {
				if(toothChartFacts!=null) {
					SheetParameter.SetParameter(sheet,"toothChartImg",funcDraw(toothChartFacts.GetProcedures(),toothChartFacts));
				}
				return;
			}
			List<DbProcedure> listProcedures=Procedures.GetCompletedForDateRange(date,date,listPatNums:new List<long> { patNum },includeNote:true,includeGroupNote:true);
			if(HasGrid(sheetDef)) {
				SheetParameter.SetParameter(sheet,"CompletedProcs",listProcedures);
			}
			if(HasChart(sheetDef)) {
				SheetParameter.SetParameter(sheet,"toothChartImg",funcDraw(listProcedures,null));
			}
		}

		private static TEnum ToEnum<TEnum>(string text) where TEnum:struct,Enum {
			return Enum.TryParse(text,out TEnum value) && Enum.IsDefined(typeof(TEnum),value) ? value : throw ApiRowValues.MakeInvalidAnswer(_operationId,typeof(TEnum).Name);
		}
	}
}
