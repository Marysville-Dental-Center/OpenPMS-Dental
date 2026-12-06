// Open Dental 26.2's extraction graphic on the tooth chart (owner question O-20 of docs/specs/wpf-tooth-chart-plan.md; since the owner's rule of
// 2026-11-14, "keep it the same as OD latest version", on by default as in Open Dental 26.2). Package TC-5; the rules are in docs/port-notes/TC-5.md.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using CodeBase;

namespace OpenPmsDentalBusiness {
	///<summary>The setting "Show completed extractions with an X on the tooth chart" (Setup, Preferences, Chart - General). On by default, as in
	///Open Dental 26.2 ("The preference is enabled by default.", its 26.2 blog): the tooth chart's one painter (ToothChartPainter.PaintProcedures,
	///in WpfControlsOD) draws the big X of a completed extraction (status C, EC or EO) in the colour of its status over the tooth's place, and the
	///tooth stays hidden by its missing initial, as Open Dental 26.2's screenshot shows. It is a plain switch: the X is drawn whatever else is
	///charted on the tooth (a completed implant or pontic included). Turned off, the chart is as it was before 26.2: a completed extraction shows
	///only as the missing tooth, with no X. One setting for the whole office: every chart draws it the same way (the Chart module, the big chart,
	///the Treatment Plan printout, sheets and the Patient Dashboard). The Chart module's date slider needs nothing: it already shows an extraction
	///completed after the slider date as planned, or not at all.
	///Open Dental's preference name is not public, so the value is a setting of the program's own, KEY_NAME in forksetting (FORKSET-2 moved it from
	///the preference row ForkToothChartShowCompletedExtractions), read through the cache because every chart paint asks: a database without the
	///row (every new or adopted database) reads as on, and the row is written, as "0", the first time the office turns the setting off.</summary>
	public class ToothChartExtractionGraphic {
		///<summary>The program's setting. Boolean, default on (Open Dental 26.2's default). Global. INFERRED: Open Dental's name is not public.</summary>
		public const string KEY_NAME="ToothChartShowCompletedExtractions";

		///<summary>False when the office turned the setting off. A missing row reads as on, the default. A cache that cannot be read also reads as
		///on: GetCachedOrDefault gives the default then, and the catch below, which only an unexpected fault reaches, returns the same default on
		///purpose, so a chart painted before the cache loads looks like one painted after it in an office that never changed the setting. Never
		///throws, because every chart paint reads it.</summary>
		public static bool IsOn() {
			Meth.NoCheckMiddleTierRole();
			try {
				return PIn.Bool(ForkSettings.GetCachedOrDefault(KEY_NAME,"1"));
			}
			catch(Exception ex) {
				ex.DoNothing();
				return true;
			}
		}

		///<summary>Stores the setting through ForkSettings.Save (Setup; one security-log entry, "Show completed extractions with an X on the tooth
		///chart: On to Off"; the preference signal, which redraws the charts). Returns true if the value changed. Saving the default (on) over a
		///missing row writes nothing; the first time the office turns it off the row is written as "0", and a later change updates that row.</summary>
		public static bool Save(bool isOn) {
			Meth.NoCheckMiddleTierRole();
			if(IsOn()==isOn) {
				return false;
			}
			return ForkSettings.Save(new List<ForkSetting> { new ForkSetting { SettingKey=KEY_NAME,SettingValue=POut.Bool(isOn) } },EnumPermType.Setup,"")
				.Count>0;
		}
	}
}
