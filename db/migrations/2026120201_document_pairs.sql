-- Document pairs: add the documentpair table, which links an X-ray's 16-bit original to the sensor software's display image of it
--
-- Fork migration step 2026120201 (package IMG-DISP-2, docs/specs/xray-display-rendering.md). When a sensor's source supplies its own 8-bit
-- display image of a 16-bit X-ray, the program keeps the 16-bit original (DICOM) in the device's category for originals and files the display
-- image as the working image in the slot; this table links the two documents. This step only creates the empty table; the capture saver links
-- each pair it stores. The statement is CREATE TABLE IF NOT EXISTS followed by the declaration of DocumentPairTables
-- (OpenPmsDentalBusiness/Misc/ForkMigrations/DocumentPairTables.cs), character for character; a test holds the two together, and the schema
-- verifier compares the table with that declaration. Safe to run again: an existing table is left alone. No Open Dental table changes.

CREATE TABLE IF NOT EXISTS `documentpair` (
  `DocumentPairNum` bigint(20) NOT NULL AUTO_INCREMENT,
  `DocNumOriginal` bigint(20) NOT NULL,
  `DocNumDisplay` bigint(20) NOT NULL,
  `CaptureId` varchar(255) NOT NULL DEFAULT '',
  `Rendering` varchar(32) NOT NULL DEFAULT '',
  `Adjustments` varchar(1000) NOT NULL DEFAULT '',
  `ImagingDeviceNum` bigint(20) NOT NULL DEFAULT 0,
  `DateTCreated` datetime NOT NULL DEFAULT '0001-01-01 00:00:00',
  PRIMARY KEY (`DocumentPairNum`),
  UNIQUE KEY `DocNumOriginal` (`DocNumOriginal`),
  UNIQUE KEY `DocNumDisplay` (`DocNumDisplay`),
  KEY `CaptureId` (`CaptureId`)
) ENGINE=MyISAM DEFAULT CHARSET=utf8mb3 COLLATE=utf8mb3_general_ci;
