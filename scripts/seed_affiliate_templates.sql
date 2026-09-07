-- Seed affiliate templates from the structure observed in the live feed links.
--
-- Feed links look like:
--   https://tr.rdrtr.com/aff_c?offer_id=5754&aff_id=20520&url=<encoded merchant url>
--
-- TBS.Services.CoreApi's /out endpoint substitutes {url} and {transaction_id} at click time.
--
-- NOTE: sub-ID parameter is set to 'pfx' based on the feed's own utm template, which
-- populates both pfx and utm_term with {transaction_id}. Confirm with Gelir Ortakları
-- which one they echo back in conversion reports before relying on attribution.

UPDATE merchants
SET    affiliate_url_template = 'https://tr.rdrtr.com/aff_c?offer_id=5754&aff_id=20520&url={url}&pfx={transaction_id}',
       affiliate_sub_id_param = 'pfx'
WHERE  id IN (2, 3);

SELECT id, name, affiliate_sub_id_param, affiliate_url_template
FROM   merchants
ORDER  BY id;
