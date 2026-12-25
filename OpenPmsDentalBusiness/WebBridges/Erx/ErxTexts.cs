// TEXT-LENGTHS (docs/specs/text-lengths.md, section 5): the directions and the notes of a prescription an e-prescribing service sends, which can be longer than the
// chart's columns, on the program's own path. Through the OpenPMS API (syncErxPrescriptions) the API does the same.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Text.RegularExpressions;

namespace OpenPmsDentalBusiness {
	///<summary>Directions are for the patient: too long for Sig, they go whole into Patient Instructions too, which prints for the patient. Notes are the staff's or the
	///pharmacist's and do not print: too long, they are cut, and they go nowhere else. Stateless.</summary>
	public static class ErxTexts {
		///<summary>The end of a Sig that was cut: the words of the box in Edit Rx. The API writes the same.</summary>
		public const string SIG_MARK=TextFit.MARK+" (see Patient Instructions)";
		private const string HEADING="Directions:";
		private const string LINE_END="\r\n";

		///<summary>Makes rxPat, as the service sent it, what is stored. Sig and Notes are cut to their columns when they must be. What the service does not send stays as it is
		///stored (rxPatOld, null for a new prescription): staff's notes, the pharmacy, the procedure, and Patient Instructions, with the whole directions in front when Sig was
		///cut. The same prescription again gives the same row. Returns the whole directions, for the medication list.</summary>
		public static string MakeStored(RxPat rxPat,RxPat? rxPatOld) {
			string directions=rxPat.Sig??"";
			string instructions=string.IsNullOrEmpty(rxPat.PatientInstruction) ? rxPatOld?.PatientInstruction??"" : rxPat.PatientInstruction;
			if((rxPatOld?.Sig??"").EndsWith(SIG_MARK,StringComparison.Ordinal)) {
				instructions=GetWithoutDirections(instructions);//they are put in front again below, as they are now
			}
			ColumnWidth columnWidthSig=ColumnWidths.Get<RxPat>(nameof(RxPat.Sig));
			if(!columnWidthSig.Fits(directions)) {
				rxPat.Sig=TextFit.AtWord(directions,columnWidthSig,SIG_MARK);
				//A blank line ends the directions, so they have none within.
				instructions=HEADING+LINE_END+Regex.Replace(directions.Trim(),@"\s*[\r\n]\s*",LINE_END)+(instructions=="" ? "" : LINE_END+LINE_END+instructions);
			}
			if(rxPatOld!=null) {
				rxPat.Notes=string.IsNullOrEmpty(rxPat.Notes) ? rxPatOld.Notes : rxPat.Notes;
				rxPat.DosageCode=string.IsNullOrEmpty(rxPat.DosageCode) ? rxPatOld.DosageCode : rxPat.DosageCode;
				rxPat.PharmacyNum=rxPatOld.PharmacyNum;
				rxPat.ClinicNum=rxPatOld.ClinicNum;
				rxPat.ProcNum=rxPatOld.ProcNum;
				rxPat.IsProcRequired=rxPatOld.IsProcRequired;
				rxPat.DaysOfSupply=rxPatOld.DaysOfSupply;
				rxPat.RxCui=rxPatOld.RxCui;
				rxPat.RxType=rxPatOld.RxType;
				rxPat.UserNum=rxPatOld.UserNum;
				rxPat.IsErxOld=rxPatOld.IsErxOld;
			}
			rxPat.PatientInstruction=TextFit.AtWord(instructions,ColumnWidths.Get<RxPat>(nameof(RxPat.PatientInstruction)));
			rxPat.Notes=TextFit.AtWord(rxPat.Notes,ColumnWidths.Get<RxPat>(nameof(RxPat.Notes)));
			rxPat.Drug=TextFit.AtWord(rxPat.Drug,ColumnWidths.Get<RxPat>(nameof(RxPat.Drug)));
			rxPat.Disp=TextFit.AtWord(rxPat.Disp,ColumnWidths.Get<RxPat>(nameof(RxPat.Disp)));
			rxPat.Refills=TextFit.AtWord(rxPat.Refills,ColumnWidths.Get<RxPat>(nameof(RxPat.Refills)));
			rxPat.ErxPharmacyInfo=TextFit.AtWord(rxPat.ErxPharmacyInfo,ColumnWidths.Get<RxPat>(nameof(RxPat.ErxPharmacyInfo)));
			return directions;
		}

		private static string GetWithoutDirections(string instructions) {
			if(!instructions.StartsWith(HEADING,StringComparison.Ordinal)) {
				return instructions;//taken out by hand
			}
			int indexBlank=instructions.IndexOf(LINE_END+LINE_END,StringComparison.Ordinal);
			if(indexBlank<0) {//as Edit Rx saves them, whose box ends a line with one character
				indexBlank=instructions.IndexOf("\n\n",StringComparison.Ordinal);
				return indexBlank<0 ? "" : instructions.Substring(indexBlank+2);
			}
			return instructions.Substring(indexBlank+4);
		}
	}
}
