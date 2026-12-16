-- Claim attachment kinds: add the claimattachkind table, which keeps the image type of each image attached to a claim
--
-- Fork migration step 2026121601 (package CLAIM-ENCLOSURES-2, docs/specs/claim-enclosures.md; owner, 2026-12-16: "Yes, API connection
-- only"). When Edit Claim attaches an image from the patient's images, the program records the image's type (Radiograph, Photo, ...) by the
-- attachment's file name, so the electronic claim to the OpenPMS API can say radiographs (PWK01 RB) for attached radiographs without a typed
-- count. One row per attachment file (unique on ActualFileName), an annex of Open Dental's claimattach, which is not changed; claimattach rows
-- are deleted and written again on every save of the claim, so the file name, not the row, is the key. The program writes it when an image
-- is attached. A new fork-only table, created empty. Safe to run again: CREATE TABLE IF NOT EXISTS.

CREATE TABLE IF NOT EXISTS `claimattachkind` (
  `ClaimAttachKindNum` bigint(20) NOT NULL AUTO_INCREMENT,
  `ActualFileName` varchar(255) NOT NULL DEFAULT '',
  `ImgType` tinyint(4) NOT NULL DEFAULT 0,
  PRIMARY KEY (`ClaimAttachKindNum`),
  UNIQUE KEY `ActualFileName` (`ActualFileName`)
) ENGINE=MyISAM DEFAULT CHARSET=utf8mb3 COLLATE=utf8mb3_general_ci;
