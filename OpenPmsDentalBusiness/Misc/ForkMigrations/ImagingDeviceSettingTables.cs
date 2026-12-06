// A sensor's driver settings saved per device in the database (docs/specs/sensor-settings-per-device.md, package DEVSET): the fork-only table
// imagingdevicesetting. The SQL step db/migrations/2026112901_imaging_device_settings.sql creates it, level 2026112901 of this feature's range
// 2026112901 to 2026112909; its one statement is CREATE TABLE IF NOT EXISTS followed by this declaration (a test holds the two together). No
// step writes a row: a device's settings move one device at a time, through a Setup save of Capture settings.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;

namespace OpenPmsDentalBusiness.ForkMigrations.FeatureSteps {
	///<summary>The imaging device settings table, exactly as SHOW CREATE TABLE prints it on MariaDB 10.11. Not Open Dental schema: the schema
	///verifier allows it as an extra table and ForkTables.VerifyDatabase checks it. The SQL step creates it empty, so on an adopted database it
	///changes nothing else, and the adoption tools hold it to empty.</summary>
	public class ImagingDeviceSettingTables:ForkTableSet {
		public const string TABLE_DEVICE_SETTING="imagingdevicesetting";
		///<summary>The level of the SQL step that creates the table.</summary>
		public const int LEVEL=2026112901;
		///<summary>The SQL step's file under db/migrations.</summary>
		public const string SQL_FILE_NAME="2026112901_imaging_device_settings.sql";

		///<summary>One row per device and key (the unique key ImagingDeviceKey; the utf8mb3_general_ci collation compares the key without case).</summary>
		public const string CREATE_DEVICE_SETTING=@"CREATE TABLE `imagingdevicesetting` (
  `ImagingDeviceSettingNum` bigint(20) NOT NULL AUTO_INCREMENT,
  `ImagingDeviceNum` bigint(20) NOT NULL,
  `SettingKey` varchar(255) NOT NULL,
  `SettingValue` mediumtext NOT NULL,
  `DateTEdit` datetime NOT NULL DEFAULT '0001-01-01 00:00:00',
  PRIMARY KEY (`ImagingDeviceSettingNum`),
  UNIQUE KEY `ImagingDeviceKey` (`ImagingDeviceNum`,`SettingKey`)
) ENGINE=MyISAM DEFAULT CHARSET=utf8mb3 COLLATE=utf8mb3_general_ci";

		public override string Feature {
			get { return "Imaging device settings"; }
		}

		public override string Levels {
			get { return "2026112901"; }
		}

		public override string[] ArrayCreateTables {
			get { return new[] { CREATE_DEVICE_SETTING }; }
		}
	}
}
