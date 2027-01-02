// Reads the frequency an eligibility response (X12 271) states for a procedure in an HSD segment (health care services delivery), as one of
// the program's four frequency forms (docs/specs/eligibility-frequency-import.md, package ELIG-HSD). Written from the X12 HSD element
// definitions and Open Dental's public manual (Frequency Limitations); no database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Globalization;
using System.Linq;

namespace OpenPmsDentalBusiness {
	///<summary>A frequency as the program stores it on a limitation benefit (Benefit.SetFrequencyOption): the quantity qualifier, the time period
	///and the quantity.</summary>
	public sealed class HsdFrequency {
		public BenefitQuantity QuantityQualifier;
		public BenefitTimePeriod TimePeriod;
		public byte Quantity;
	}

	///<summary>Maps an HSD segment to one of the four frequency forms (Every # Years, # Per Benefit Year, Every # Months, # in Last 12 Months), or
	///refuses it. The segment is untrusted input: only the exact forms are taken, with quantities and counts from 1 to 255.</summary>
	public static class X12HsdFrequency {
		///<summary>HSD05: years.</summary>
		public const string PeriodYears="21";
		///<summary>HSD05: service year.</summary>
		public const string PeriodServiceYear="22";
		///<summary>HSD05: calendar year.</summary>
		public const string PeriodCalendarYear="23";
		///<summary>HSD05: months.</summary>
		public const string PeriodMonths="34";

		///<summary>The frequency the HSD segment states, or null with reason (one sentence) when it is not one of the four forms.</summary>
		public static HsdFrequency? Read(X12Segment? segHsd,out string reason) {
			reason="";
			if(segHsd==null || segHsd.SegmentID!="HSD") {
				reason="There is no HSD segment.";
				return null;
			}
			string terminator=new X12Separators().Segment;//the default "~": a hand-built segment may keep it on its last element
			string qualifier=GetElement(segHsd,1,terminator);
			string textQuantity=GetElement(segHsd,2,terminator);
			string period=GetElement(segHsd,5,terminator);
			string textPeriods=GetElement(segHsd,6,terminator);
			if(qualifier!="" && qualifier!="VS" && qualifier!="FL") {
				reason="HSD01 "+qualifier+" does not count services.";
				return null;
			}
			int quantity;
			if(!TryParseCount(textQuantity,out quantity)) {
				reason="HSD02 '"+textQuantity+"' is not a whole number from 1 to 255.";
				return null;
			}
			foreach(int position in new[] { 3,4,7,8 }) {//how often within the period, and on which days or at what time: the program stores none of it
				string text=GetElement(segHsd,position,terminator);
				if(text!="") {
					reason="HSD0"+position+" '"+text+"' says how the services are spread, which the program can't store.";
					return null;
				}
			}
			int periods=1;
			if(textPeriods!="" && !TryParseCount(textPeriods,out periods)) {
				reason="HSD06 '"+textPeriods+"' is not a whole number from 1 to 255.";
				return null;
			}
			switch(period) {
				case PeriodYears:
					if(quantity==1) {
						return new HsdFrequency { QuantityQualifier=BenefitQuantity.Years,TimePeriod=BenefitTimePeriod.None,Quantity=(byte)periods };
					}
					reason=quantity+" in "+periods+" year(s) is not a frequency the program can store.";
					return null;
				case PeriodServiceYear:
				case PeriodCalendarYear:
					if(periods==1) {
						return new HsdFrequency { QuantityQualifier=BenefitQuantity.NumberOfServices,
							TimePeriod=period==PeriodServiceYear ? BenefitTimePeriod.ServiceYear : BenefitTimePeriod.CalendarYear,Quantity=(byte)quantity };
					}
					reason=quantity+" in "+periods+" benefit years is not a frequency the program can store.";
					return null;
				case PeriodMonths:
					if(quantity==1) {
						return new HsdFrequency { QuantityQualifier=BenefitQuantity.Months,TimePeriod=BenefitTimePeriod.None,Quantity=(byte)periods };
					}
					if(periods==12) {
						return new HsdFrequency { QuantityQualifier=BenefitQuantity.NumberOfServices,TimePeriod=BenefitTimePeriod.NumberInLast12Months,
							Quantity=(byte)quantity };
					}
					reason=quantity+" in "+periods+" months is not a frequency the program can store.";
					return null;
				case "":
					reason="HSD05 (the time period) is empty.";
					return null;
				default:
					reason="HSD05 time period '"+period+"' is not years, a benefit year or months.";
					return null;
			}
		}

		///<summary>The segment as the payer sent it, without its terminator, for staff to read.</summary>
		public static string GetText(X12Segment segHsd) {
			string terminator=new X12Separators().Segment;
			return string.Join("*",segHsd.Elements.Select(x => x.Replace(terminator,"").Trim())).TrimEnd('*');
		}

		///<summary>The element, trimmed, without a segment terminator left on the last element.</summary>
		private static string GetElement(X12Segment segment,int position,string terminator) {
			string text=segment.Get(position)??"";
			if(terminator!="" && text.EndsWith(terminator,StringComparison.Ordinal)) {
				text=text.Substring(0,text.Length-terminator.Length);
			}
			return text.Trim();
		}

		///<summary>A whole number from 1 to 255 ("5", or "5.0" as an X12 decimal may be written).</summary>
		private static bool TryParseCount(string text,out int value) {
			value=0;
			decimal number;
			if(text=="" || text.Length>10 || !decimal.TryParse(text,NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out number)
				|| number!=decimal.Truncate(number) || number<1 || number>byte.MaxValue)
			{
				return false;
			}
			value=(int)number;
			return true;
		}
	}
}
