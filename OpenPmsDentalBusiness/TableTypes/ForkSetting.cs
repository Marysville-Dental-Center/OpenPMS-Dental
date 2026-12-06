// The program's own settings table (docs/specs/fork-settings-table.md, package FORKSET): one setting of the program that Open Dental does not have.
// A fork table; Open Dental has no such table.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;

namespace OpenPmsDentalBusiness {
	///<summary>One setting of the program (forksetting; one row per key, unique key SettingKey), kept here instead of a row of the program's own in
	///Open Dental's preference table. Written only by ForkSettings.Save, which checks the permission the setting needs and writes the security-log
	///entry; read through ForkSettings.GetValue and GetValues, the owner of each key applying its default and bounds.</summary>
	[Serializable]
	[CrudTable]
	public class ForkSetting:TableBase {
		///<summary>Primary key.</summary>
		[CrudColumn(IsPriKey=true)]
		public long ForkSettingNum;
		///<summary>The setting's name, for example "CrmRefreshSeconds": letters and digits, starting with a capital letter. Unique, without case.</summary>
		public string SettingKey;
		///<summary>The value as machine-readable text, written and parsed invariantly.</summary>
		[CrudColumn(SpecialType=CrudSpecialColType.IsText)]
		public string SettingValue;
		///<summary>When the value last changed (the database server's time); 0001-01-01 for a row a migration step moved here.</summary>
		[CrudColumn(SpecialType=CrudSpecialColType.DateT)]
		public DateTime DateTEdit;

		///<summary></summary>
		public ForkSetting Copy() {
			return (ForkSetting)this.MemberwiseClone();
		}
	}
}
