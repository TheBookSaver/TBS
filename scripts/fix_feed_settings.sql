UPDATE merchant_feeds
SET    paging_param_name  = 'page',
       paging_start_value = 1,
       settings           = settings || jsonb_build_object('stream', 'true', 'publisher', 'google');

SELECT id, merchant_id, paging_param_name, paging_start_value, settings::text
FROM   merchant_feeds
ORDER  BY id;
