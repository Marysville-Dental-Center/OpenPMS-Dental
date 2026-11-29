-- Imaging device settings: add the imagingdevicesetting table, where a sensor's shared capture settings are saved per device
--
-- Fork migration step 2026112901 (package DEVSET, docs/specs/sensor-settings-per-device.md). A sensor's driver settings and its image keys
-- (Bits, ByteOrder16, Polarity) belong to the imaging device, not to the computer: once saved in Capture settings, every computer uses them.
-- This step only creates the empty table; nothing reads capture.ini here (it is per computer), and each device moves through a Setup save of
-- Capture settings. The statement is CREATE TABLE IF NOT EXISTS followed by the declaration of ImagingDeviceSettingTables
-- (OpenPmsDentalBusiness/Misc/ForkMigrations/ImagingDeviceSettingTables.cs), character for character; a test holds the two together, and the
-- schema verifier compares the table with that declaration. Safe to run again: an existing table is left alone. No Open Dental table changes.

CREATE TABLE IF NOT EXISTS `imagingdevicesetting` (
  `ImagingDeviceSettingNum` bigint(20) NOT NULL AUTO_INCREMENT,
  `ImagingDeviceNum` bigint(20) NOT NULL,
  `SettingKey` varchar(255) NOT NULL,
  `SettingValue` mediumtext NOT NULL,
  `DateTEdit` datetime NOT NULL DEFAULT '0001-01-01 00:00:00',
  PRIMARY KEY (`ImagingDeviceSettingNum`),
  UNIQUE KEY `ImagingDeviceKey` (`ImagingDeviceNum`,`SettingKey`)
) ENGINE=MyISAM DEFAULT CHARSET=utf8mb3 COLLATE=utf8mb3_general_ci;
