-- How long each roommate has paid rent for in each property zone.
-- Zones are stored in the lot's saved state, which can be older than this table if the server closes unexpectedly.
CREATE TABLE IF NOT EXISTS `fso_zone_rent` (
  `lot_id` int(11) NOT NULL,
  `zone_uid` int(10) unsigned NOT NULL,
  `avatar_id` int(10) unsigned NOT NULL,
  `paid_until` int(10) unsigned NOT NULL DEFAULT '0',
  PRIMARY KEY (`lot_id`, `zone_uid`, `avatar_id`),
  KEY `FK_zone_rent_fso_avatars` (`avatar_id`),
  CONSTRAINT `FK_zone_rent_fso_lots` FOREIGN KEY (`lot_id`) REFERENCES `fso_lots` (`lot_id`) ON DELETE CASCADE ON UPDATE CASCADE,
  CONSTRAINT `FK_zone_rent_fso_avatars` FOREIGN KEY (`avatar_id`) REFERENCES `fso_avatars` (`avatar_id`) ON DELETE CASCADE ON UPDATE CASCADE
)
COLLATE='utf8_general_ci'
ENGINE=InnoDB;
