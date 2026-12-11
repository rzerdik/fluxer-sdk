# Fluxer OpenAPI: bot-surface analysis for the `Fluxer.Sdk.Generator` (M1)

Generated 2026-12-11 from the official spec `https://api.fluxer.app/v1/openapi.json`. Scripts live next to this report (`analyze.py`, `build_report.py`, the `probe*.py` files). The machine-readable outputs are `inscope-ops.json` (in-scope operations) and `closure-schemas.json` (schema names in the closure). `analysis.json` holds the raw statistics.

## 0. Summary

| Metric | Value |
|---|---|
| Spec | OpenAPI `3.1.0`, `info.version` = `1.0.0` (the same value on the reference instance, so it cannot detect version skew). Live `/.well-known/fluxer` `version` = `2026.1211.201252` |
| Size | 1548228 bytes; 465 operations; 781 component schemas; 0 `components.parameters`/`responses`/`requestBodies` |
| **In-scope operations** | **157**: 147 with `botToken`, plus 10 without auth |
| Methods | GET 58, POST 38, DELETE 30, PATCH 19, PUT 12 |
| **Schema closure** | **319** schemas (317 without the error-only `Error`/`ThrottledError`). 129 are reachable from requests and parameters, 197 from success responses, and 9 from both |
| Reference instance (`fluxer.janha.cz`) | 459 ops / 772 schemas. It lacks 5 in-scope ops, and 27 closure schemas differ (9 of them are missing there) |

### Top generator-design implications
1. **Snowflakes come in two forms.** Responses use `SnowflakeStringType` (a string, 114 refs). Requests and parameters use `SnowflakeType` (`anyOf[string, integer]` + `format: snowflake`, 107 refs). Map both to one `Snowflake` struct whose converter reads a string or a number and always writes a string. 41 id-like properties are plain `string`/`number` with no snowflake marker, so they need an override list.
2. **Nullability is expressed three ways:** `type: [T, "null"]` (287), `anyOf[X, {type: null}]` (432), and nullable alias schemas such as `RichEmbedAuthorRequest = anyOf[inline object, null]`. There are 0 OpenAPI 3.0 `nullable` keywords. A single `IsNullable(schema)` that sees through `$ref` handles all three.
3. **No `discriminator` keyword anywhere.** All 12 non-nullable unions are implicit: a const or single-value `type`, a const `upload_mode`, a different status code, a property that only one variant has, or array vs object. Request-side unions only need serialization (one model per variant plus overloads). Response-side unions need hand-written or config-declared discriminator rules. Otherwise fall back to `JsonElement`.
4. **Permissions are asymmetric.** Responses use `Permissions` (a `string` with `format: int64`, `^\d+$`, 41 `x-bitflagValues`, highest bit 2^56). Requests use `UnsignedInt64Type` (`anyOf[string, integer]`, `format: int64`). Map both to a `[Flags] enum Permissions : ulong` with a string converter. The other 10 bitflag schemas are `integer`/`int32` with `x-bitflagValues`, so they map to `[Flags]` enums.
5. **Enums:** 57 top-level (33 integer, 24 string) plus 42 inline enum nodes. Every integer enum has `x-enumNames` and `x-enumDescriptions`. There are 11 `*Input` twins that are identical apart from min/max, and they should collapse into one C# enum. `GuildFeatureSchema` is an *open* string enum: `x-enumNames` but no `enum`. `APIErrorCode` (405 values) is **not referenced** by `Error.code`, so the config has to pull it in.
6. **Optional + nullable is the norm in requests, not only in PATCH.** In the request closure: 345 optional+nullable, 323 optional non-null, 124 required, and 0 required+nullable properties. For PATCH bodies alone, the top-level count is 44 and the transitive count is 210. Use `Optional<T>`/`Optional<T?>` for every non-required request property, not just PATCH. Responses use plain `T`/`T?`.
7. **Multipart is under-described.** 4 ops accept `multipart/form-data`. `send_message` and `edit_message` reuse the *JSON* schema for multipart, so there are no `files[n]`/`payload_json` parts. Only `StartThreadMultipartRequest` spells out `payload_json` + `files[0]` (binary). File-upload overloads have to be config-driven and hand-shaped. There is also a separate presigned-upload flow (`request_presigned_message_attachment_uploads` → `upload_filename`).
8. **The spec contains copies, not references.** Recursion is flattened (`MessageResponseSchema.referenced_message` and `ChannelPinResponse.message` are inline copies of the message schema). The `permission_overwrites[]` item is inlined 15 times. 4 properties have a `$ref` *plus* duplicated sibling `properties`. There are 89 inline objects in total. The generator needs structural dedup, "inline → existing type" mapping, and "`$ref` wins over sibling `properties`".

---

## 1. Spec facts

- Security schemes: `botToken` (`Authorization: Bot <t>`), `sessionToken`, `bearerToken`, `oauth2Token`, `adminApiKey`. Global `security: []`.
- Security distribution across all 465 ops:

| Security set | Ops |
|---|---|
| `sessionToken` only | 227 |
| `botToken` + `sessionToken` | 140 |
| none (no `security` key) | 87 |
| `botToken` only | 4 (`list_thread_members`, `get_thread_member`, `list_guild_active_threads`, `get_current_user_applications`) |
| `botToken` + `oauth2Token` + `sessionToken` | 4 (`get_guild`, `list_guild_roles`, `get_current_user`, `list_guilds`) |
| `oauth2Token` (+`sessionToken`) | 3 |

- Each operation has `operationId` (465/465), `tags`, and `responses`. 18 ops carry `x-fluxer-experiment` (17 of them in scope) and 2 are `deprecated`. One deprecated op is in scope: `clear_channel_read_state` (`DELETE /channels/{id}/messages/ack`). Generate `[Obsolete]` from the op-level `deprecated`.
- `info.version` is `1.0.0` on both instances. The real build version is only available from `GET /.well-known/fluxer` → `version` (official: `2026.1211.201252`).

## 2. In-scope selection

**Rule applied:**
- (a) every op whose `security` contains `botToken` (148), minus `logout_user` (`POST /auth/logout`, Auth flow), which gives 147;
- (b) plus no-auth ops in the Webhook (token-authenticated), Instance, Gateway, and Discovery areas, which gives 10.

The Discovery-tag ops all require `botToken`/`sessionToken`, so they fall under (a).

| Included no-auth op | Why |
|---|---|
| `get_well_known_fluxer` | Instance discovery document (.well-known/fluxer) - needed for instance resolution |
| `list_instance_badges` | Instance tag, public read-only instance metadata |
| `get_gateway_bot` | Gateway tag - gateway URL/shard info for bots |
| `get_webhook_with_token` | Webhook token auth (FluxerWebhookClient) |
| `update_webhook_with_token` | Webhook token auth (FluxerWebhookClient) |
| `delete_webhook_with_token` | Webhook token auth (FluxerWebhookClient) |
| `execute_webhook` | Webhook execution (FluxerWebhookClient) |
| `get_webhook_message` | Webhook token auth (FluxerWebhookClient) |
| `edit_webhook_message` | Webhook token auth (FluxerWebhookClient) |
| `delete_webhook_message` | Webhook token auth (FluxerWebhookClient) |

No-auth ops that were considered and left out of the default rule (add them through `generator.json` includes):

| Not included (candidate) | Why |
|---|---|
| `execute_github_webhook` | Third-party payload adapter (GitHub format) - not a bot-SDK call; config-includable |
| `execute_slack_webhook` | Third-party payload adapter (Slack format) - config-includable |
| `execute_instatus_webhook` | Third-party payload adapter (Instatus format) - config-includable |
| `execute_libredesk_webhook` | Third-party payload adapter (Libredesk format) - config-includable |
| `set_instance_account_identity` | Instance setup/bootstrap flow (operator one-time setup), not bot surface |
| `check_instance_setup_token` | Instance setup/bootstrap flow, not bot surface |
| `get_invite` | Public invite lookup (Invites tag) - outside the strict rule but bot-useful; RECOMMEND config include |
| `get_public_application` | Public OAuth2 app info - outside rule; optional config include |

The other no-auth ops are Auth flows (41), Donations (5), Operator Pass (5), Premium/Billing/Gifts, Reports, Voice node management, `/ip`, harvest/signed downloads, and the OAuth2 token endpoints. All of these are excluded by the brief.

Content that is user-flavoured but still accepts bot tokens (kept, but worth a config decision): `purge_personal_notes_messages`, `preload_messages_for_channels`(+`_alt`), `pin_direct_message_channel`/`unpin_…`, `check_username_tag_availability`, `get_experiments`, `clear_channel_read_state`, `acknowledge_pins`, `bulk_delete_my_messages_in_*`, `delete_guild` (needs sudo MFA), and `transfer_guild_ownership`.

### Counts per tag

| Tag | Ops (first tag) | Ops (any tag) |
|---|---|---|
| Channels | 60 | 60 |
| Guilds | 52 | 52 |
| Messages | 1 | 19 |
| Webhooks | 13 | 13 |
| Users | 10 | 10 |
| Discovery | 6 | 6 |
| Invites | 4 | 4 |
| Instance | 2 | 2 |
| OAuth2 | 2 | 2 |
| Emojis | 2 | 2 |
| Stickers | 2 | 2 |
| Experiments | 1 | 1 |
| Gateway | 1 | 1 |
| Search | 1 | 1 |

18 ops carry two tags (`Channels` + `Messages`). For grouping, use the **first** tag or a config map. Grouping by path (`/channels/{id}/messages/*` → `Messages`) gives a nicer layout: `rest.Messages.SendAsync`.

Bot-only ops (no session token): `get_current_user_applications`, `list_thread_members`, `get_thread_member`, `list_guild_active_threads`.

Experiment-gated in-scope ops (`x-fluxer-experiment: channel_threads`): `start_thread_from_message`, `get_channel_post_data`, `create_forum_tag`, `update_forum_tag`, `delete_forum_tag`, `list_thread_members`, `join_thread`, `leave_thread`, `get_thread_member`, `add_thread_member`, `remove_thread_member`, `start_thread`, `list_private_archived_threads`, `list_public_archived_threads`, `search_threads`, `list_joined_private_archived_threads`, `list_guild_active_threads`.

### Full in-scope operation table

Types use short notation: `X | null` = nullable union, `T[]` = array, `{inline object}` = anonymous object, `='50'` = default. Every op also declares error responses: 400/429/500 on all of them, and 401/403 on the botToken ones (see §7).

| # | M | Path | operationId | Tag(s) | Request body [content types] | Success | Params (P=path, Q=query, ?=optional) | Notes |
|---|---|---|---|---|---|---|---|---|
| 1 | DELETE | `/channels/{channel_id}` | `delete_channel` | Channels | SudoVerificationSchema [json] (optional) | 204: (no body) | P:channel_id:SnowflakeType; Q:silent?:string ='false'; Q:delete_messages?:string ='false' |  |
| 2 | GET | `/channels/{channel_id}` | `get_channel` | Channels |  | 200: ChannelResponse | P:channel_id:SnowflakeType |  |
| 3 | PATCH | `/channels/{channel_id}` | `update_channel` | Channels | ChannelUpdateRequestBody [json] (optional) | 200: ChannelResponse | P:channel_id:SnowflakeType |  |
| 4 | POST | `/channels/{channel_id}/attachments` | `request_presigned_message_attachment_uploads` | Channels/Messages | PresignedAttachmentUploadRequest [json] | 200: PresignedAttachmentUploadResponse | P:channel_id:SnowflakeType |  |
| 5 | POST | `/channels/{channel_id}/attachments/abort` | `abort_multipart_message_attachment_uploads` | Channels/Messages | AbortMultipartAttachmentUploadRequest [json] | 204: (no body) | P:channel_id:SnowflakeType |  |
| 6 | POST | `/channels/{channel_id}/attachments/complete` | `complete_multipart_message_attachment_uploads` | Channels/Messages | CompleteMultipartAttachmentUploadRequest [json] | 200: CompleteMultipartAttachmentUploadResponse | P:channel_id:SnowflakeType |  |
| 7 | GET | `/channels/{channel_id}/follower-stats` | `get_channel_follower_stats` | Channels |  | 200: ChannelFollowerStatsResponse | P:channel_id:SnowflakeType |  |
| 8 | POST | `/channels/{channel_id}/followers` | `follow_channel` | Channels | ChannelFollowRequest [json] | 200: FollowedChannelResponse | P:channel_id:SnowflakeType |  |
| 9 | GET | `/channels/{channel_id}/messages` | `list_messages` | Channels/Messages |  | 200: MessageListResponse | P:channel_id:SnowflakeType; Q:limit?:string ='50'; Q:before?:SnowflakeType; Q:after?:SnowflakeType; Q:around?:SnowflakeType |  |
| 10 | POST | `/channels/{channel_id}/messages` | `send_message` | Channels/Messages | MessageRequestSchema [json,multipart] | 200: MessageResponseSchema | P:channel_id:SnowflakeType |  |
| 11 | DELETE | `/channels/{channel_id}/messages/ack` | `clear_channel_read_state` | Channels/Messages |  | 204: (no body) | P:channel_id:SnowflakeType |  |
| 12 | POST | `/channels/{channel_id}/messages/bulk-delete` | `bulk_delete_messages` | Channels/Messages | BulkDeleteMessagesRequest [json] | 204: (no body) | P:channel_id:SnowflakeType |  |
| 13 | POST | `/channels/{channel_id}/messages/bulk-delete-mine` | `bulk_delete_my_messages_in_channel` | Channels/Messages | SudoVerificationSchema [json] (optional) | 202: (no body) | P:channel_id:SnowflakeType |  |
| 14 | GET | `/channels/{channel_id}/messages/pins` | `list_pinned_messages` | Channels |  | 200: ChannelPinsResponse | P:channel_id:SnowflakeType; Q:limit?:integer; Q:before?:string |  |
| 15 | POST | `/channels/{channel_id}/messages/purge` | `purge_personal_notes_messages` | Channels/Messages |  | 200: MessagePurgeResponse | P:channel_id:SnowflakeType |  |
| 16 | DELETE | `/channels/{channel_id}/messages/{message_id}` | `delete_message` | Channels/Messages |  | 204: (no body) | P:channel_id:SnowflakeType; P:message_id:SnowflakeType |  |
| 17 | GET | `/channels/{channel_id}/messages/{message_id}` | `get_message` | Channels/Messages |  | 200: MessageResponseSchema | P:channel_id:SnowflakeType; P:message_id:SnowflakeType |  |
| 18 | PATCH | `/channels/{channel_id}/messages/{message_id}` | `edit_message` | Channels/Messages | MessageUpdateRequestSchema [json,multipart] | 200: MessageResponseSchema | P:channel_id:SnowflakeType; P:message_id:SnowflakeType |  |
| 19 | DELETE | `/channels/{channel_id}/messages/{message_id}/attachments/{attachment_id}` | `delete_message_attachment` | Channels/Messages |  | 204: (no body) | P:channel_id:SnowflakeType; P:message_id:SnowflakeType; P:attachment_id:SnowflakeType |  |
| 20 | POST | `/channels/{channel_id}/messages/{message_id}/crosspost` | `crosspost_message` | Channels/Messages |  | 200: MessageResponseSchema | P:channel_id:SnowflakeType; P:message_id:SnowflakeType |  |
| 21 | GET | `/channels/{channel_id}/messages/{message_id}/crosspost-source` | `get_message_crosspost_source` | Channels/Messages |  | 200: CrosspostSourceResponse | P:channel_id:SnowflakeType; P:message_id:SnowflakeType |  |
| 22 | DELETE | `/channels/{channel_id}/messages/{message_id}/reactions` | `remove_all_reactions` | Channels |  | 204: (no body) | P:channel_id:SnowflakeType; P:message_id:SnowflakeType |  |
| 23 | DELETE | `/channels/{channel_id}/messages/{message_id}/reactions/{emoji}` | `remove_all_reactions_for_emoji` | Channels |  | 204: (no body) | P:channel_id:SnowflakeType; P:message_id:SnowflakeType; P:emoji:string |  |
| 24 | GET | `/channels/{channel_id}/messages/{message_id}/reactions/{emoji}` | `list_reaction_users` | Channels |  | 200: ReactionUsersListResponse | P:channel_id:SnowflakeType; P:message_id:SnowflakeType; P:emoji:string; Q:limit?:integer; Q:after?:SnowflakeType |  |
| 25 | DELETE | `/channels/{channel_id}/messages/{message_id}/reactions/{emoji}/@me` | `remove_own_reaction` | Channels |  | 204: (no body) | P:channel_id:SnowflakeType; P:message_id:SnowflakeType; P:emoji:string; Q:session_id?:string |  |
| 26 | PUT | `/channels/{channel_id}/messages/{message_id}/reactions/{emoji}/@me` | `add_reaction` | Channels |  | 204: (no body) | P:channel_id:SnowflakeType; P:message_id:SnowflakeType; P:emoji:string; Q:session_id?:string |  |
| 27 | GET | `/channels/{channel_id}/messages/{message_id}/reactions/{emoji}/users` | `list_reaction_users_v2` | Channels |  | 200: ReactionUsersPageResponse | P:channel_id:SnowflakeType; P:message_id:SnowflakeType; P:emoji:string; Q:limit?:integer; Q:after?:SnowflakeType |  |
| 28 | DELETE | `/channels/{channel_id}/messages/{message_id}/reactions/{emoji}/{target_id}` | `remove_reaction` | Channels |  | 204: (no body) | P:channel_id:SnowflakeType; P:message_id:SnowflakeType; P:emoji:string; P:target_id:SnowflakeType; Q:session_id?:string |  |
| 29 | POST | `/channels/{channel_id}/messages/{message_id}/threads` | `start_thread_from_message` | Channels | StartThreadFromMessageRequest [json] | 201: ThreadChannelResponse | P:channel_id:SnowflakeType; P:message_id:SnowflakeType | exp:channel_threads |
| 30 | DELETE | `/channels/{channel_id}/permissions/{overwrite_id}` | `delete_channel_permission_overwrite` | Channels |  | 204: (no body) | P:channel_id:SnowflakeType; P:overwrite_id:SnowflakeType |  |
| 31 | PUT | `/channels/{channel_id}/permissions/{overwrite_id}` | `set_channel_permission_overwrite` | Channels | PermissionOverwriteCreateRequest [json] | 204: (no body) | P:channel_id:SnowflakeType; P:overwrite_id:SnowflakeType |  |
| 32 | POST | `/channels/{channel_id}/pins/ack` | `acknowledge_pins` | Channels |  | 204: (no body) | P:channel_id:SnowflakeType |  |
| 33 | DELETE | `/channels/{channel_id}/pins/{message_id}` | `unpin_message` | Channels |  | 204: (no body) | P:channel_id:SnowflakeType; P:message_id:SnowflakeType |  |
| 34 | PUT | `/channels/{channel_id}/pins/{message_id}` | `pin_message` | Channels |  | 204: (no body) | P:channel_id:SnowflakeType; P:message_id:SnowflakeType |  |
| 35 | GET | `/channels/{channel_id}/polls/{message_id}/answers/{answer_id}` | `list_poll_answer_voters` | Channels/Messages |  | 200: PollAnswerVotersResponse | P:channel_id:SnowflakeType; P:message_id:SnowflakeType; P:answer_id:Int32Type; Q:limit?:integer; Q:after?:SnowflakeType |  |
| 36 | POST | `/channels/{channel_id}/polls/{message_id}/expire` | `end_poll` | Channels/Messages |  | 200: MessageResponseSchema | P:channel_id:SnowflakeType; P:message_id:SnowflakeType |  |
| 37 | POST | `/channels/{channel_id}/post-data` | `get_channel_post_data` | Channels | ThreadPostDataRequest [json] | 200: ThreadPostDataResponse | P:channel_id:SnowflakeType | exp:channel_threads |
| 38 | DELETE | `/channels/{channel_id}/recipients/{user_id}` | `remove_group_dm_recipient` | Channels | SudoVerificationSchema [json] (optional) | 204: (no body) | P:channel_id:SnowflakeType; P:user_id:SnowflakeType; Q:silent?:string ='false'; Q:delete_messages?:string ='false' |  |
| 39 | PUT | `/channels/{channel_id}/recipients/{user_id}` | `add_group_dm_recipient` | Channels |  | 204: (no body) | P:channel_id:SnowflakeType; P:user_id:SnowflakeType |  |
| 40 | GET | `/channels/{channel_id}/slowmode` | `get_channel_slowmode_state` | Channels |  | 200: ChannelSlowmodeStateResponse | P:channel_id:SnowflakeType |  |
| 41 | POST | `/channels/{channel_id}/tags` | `create_forum_tag` | Channels | ForumTagRequest [json] | 200: ChannelResponse | P:channel_id:SnowflakeType | exp:channel_threads |
| 42 | DELETE | `/channels/{channel_id}/tags/{tag_id}` | `delete_forum_tag` | Channels |  | 200: ChannelResponse | P:channel_id:SnowflakeType; P:tag_id:SnowflakeType | exp:channel_threads |
| 43 | PUT | `/channels/{channel_id}/tags/{tag_id}` | `update_forum_tag` | Channels | ForumTagRequest [json] | 200: ChannelResponse | P:channel_id:SnowflakeType; P:tag_id:SnowflakeType | exp:channel_threads |
| 44 | GET | `/channels/{channel_id}/thread-members` | `list_thread_members` | Channels |  | 200: ThreadMemberListResponse | P:channel_id:SnowflakeType; Q:with_member?:string ='false'; Q:after?:SnowflakeType; Q:limit?:string ='100' | bot-only exp:channel_threads |
| 45 | DELETE | `/channels/{channel_id}/thread-members/@me` | `leave_thread` | Channels |  | 204: (no body) | P:channel_id:SnowflakeType | exp:channel_threads |
| 46 | PUT | `/channels/{channel_id}/thread-members/@me` | `join_thread` | Channels |  | 204: (no body) | P:channel_id:SnowflakeType | exp:channel_threads |
| 47 | DELETE | `/channels/{channel_id}/thread-members/{user_id}` | `remove_thread_member` | Channels |  | 204: (no body) | P:channel_id:SnowflakeType; P:user_id:SnowflakeType | exp:channel_threads |
| 48 | GET | `/channels/{channel_id}/thread-members/{user_id}` | `get_thread_member` | Channels |  | 200: ThreadMemberResponse | P:channel_id:SnowflakeType; P:user_id:SnowflakeType; Q:with_member?:string ='false' | bot-only exp:channel_threads |
| 49 | PUT | `/channels/{channel_id}/thread-members/{user_id}` | `add_thread_member` | Channels |  | 204: (no body) | P:channel_id:SnowflakeType; P:user_id:SnowflakeType | exp:channel_threads |
| 50 | POST | `/channels/{channel_id}/threads` | `start_thread` | Channels | StartThreadMultipartRequest / StartThreadRequestBody [json,multipart] | 201: StartForumThreadResponse | P:channel_id:SnowflakeType | exp:channel_threads |
| 51 | GET | `/channels/{channel_id}/threads/archived/private` | `list_private_archived_threads` | Channels |  | 200: ArchivedThreadsResponse | P:channel_id:SnowflakeType; Q:before?:string; Q:limit?:string ='50' | exp:channel_threads |
| 52 | GET | `/channels/{channel_id}/threads/archived/public` | `list_public_archived_threads` | Channels |  | 200: ArchivedThreadsResponse | P:channel_id:SnowflakeType; Q:before?:string; Q:limit?:string ='50' | exp:channel_threads |
| 53 | GET | `/channels/{channel_id}/threads/search` | `search_threads` | Channels |  | 200: ThreadSearchResult; 202: SearchIndexNotReadyResponse | P:channel_id:SnowflakeType; Q:name?:string; Q:slop?:string ='2'; Q:tag?:SnowflakeType[]; Q:tag_setting?:ForumTagSettingSchema; Q:archived?:string; Q:sort_by?:ThreadSearchSortBySchema ='last_message_time'; Q:sort_order?:ThreadSearchSortOrderSchema ='desc'; Q:limit?:string ='25'; Q:offset?:string ='0'; Q:max_id?:SnowflakeType; Q:min_id?:SnowflakeType | exp:channel_threads |
| 54 | POST | `/channels/{channel_id}/typing` | `indicate_typing` | Channels/Messages |  | 200: (TypingCooldownResponse \| null); 204: (no body) | P:channel_id:SnowflakeType |  |
| 55 | GET | `/channels/{channel_id}/users/@me/threads/archived/private` | `list_joined_private_archived_threads` | Channels |  | 200: ArchivedThreadsResponse | P:channel_id:SnowflakeType; Q:before?:SnowflakeType; Q:limit?:string ='50' | exp:channel_threads |
| 56 | GET | `/guilds/{guild_id}/threads/active` | `list_guild_active_threads` | Channels |  | 200: ActiveThreadsResponse | P:guild_id:SnowflakeType | bot-only exp:channel_threads |
| 57 | POST | `/stage-instances` | `create_stage_instance` | Channels | StageInstanceCreateRequest [json] | 200: StageInstanceResponse |  |  |
| 58 | DELETE | `/stage-instances/{channel_id}` | `delete_stage_instance` | Channels |  | 204: (no body) | P:channel_id:SnowflakeType; Q:disconnect_all?:string ='false' |  |
| 59 | GET | `/stage-instances/{channel_id}` | `get_stage_instance` | Channels |  | 200: StageInstanceResponse | P:channel_id:SnowflakeType |  |
| 60 | PATCH | `/stage-instances/{channel_id}` | `update_stage_instance` | Channels | StageInstanceUpdateRequest [json] (optional) | 200: StageInstanceResponse | P:channel_id:SnowflakeType |  |
| 61 | GET | `/discovery/categories` | `list_discovery_categories` | Discovery |  | 200: DiscoveryCategoryListResponse |  |  |
| 62 | GET | `/discovery/guilds` | `search_discovery_guilds` | Discovery |  | 200: DiscoveryGuildListResponse | Q:query?:string; Q:category?:integer; Q:language?:string; Q:tag?:string; Q:sort_by?:string enum[3]; Q:limit?:integer =24; Q:offset?:integer =0 |  |
| 63 | DELETE | `/guilds/{guild_id}/discovery` | `withdraw_discovery_application` | Discovery |  | 204: (no body) | P:guild_id:SnowflakeType |  |
| 64 | GET | `/guilds/{guild_id}/discovery` | `get_discovery_status` | Discovery |  | 200: DiscoveryStatusResponse | P:guild_id:SnowflakeType |  |
| 65 | PATCH | `/guilds/{guild_id}/discovery` | `edit_discovery_application` | Discovery | DiscoveryApplicationPatchRequest [json] (optional) | 200: DiscoveryApplicationResponse | P:guild_id:SnowflakeType |  |
| 66 | POST | `/guilds/{guild_id}/discovery` | `apply_for_discovery` | Discovery | DiscoveryApplicationRequest [json] | 200: DiscoveryApplicationResponse | P:guild_id:SnowflakeType |  |
| 67 | GET | `/emojis/{emoji_id}/metadata` | `get_emoji_metadata` | Emojis |  | 200: GuildEmojiMetadataResponse | P:emoji_id:SnowflakeType |  |
| 68 | GET | `/emojis/{emoji_id}/source` | `get_emoji_source` | Emojis |  | 200: GuildExpressionSourceGuildResponse | P:emoji_id:SnowflakeType |  |
| 69 | GET | `/experiments` | `get_experiments` | Experiments |  | 200: ExperimentAssignmentsResponse |  |  |
| 70 | GET | `/gateway/bot` | `get_gateway_bot` | Gateway |  | 200: GatewayBotResponse |  | no-auth |
| 71 | GET | `/guilds/{guild_id}` | `get_guild` | Guilds |  | 200: GuildResponse | P:guild_id:SnowflakeType |  |
| 72 | PATCH | `/guilds/{guild_id}` | `update_guild` | Guilds | GuildUpdateRequest [json] (optional) | 200: GuildResponse | P:guild_id:SnowflakeType |  |
| 73 | GET | `/guilds/{guild_id}/audit-logs` | `list_guild_audit_logs` | Guilds |  | 200: GuildAuditLogListResponse | P:guild_id:SnowflakeType; Q:limit?:Int32Type; Q:before?:SnowflakeType; Q:after?:SnowflakeType; Q:user_id?:SnowflakeType; Q:action_type?:AuditLogActionTypeInput |  |
| 74 | GET | `/guilds/{guild_id}/bans` | `list_guild_bans` | Guilds |  | 200: GuildBanListResponse | P:guild_id:SnowflakeType |  |
| 75 | DELETE | `/guilds/{guild_id}/bans/{user_id}` | `unban_guild_member` | Guilds |  | 204: (no body) | P:guild_id:SnowflakeType; P:user_id:SnowflakeType |  |
| 76 | GET | `/guilds/{guild_id}/bans/{user_id}` | `get_guild_ban` | Guilds |  | 200: GuildBanResponse | P:guild_id:SnowflakeType; P:user_id:SnowflakeType |  |
| 77 | PUT | `/guilds/{guild_id}/bans/{user_id}` | `ban_guild_member` | Guilds | GuildBanCreateRequest [json] (optional) | 204: (no body) | P:guild_id:SnowflakeType; P:user_id:SnowflakeType |  |
| 78 | GET | `/guilds/{guild_id}/channels` | `list_guild_channels` | Guilds |  | 200: ChannelListResponse | P:guild_id:SnowflakeType |  |
| 79 | PATCH | `/guilds/{guild_id}/channels` | `update_guild_channel_positions` | Guilds | ChannelPositionUpdateRequest [json] | 204: (no body) | P:guild_id:SnowflakeType |  |
| 80 | POST | `/guilds/{guild_id}/channels` | `create_guild_channel` | Guilds | ChannelCreateRequest [json] | 200: ChannelResponse | P:guild_id:SnowflakeType |  |
| 81 | POST | `/guilds/{guild_id}/delete` | `delete_guild` | Guilds | GuildDeleteRequest [json] (optional) | 204: (no body) | P:guild_id:SnowflakeType |  |
| 82 | GET | `/guilds/{guild_id}/emojis` | `list_guild_emojis` | Guilds |  | 200: GuildEmojiWithUserListResponse | P:guild_id:SnowflakeType |  |
| 83 | POST | `/guilds/{guild_id}/emojis` | `create_guild_emoji` | Guilds | GuildEmojiCreateRequest [json] | 200: GuildEmojiResponse | P:guild_id:SnowflakeType |  |
| 84 | POST | `/guilds/{guild_id}/emojis/bulk` | `bulk_create_guild_emojis` | Guilds | GuildEmojiBulkCreateRequest [json] | 200: GuildEmojiBulkCreateResponse | P:guild_id:SnowflakeType |  |
| 85 | POST | `/guilds/{guild_id}/emojis/clone` | `clone_guild_emoji` | Guilds | GuildEmojiCloneRequest [json] | 200: GuildEmojiResponse | P:guild_id:SnowflakeType |  |
| 86 | DELETE | `/guilds/{guild_id}/emojis/{emoji_id}` | `delete_guild_emoji` | Guilds |  | 204: (no body) | P:guild_id:SnowflakeType; P:emoji_id:SnowflakeType; Q:purge?:string ='false' |  |
| 87 | PATCH | `/guilds/{guild_id}/emojis/{emoji_id}` | `update_guild_emoji` | Guilds | GuildEmojiUpdateRequest [json] | 200: GuildEmojiResponse | P:guild_id:SnowflakeType; P:emoji_id:SnowflakeType |  |
| 88 | GET | `/guilds/{guild_id}/members` | `list_guild_members` | Guilds |  | 200: GuildMemberListResponse | P:guild_id:SnowflakeType; Q:limit?:integer =1; Q:after?:SnowflakeType |  |
| 89 | POST | `/guilds/{guild_id}/members-search` | `search_guild_members` | Guilds | GuildMemberSearchRequest [json] (optional) | 200: GuildMemberSearchResponse | P:guild_id:SnowflakeType |  |
| 90 | GET | `/guilds/{guild_id}/members/@me` | `get_current_guild_member` | Guilds |  | 200: GuildMemberResponse | P:guild_id:SnowflakeType |  |
| 91 | PATCH | `/guilds/{guild_id}/members/@me` | `update_current_guild_member` | Guilds | MyGuildMemberUpdateRequest [json] (optional) | 200: GuildMemberResponse | P:guild_id:SnowflakeType |  |
| 92 | DELETE | `/guilds/{guild_id}/members/@me/roles/{role_id}` | `remove_current_guild_member_role` | Guilds |  | 204: (no body) | P:guild_id:SnowflakeType; P:role_id:SnowflakeType |  |
| 93 | PUT | `/guilds/{guild_id}/members/@me/roles/{role_id}` | `add_current_guild_member_role` | Guilds |  | 204: (no body) | P:guild_id:SnowflakeType; P:role_id:SnowflakeType |  |
| 94 | DELETE | `/guilds/{guild_id}/members/{user_id}` | `remove_guild_member` | Guilds |  | 204: (no body) | P:guild_id:SnowflakeType; P:user_id:SnowflakeType |  |
| 95 | GET | `/guilds/{guild_id}/members/{user_id}` | `get_guild_member` | Guilds |  | 200: GuildMemberResponse | P:guild_id:SnowflakeType; P:user_id:SnowflakeType |  |
| 96 | PATCH | `/guilds/{guild_id}/members/{user_id}` | `update_guild_member` | Guilds | GuildMemberUpdateRequest [json] (optional) | 200: GuildMemberResponse | P:guild_id:SnowflakeType; P:user_id:SnowflakeType |  |
| 97 | DELETE | `/guilds/{guild_id}/members/{user_id}/roles/{role_id}` | `remove_guild_member_role` | Guilds |  | 204: (no body) | P:guild_id:SnowflakeType; P:role_id:SnowflakeType; P:user_id:SnowflakeType |  |
| 98 | PUT | `/guilds/{guild_id}/members/{user_id}/roles/{role_id}` | `add_guild_member_role` | Guilds |  | 204: (no body) | P:guild_id:SnowflakeType; P:role_id:SnowflakeType; P:user_id:SnowflakeType |  |
| 99 | GET | `/guilds/{guild_id}/roles` | `list_guild_roles` | Guilds |  | 200: GuildRoleListResponse | P:guild_id:SnowflakeType |  |
| 100 | PATCH | `/guilds/{guild_id}/roles` | `update_guild_role_positions` | Guilds | GuildRolePositionsRequest [json] | 204: (no body) | P:guild_id:SnowflakeType |  |
| 101 | POST | `/guilds/{guild_id}/roles` | `create_guild_role` | Guilds | GuildRoleCreateRequest [json] | 200: GuildRoleResponse | P:guild_id:SnowflakeType |  |
| 102 | DELETE | `/guilds/{guild_id}/roles/hoist-positions` | `reset_role_hoist_positions` | Guilds |  | 204: (no body) | P:guild_id:SnowflakeType |  |
| 103 | PATCH | `/guilds/{guild_id}/roles/hoist-positions` | `update_role_hoist_positions` | Guilds | GuildRoleHoistPositionsRequest [json] | 204: (no body) | P:guild_id:SnowflakeType |  |
| 104 | DELETE | `/guilds/{guild_id}/roles/{role_id}` | `delete_guild_role` | Guilds |  | 204: (no body) | P:guild_id:SnowflakeType; P:role_id:SnowflakeType |  |
| 105 | PATCH | `/guilds/{guild_id}/roles/{role_id}` | `update_guild_role` | Guilds | GuildRoleUpdateRequest [json] (optional) | 200: GuildRoleResponse | P:guild_id:SnowflakeType; P:role_id:SnowflakeType |  |
| 106 | PUT | `/guilds/{guild_id}/self-assignable-roles` | `update_guild_self_assignable_roles` | Guilds | GuildSelfAssignableRoleSectionsUpdateRequest [json] | 200: GuildSelfAssignableRoleSectionListResponse | P:guild_id:SnowflakeType |  |
| 107 | GET | `/guilds/{guild_id}/stickers` | `list_guild_stickers` | Guilds |  | 200: GuildStickerWithUserListResponse | P:guild_id:SnowflakeType |  |
| 108 | POST | `/guilds/{guild_id}/stickers` | `create_guild_sticker` | Guilds | GuildStickerCreateRequest [json] | 200: GuildStickerResponse | P:guild_id:SnowflakeType |  |
| 109 | POST | `/guilds/{guild_id}/stickers/bulk` | `bulk_create_guild_stickers` | Guilds | GuildStickerBulkCreateRequest [json] | 200: GuildStickerBulkCreateResponse | P:guild_id:SnowflakeType |  |
| 110 | POST | `/guilds/{guild_id}/stickers/clone` | `clone_guild_sticker` | Guilds | GuildStickerCloneRequest [json] | 200: GuildStickerResponse | P:guild_id:SnowflakeType |  |
| 111 | DELETE | `/guilds/{guild_id}/stickers/{sticker_id}` | `delete_guild_sticker` | Guilds |  | 204: (no body) | P:guild_id:SnowflakeType; P:sticker_id:SnowflakeType; Q:purge?:string ='false' |  |
| 112 | PATCH | `/guilds/{guild_id}/stickers/{sticker_id}` | `update_guild_sticker` | Guilds | GuildStickerUpdateRequest [json] | 200: GuildStickerResponse | P:guild_id:SnowflakeType; P:sticker_id:SnowflakeType |  |
| 113 | POST | `/guilds/{guild_id}/transfer-ownership` | `transfer_guild_ownership` | Guilds | GuildTransferOwnershipWithVerificationRequest [json] | 200: GuildResponse | P:guild_id:SnowflakeType |  |
| 114 | GET | `/guilds/{guild_id}/vanity-url` | `get_guild_vanity_url` | Guilds |  | 200: GuildVanityURLResponse | P:guild_id:SnowflakeType |  |
| 115 | PATCH | `/guilds/{guild_id}/vanity-url` | `update_guild_vanity_url` | Guilds | GuildVanityURLUpdateRequest [json] (optional) | 200: GuildVanityURLUpdateResponse | P:guild_id:SnowflakeType |  |
| 116 | GET | `/guilds/{guild_id}/voice-states/@me` | `get_current_user_voice_state` | Guilds |  | 200: VoiceStateResponse | P:guild_id:SnowflakeType |  |
| 117 | PATCH | `/guilds/{guild_id}/voice-states/@me` | `update_current_user_voice_state` | Guilds | VoiceStateUpdateSelfRequest [json] | 204: (no body) | P:guild_id:SnowflakeType |  |
| 118 | GET | `/guilds/{guild_id}/voice-states/{user_id}` | `get_user_voice_state` | Guilds |  | 200: VoiceStateResponse | P:guild_id:SnowflakeType; P:user_id:SnowflakeType |  |
| 119 | PATCH | `/guilds/{guild_id}/voice-states/{user_id}` | `update_user_voice_state` | Guilds | VoiceStateUpdateUserRequest [json] | 204: (no body) | P:guild_id:SnowflakeType; P:user_id:SnowflakeType |  |
| 120 | GET | `/users/@me/guilds` | `list_guilds` | Guilds |  | 200: GuildListResponse | Q:before?:SnowflakeType; Q:after?:SnowflakeType; Q:limit?:integer =200; Q:with_counts?:string ='false' |  |
| 121 | DELETE | `/users/@me/guilds/{guild_id}` | `leave_guild` | Guilds | SudoVerificationSchema [json] (optional) | 204: (no body) | P:guild_id:SnowflakeType; Q:delete_messages?:string ='false' |  |
| 122 | POST | `/users/@me/guilds/{guild_id}/messages/bulk-delete-mine` | `bulk_delete_my_messages_in_guild` | Guilds | SudoVerificationSchema [json] (optional) | 202: (no body) | P:guild_id:SnowflakeType |  |
| 123 | GET | `/.well-known/fluxer` | `get_well_known_fluxer` | Instance |  | 200: WellKnownFluxerResponse |  | no-auth |
| 124 | GET | `/instance/badges` | `list_instance_badges` | Instance |  | 200: InstanceBadgesResponse | Q:ids?:string; Q:after?:CustomBadgeCursorType; Q:limit?:string ='100'; Q:version?:string | no-auth |
| 125 | GET | `/channels/{channel_id}/invites` | `list_channel_invites` | Invites |  | 200: InviteMetadataListResponse | P:channel_id:SnowflakeType |  |
| 126 | POST | `/channels/{channel_id}/invites` | `create_channel_invite` | Invites | ChannelInviteCreateRequest [json] (optional) | 200: InviteMetadataResponseSchema | P:channel_id:SnowflakeType |  |
| 127 | GET | `/guilds/{guild_id}/invites` | `list_guild_invites` | Invites |  | 200: InviteMetadataListResponse | P:guild_id:SnowflakeType |  |
| 128 | DELETE | `/invites/{invite_code}` | `delete_invite` | Invites |  | 204: (no body) | P:invite_code:string |  |
| 129 | POST | `/attachments/refresh-urls` | `refresh_attachment_urls` | Messages | RefreshAttachmentUrlsRequest [json] | 200: RefreshAttachmentUrlsResponse |  |  |
| 130 | GET | `/applications/@me` | `get_current_user_applications` | OAuth2 |  | 200: ApplicationsMeResponse |  | bot-only |
| 131 | GET | `/oauth2/applications/@me` | `get_oauth_applications_me` | OAuth2 |  | 200: OAuth2ApplicationsMeResponse |  |  |
| 132 | POST | `/search/messages` | `search_messages` | Search | GlobalSearchMessagesRequest [json] (optional) | 200: MessageSearchResponse |  |  |
| 133 | GET | `/stickers/{sticker_id}/metadata` | `get_sticker_metadata` | Stickers |  | 200: GuildStickerMetadataResponse | P:sticker_id:SnowflakeType |  |
| 134 | GET | `/stickers/{sticker_id}/source` | `get_sticker_source` | Stickers |  | 200: GuildExpressionSourceGuildResponse | P:sticker_id:SnowflakeType |  |
| 135 | GET | `/users/@me` | `get_current_user` | Users |  | 200: UserPrivateResponse |  |  |
| 136 | GET | `/users/@me/channels` | `list_private_channels` | Users |  | 200: ChannelListResponse |  |  |
| 137 | POST | `/users/@me/channels` | `create_private_channel` | Users | CreatePrivateChannelRequest [json] | 200: ChannelResponse |  |  |
| 138 | POST | `/users/@me/channels/messages/preload` | `preload_messages_for_channels_alt` | Users | PreloadMessagesRequest [json] | 200: PreloadMessagesResponse |  |  |
| 139 | DELETE | `/users/@me/channels/{channel_id}/pin` | `unpin_direct_message_channel` | Users |  | 204: (no body) | P:channel_id:SnowflakeType |  |
| 140 | PUT | `/users/@me/channels/{channel_id}/pin` | `pin_direct_message_channel` | Users |  | 204: (no body) | P:channel_id:SnowflakeType |  |
| 141 | POST | `/users/@me/preload-messages` | `preload_messages_for_channels` | Users | PreloadMessagesRequest [json] | 200: PreloadMessagesResponse |  |  |
| 142 | GET | `/users/check-tag` | `check_username_tag_availability` | Users |  | 200: UserTagCheckResponse | Q:username:UsernameType; Q:discriminator:DiscriminatorType |  |
| 143 | GET | `/users/{target_id}/profile` | `get_user_profile` | Users |  | 200: UserProfileFullResponse | P:target_id:SnowflakeType; Q:guild_id?:SnowflakeType; Q:with_mutual_friends?:string ='false'; Q:with_mutual_guilds?:string ='false' |  |
| 144 | GET | `/users/{user_id}` | `get_user_by_id` | Users |  | 200: UserPartialResponse | P:user_id:SnowflakeType |  |
| 145 | GET | `/channels/{channel_id}/webhooks` | `list_channel_webhooks` | Webhooks |  | 200: WebhookListResponse | P:channel_id:SnowflakeType |  |
| 146 | POST | `/channels/{channel_id}/webhooks` | `create_webhook` | Webhooks | WebhookCreateRequest [json] | 200: WebhookCreateResponse | P:channel_id:SnowflakeType |  |
| 147 | GET | `/guilds/{guild_id}/webhooks` | `list_guild_webhooks` | Webhooks |  | 200: WebhookListResponse | P:guild_id:SnowflakeType |  |
| 148 | DELETE | `/webhooks/{webhook_id}` | `delete_webhook` | Webhooks |  | 204: (no body) | P:webhook_id:SnowflakeType |  |
| 149 | GET | `/webhooks/{webhook_id}` | `get_webhook` | Webhooks |  | 200: WebhookResponse | P:webhook_id:SnowflakeType |  |
| 150 | PATCH | `/webhooks/{webhook_id}` | `update_webhook` | Webhooks | WebhookUpdateRequest [json] (optional) | 200: WebhookResponse | P:webhook_id:SnowflakeType |  |
| 151 | DELETE | `/webhooks/{webhook_id}/{token}` | `delete_webhook_with_token` | Webhooks |  | 204: (no body) | P:webhook_id:SnowflakeType; P:token:string | no-auth |
| 152 | GET | `/webhooks/{webhook_id}/{token}` | `get_webhook_with_token` | Webhooks |  | 200: WebhookTokenResponse | P:webhook_id:SnowflakeType; P:token:string | no-auth |
| 153 | PATCH | `/webhooks/{webhook_id}/{token}` | `update_webhook_with_token` | Webhooks | WebhookTokenUpdateRequest [json] (optional) | 200: WebhookTokenResponse | P:webhook_id:SnowflakeType; P:token:string | no-auth |
| 154 | POST | `/webhooks/{webhook_id}/{token}` | `execute_webhook` | Webhooks | WebhookMessageRequest / WebhookMultipartMessageRequest [json,multipart] | 200: MessageResponseSchema | P:webhook_id:SnowflakeType; P:token:string; Q:wait?:string ='false'; Q:thread_id?:(string \| null) | no-auth |
| 155 | DELETE | `/webhooks/{webhook_id}/{token}/messages/{message_id}` | `delete_webhook_message` | Webhooks |  | 204: (no body) | P:webhook_id:SnowflakeType; P:token:string; P:message_id:SnowflakeType; Q:thread_id?:(string \| null) | no-auth |
| 156 | GET | `/webhooks/{webhook_id}/{token}/messages/{message_id}` | `get_webhook_message` | Webhooks |  | 200: MessageResponseSchema | P:webhook_id:SnowflakeType; P:token:string; P:message_id:SnowflakeType; Q:thread_id?:(string \| null) | no-auth |
| 157 | PATCH | `/webhooks/{webhook_id}/{token}/messages/{message_id}` | `edit_webhook_message` | Webhooks | WebhookMessageEditRequest [json] (optional) | 200: MessageResponseSchema | P:webhook_id:SnowflakeType; P:token:string; P:message_id:SnowflakeType; Q:thread_id?:(string \| null) | no-auth |

## 3. Schema closure (319 schemas)

The closure is the transitive `$ref` closure from in-scope parameters, request bodies, and *all* responses. The full list is in `closure-schemas.json`. There are **no reference cycles** (0 self-references, 0 SCCs). The only conceptually recursive type (message → referenced message) was flattened into inline copies.

### 3.1 Top-level schema kinds

| Top-level kind | Count | Examples |
|---|---|---|
| object | 200 | AbortMultipartAttachmentUploadRequest, ActiveThreadsResponse, AllowedMentionsRequest, ApplicationResponse, ApplicationsMeResponse, ArchivedThreadsResponse |
| enum-integer | 33 | AuditLogActionType, AuditLogActionTypeInput, AuthenticatorType, ChannelOverwriteType, ChannelType, ContentWarningLevel |
| enum-string | 24 | AccountIdentityLockReasonSchema, AccountIdentityModeSchema, AccountTierSchema, AccountVerificationNeedSchema, CaptchaProviderSchema, ConnectionType |
| array-alias | 21 | ApplicationListResponse, ChannelListResponse, ChannelPositionUpdateRequest, CustomBadgeIdListResponse, DiscoveryCategoryListResponse, GuildBanListResponse |
| bitflags-integer | 10 | BotFlags, ConnectionVisibilityFlags, EmbedMediaFlags, GuildMemberProfileFlags, GuildOperations, MessageAttachmentFlags |
| primitive-alias:string | 8 | Base64ImageType, CustomBadgeCursorType, CustomBadgePositionType, GuildFeatureSchema, HexString16Type, MessageContentRequest |
| union-of-refs | 6 | ChannelCreateRequest, InviteMetadataResponseSchema, OAuth2ApplicationsMeResponse, PresignedAttachmentUploadResponseItem, StartThreadRequestBody, ThreadSearchResult |
| union-other | 4 | ChannelUpdateRequestBody, MessageNonceRequest, MessageSearchResponse, UnsignedInt64Type |
| nullable-alias | 3 | RichEmbedAuthorRequest, RichEmbedFooterRequest, RichEmbedMediaRequest |
| map/free-object | 2 | ChannelNicknameOverrides, PreloadMessagesResponse |
| primitive-alias:integer | 2 | ColorType, NonNegativeSafeIntegerType |
| primitive-alias:integer(int32) | 2 | Int32Type, SignedInt32Type |
| type-array:string\|number | 1 | DiscriminatorType |
| bitflags-string | 1 | Permissions |
| primitive-alias:string(snowflake) | 1 | SnowflakeStringType |
| snowflake-alias | 1 | SnowflakeType |

What to do with each kind:
- **object** (200): `sealed record`.
- **enum-*** (57): C# enums or extensible structs.
- **array-alias** (21, e.g. `MessageListResponse = MessageResponseSchema[]`): *erase* to `IReadOnlyList<T>`. Do not emit a type.
- **primitive aliases** (`Int32Type`, `SignedInt32Type`, `ColorType`, `NonNegativeSafeIntegerType`, `Base64ImageType`, `UsernameType`, `PasswordType`, `HexString16Type`, `CustomBadge*Type`, `MessageContentRequest`, `GuildFeatureSchema`): erase to the primitive, except `GuildFeatureSchema`, which becomes an extensible string struct.
- **nullable-alias** (3, `RichEmbed{Author,Footer,Media}Request = anyOf[object, null]`): emit the inner object under the alias name and treat references to it as nullable.

### 3.2 Objects

| Aspect | Finding |
|---|---|
| `required` | Present on most objects. 1 response object has no `required` (`TypingCooldownResponse`). The response closure has 544 required non-null, 108 required nullable, 263 optional nullable, and 218 optional non-null properties |
| `additionalProperties` | See the table below. 169 closed (`false`), 114 absent, 7 `{}` (open: `Error`, `ThrottledError`, …), 8 typed maps |
| nullable via `type: [x, "null"]` | 287 nodes (`["string","null"]` 246, `["boolean","null"]` 41) |
| nullable via `anyOf[…, null]` | 432 nodes (see §3.3) |
| `nullable: true` (3.0 leftover) | **0** |
| `propertyNames` | 9 (maps keyed by user/channel id) |
| `readOnly` / `writeOnly` / `deprecated` in schemas | **0 / 0 / 0** |
| `allOf` / `not` / `if` / `prefixItems` / `discriminator` | **0** |

| additionalProperties on object nodes | Count | Examples |
|---|---|---|
| `false` | 169 | `ActiveThreadsResponse`, `ApplicationResponse`, `ApplicationResponse.bot` |
| `absent` | 114 | `AbortMultipartAttachmentUploadRequest`, `AllowedMentionsRequest`, `BulkDeleteMessagesRequest` |
| `{}` | 7 | `Error`, `ThrottledError`, `UserPrivateResponse.extensions{additionalProperties}` |
| `map typed:string` | 3 | `ChannelResponse.nicks`, `StartForumThreadResponse.nicks`, `ThreadChannelResponse.nicks` |
| `map typed:string\|null` | 1 | `ChannelNicknameOverrides` |
| `map typed:(MessageResponseSchema \| null)` | 1 | `PreloadMessagesResponse` |
| `map typed:ThreadPostDataEntryResponse` | 1 | `ThreadPostDataResponse.threads` |
| `map typed:object` | 1 | `UserPrivateResponse.extensions` |
| `map typed:number` | 1 | `WellKnownFluxerResponse.limits.rules[].overrides` |

| `type` array | Occurrences | Examples |
|---|---|---|
| `["string", "null"]` | 246 | `ApplicationResponse.bot.avatar`, `ApplicationResponse.bot.banner`, `ApplicationResponse.bot.bio` |
| `["boolean", "null"]` | 41 | `ChannelInviteCreateRequest.unique`, `ChannelInviteCreateRequest.temporary`, `ChannelResponse.nsfw_override` |
| `["string", "number"]` | 1 | `DiscriminatorType` |

Example: an object with both nullable styles, and `$ref` with a sibling `default` (`MessageRequestSchema`, abridged):
```json
"content":   { "anyOf": [ { "$ref": "#/components/schemas/MessageContentRequest" }, { "type": "null" } ] },
"flags":     { "default": 0, "$ref": "#/components/schemas/MessageFlags", "description": "Message flags bitfield" },
"nonce":     { "$ref": "#/components/schemas/MessageNonceRequest" },
"sticker_ids": { "anyOf": [ { "maxItems": 3, "type": "array",
                 "items": { "$ref": "#/components/schemas/SnowflakeType" } }, { "type": "null" } ] },
"tts":       { "type": "boolean" }
```
(`MessageRequestSchema` has no `required` array, so every property is optional.)

Example of a typed map with `propertyNames` (`ChannelNicknameOverrides`):
```json
{ "type": "object", "propertyNames": { "type": "string", "description": "User ID" },
  "additionalProperties": { "type": ["string", "null"], "description": "Nickname or null to clear" } }
```
→ `IReadOnlyDictionary<Snowflake, string?>` (key type through config). Other maps: `PreloadMessagesResponse` = `map<channelId, MessageResponseSchema | null>`, `ThreadPostDataResponse.threads` = `map<string, ThreadPostDataEntryResponse>`, `UserPrivateResponse.extensions` = `map<string, object{}>`, `WellKnownFluxerResponse.limits.rules[].overrides` = `map<string, number>`.

`$ref` siblings are legal in 3.1 and common here:

| $ref sibling keywords | Count | Examples |
|---|---|---|
| `description` | 351 | `ApplicationResponse.id`, `ApplicationResponse.bot.id`, `ApplicationsMeResponse.id` |
| `maximum` | 9 | `ChannelUpdateForumRequestBody.default_thread_rate_limit_per_user/anyOf[0]`, `ChannelUpdateMediaRequestBody.default_thread_rate_limit_per_user/anyOf[0]`, `ChannelUpdatePrivateThreadRequestBody.rate_limit_per_user/anyOf[0]` |
| `default,description` | 8 | `ForumThreadMessageRequest.flags`, `GlobalSearchMessagesRequest.sort_by`, `GlobalSearchMessagesRequest.sort_order` |
| `description,properties` | 4 | `CrosspostSourceResponse.guild`, `GuildInviteMetadataResponse.guild`, `StartForumThreadRequest.message` |
| `description,maximum` | 3 | `StartForumThreadRequest.rate_limit_per_user`, `StartThreadFromMessageRequest.rate_limit_per_user`, `StartThreadRequest.rate_limit_per_user` |

**Trap:** `GuildInviteMetadataResponse.guild`, `CrosspostSourceResponse.guild`, and `StartForumThreadRequest.message` have `$ref` **and** a full copy of the target's `properties` (identical sets). Rule: when `$ref` is present, ignore sibling `properties`, but keep `description`, `default`, and `maximum` as metadata.

### 3.3 `anyOf` / `oneOf` patterns

There are 465 `anyOf` and 2 `oneOf` keywords in the closure, and 0 `allOf`.

| Union signature (variant kinds) | Occurrences | Examples |
|---|---|---|
| `anyOf[ref, null]` | 208 | `AuditLogWebhookResponse.guild_id`, `AuditLogWebhookResponse.channel_id`, `ChannelPinResponse.message.webhook_id` |
| `anyOf[integer, null]` | 70 | `ChannelInviteCreateRequest.max_uses`, `ChannelInviteCreateRequest.max_age`, `ChannelUpdateForumRequestBody.bitrate` |
| `anyOf[SnowflakeRef, null]` | 39 | `ChannelPositionUpdateRequest[].parent_id`, `ChannelPositionUpdateRequest[].preceding_sibling_id`, `ChannelUpdateForumRequestBody.parent_id` |
| `anyOf[array, null]` | 36 | `ChannelPinResponse.message.mention_channels`, `ChannelPinResponse.message.users`, `ChannelPinResponse.message.embeds` |
| `anyOf[string(date-time), null]` | 25 | `ChannelPinResponse.message.edited_timestamp`, `ChannelPinResponse.message.call/anyOf[0].ended_timestamp`, `ChannelResponse.last_pin_timestamp` |
| `anyOf[string, null]` | 24 | `ChannelResponse.content_warning_text`, `ChannelUpdateForumRequestBody.content_warning_text`, `ChannelUpdateMediaRequestBody.content_warning_text` |
| `anyOf[inline-object, null]` | 15 | `ChannelPinResponse.message.message_reference`, `ChannelPinResponse.message.call`, `MessageResponseSchema.message_reference` |
| `anyOf[string(uri), null]` | 12 | `ChannelResponse.url`, `EmbedAuthorResponse.url`, `EmbedAuthorResponse.icon_url` |
| `anyOf[ref, ref]` | 7 | `ForumThreadMessageRequest.attachments[]`, `InviteMetadataResponseSchema`, `MessageRequestSchema.attachments[]` |
| `anyOf[string, integer]` | 4 | `MessageNonceRequest`, `RichEmbedRequest.timestamp/anyOf[0]`, `SnowflakeType` |
| `anyOf[string, number, boolean, array, array, inline-object, null]` | 2 | `AuditLogChangeSchema.old_value`, `AuditLogChangeSchema.new_value` |
| `anyOf[const, const]` | 2 | `ChannelUpdateRequestBody/anyOf[0].type`, `ChannelUpdateRequestBody/anyOf[1].type` |
| `anyOf[ref, SnowflakeRef]` | 2 | `ClientAttachmentReferenceRequest.id`, `MessageUpdateRequestSchema.message_snapshots[].attachments[].id` |
| `oneOf[ref, ref, ref, ref, ref, ref, ref, ref]` | 1 | `ChannelCreateRequest` |
| `anyOf[inline-object, inline-object, inline-object, inline-object, inline-object, inline-object, inline-object, ref, ref, ref, ref, ref]` | 1 | `ChannelUpdateRequestBody` |
| `anyOf[string-enum, null]` | 1 | `InstanceSetupSchema.install_method` |
| `anyOf[ref, inline-object]` | 1 | `MessageSearchResponse` |
| `oneOf[ref, ref]` | 1 | `PresignedAttachmentUploadResponseItem` |
| `anyOf[number, null]` | 1 | `ProfileBadgeResponse.aspect_ratio` |
| `anyOf[nested-union, null]` | 1 | `RichEmbedRequest.timestamp` |
| `anyOf[SnowflakeRef, ref]` | 1 | `WebhookMultipartMessageRequest.attachments[].id` |

Classification:

| Class | Occurrences | C# mapping |
|---|---|---|
| `anyOf[X, null]` (ref, primitive, array, inline object, date-time, uri, enum, nested union) | 432 | `X?` |
| `anyOf[string, integer]`: `SnowflakeType` (`format: snowflake`), `UnsignedInt64Type` (`format: int64`), `MessageNonceRequest`, `RichEmbedRequest.timestamp` (string \| integer \| null) | 4 | `Snowflake`, `ulong`/`Permissions`, a `Nonce` struct (string or long), `DateTimeOffset?` with a lenient converter |
| `anyOf[Int32Type, SnowflakeType]` (attachment `id` in edit/webhook attachments: new upload index or existing id) | 3 | `AttachmentRef` struct, or `JsonElement` |
| `anyOf[ref, ref]` request unions (`attachments[]`: `ClientUploadedAttachmentRequest \| ClientAttachmentRequest`) | 4 | Request-only: an abstract base or interface with 2 records. Serialize the runtime type; no discriminator needed |
| Response unions: `InviteMetadataResponseSchema` (Guild \| GroupDm, by `type` const 0/1), `OAuth2ApplicationsMeResponse` (array \| object), `ThreadSearchResult` (200 vs 202 status), `MessageSearchResponse` (results \| `{indexing: true}`), `PresignedAttachmentUploadResponseItem` (`oneOf`, by `upload_mode` const) | 5 | Custom converter with a config-declared discriminator property or value, or a "shape probe". Fallback: `JsonElement` |
| Request polymorphism: `ChannelCreateRequest` (`oneOf` of 8 refs, each with `type: {enum:[N]}`), `StartThreadRequestBody` (2 refs), `ChannelUpdateRequestBody` (12 variants: 7 inline + 5 refs, **no discriminator**, all-optional) | 3 | `ChannelCreate`: 8 records + overloads, `type` filled automatically. `ChannelUpdate`: generate a single **merged superset** PATCH model, because the variants differ only in which fields apply to which channel type |
| `anyOf[string, number, boolean, string[], number[], {added, removed}, null]` (`AuditLogChangeSchema.old_value`/`new_value`) | 2 | `JsonElement?` |
| `anyOf[const 0, const 5]` (channel `type` inside update variants) | 2 | the enum type |

Example: an implicit-discriminator union (`PresignedAttachmentUploadResponseItem`):
```json
{ "oneOf": [ { "$ref": "#/components/schemas/SinglepartPresignedAttachmentUploadResponseItem" },
             { "$ref": "#/components/schemas/MultipartPresignedAttachmentUploadResponseItem" } ] }
// Singlepart…: "upload_mode": { "type": "string", "const": "singlepart" }   (required)
// Multipart…:  "upload_mode": { "type": "string", "const": "multipart" }, "parts": [{part_number, upload_url}]
```
Example: a union with an inline variant (`MessageSearchResponse`):
```json
{ "anyOf": [ { "$ref": "#/components/schemas/MessageSearchResultsResponse" },
             { "type": "object", "properties": { "indexing": { "type": "boolean", "const": true } },
               "required": ["indexing"], "additionalProperties": false } ] }
```

### 3.4 Enums

57 top-level enum schemas (string 24, integer 33) + 42 inline enum nodes. Integer enums are all `format: int32`. Every top-level integer enum and most string enums have `x-enumNames` (SCREAMING_CASE) and `x-enumDescriptions`. Some string enums have neither: `ForumTagSettingSchema`, `ThreadSearchSort*`, `InstanceAgePolicyActionSchema`, `InstancePushDeliveryModeSchema`. Generate names from the values for those.

Example (`ChannelType`, abridged):
```json
{ "type": "integer", "format": "int32",
  "enum": [0, 1, 2, 3, 4, 5, 10, 11, 12, 13, 15, 16, 998, 999],
  "x-enumNames": ["GUILD_TEXT", "DM", "GUILD_VOICE", "GROUP_DM", "GUILD_CATEGORY", "GUILD_ANNOUNCEMENT",
                  "ANNOUNCEMENT_THREAD", "PUBLIC_THREAD", "PRIVATE_THREAD", "GUILD_STAGE_VOICE",
                  "GUILD_FORUM", "GUILD_MEDIA", "GUILD_LINK", "DM_PERSONAL_NOTES"],
  "x-enumDescriptions": ["A text channel within a guild", "…"] }
```
**Open string enum** (`GuildFeatureSchema`): `{"type": "string", "description": "… Known values: ANIMATED_ICON, … (other values allowed)", "x-enumNames": [42 names]}`, with no `enum`. Treat `x-enumNames` on a `string` without `enum` as "known values of an extensible string".

**Input twins.** These 11 pairs differ only by `minimum: 0, maximum: 2147483647` on the `*Input` variant: `AuditLogActionType`, `ContentWarningLevel`, `DefaultMessageNotifications`, `GuildExplicitContentFilter`, `GuildMFALevel`, `GuildVerificationLevel`, `JoinSourceType`, `MentionReplyPreferences`, `MessageReferenceType`, `NSFWLevel`, `StageInstancePrivacyLevelSchema`. Collapse each pair into one enum: when the enum, x-enumNames, and type are equal, unify.

**Single-value enums used as discriminators:** `Guild*ChannelCreateRequest.type` (`enum: [N]`), `PollCreateRequest.layout_type` (`[1]`). Generate them as constants that the constructor fills in, not as settable properties.

**Large enums:** `AuditLogActionType` (41) and `APIErrorCode` (405 string values, outside the closure; see §7).

Top-level enums in the closure:

| Enum (top-level) | Type | #values | Values (first 8) | x-* |
|---|---|---|---|---|
| AuditLogActionType | integer | 41 | 1, 10, 11, 12, 13, 14, 15, 20 | x-enumNames,x-enumDescriptions |
| AuditLogActionTypeInput | integer | 41 | 1, 10, 11, 12, 13, 14, 15, 20 | x-enumNames,x-enumDescriptions |
| AuthenticatorType | integer | 2 | 0, 2 | x-enumNames,x-enumDescriptions |
| ChannelOverwriteType | integer | 2 | 0, 1 | x-enumNames,x-enumDescriptions |
| ChannelType | integer | 14 | 0, 1, 2, 3, 4, 5, 10, 11 | x-enumNames,x-enumDescriptions |
| ContentWarningLevel | integer | 2 | 0, 1 | x-enumNames,x-enumDescriptions |
| ContentWarningLevelInput | integer | 2 | 0, 1 | x-enumNames,x-enumDescriptions |
| DefaultMessageNotifications | integer | 2 | 0, 1 | x-enumNames,x-enumDescriptions |
| DefaultMessageNotificationsInput | integer | 2 | 0, 1 | x-enumNames,x-enumDescriptions |
| ForumLayoutSchema | integer | 3 | 0, 1, 2 | x-enumNames,x-enumDescriptions |
| ForumSortOrderSchema | integer | 2 | 0, 1 | x-enumNames,x-enumDescriptions |
| GuildExplicitContentFilter | integer | 3 | 0, 1, 2 | x-enumNames,x-enumDescriptions |
| GuildExplicitContentFilterInput | integer | 3 | 0, 1, 2 | x-enumNames,x-enumDescriptions |
| GuildMFALevel | integer | 2 | 0, 1 | x-enumNames,x-enumDescriptions |
| GuildMFALevelInput | integer | 2 | 0, 1 | x-enumNames,x-enumDescriptions |
| GuildVerificationLevel | integer | 4 | 0, 1, 2, 3 | x-enumNames,x-enumDescriptions |
| GuildVerificationLevelInput | integer | 4 | 0, 1, 2, 3 | x-enumNames,x-enumDescriptions |
| JoinSourceType | integer | 6 | 0, 1, 2, 3, 4, 6 | x-enumNames,x-enumDescriptions |
| JoinSourceTypeInput | integer | 6 | 0, 1, 2, 3, 4, 6 | x-enumNames,x-enumDescriptions |
| MentionReplyPreferences | integer | 3 | 0, 1, 2 | x-enumNames,x-enumDescriptions |
| MentionReplyPreferencesInput | integer | 3 | 0, 1, 2 | x-enumNames,x-enumDescriptions |
| MessageReferenceType | integer | 2 | 0, 1 | x-enumNames,x-enumDescriptions |
| MessageReferenceTypeInput | integer | 2 | 0, 1 | x-enumNames,x-enumDescriptions |
| MessageType | integer | 18 | 0, 1, 2, 3, 4, 5, 6, 7 | x-enumNames,x-enumDescriptions |
| NSFWLevel | integer | 2 | 0, 3 | x-enumNames,x-enumDescriptions |
| NSFWLevelInput | integer | 2 | 0, 3 | x-enumNames,x-enumDescriptions |
| StageInstancePrivacyLevelSchema | integer | 2 | 1, 2 | x-enumNames,x-enumDescriptions |
| StageInstancePrivacyLevelSchemaInput | integer | 2 | 1, 2 | x-enumNames,x-enumDescriptions |
| ThreadAutoArchiveDurationSchema | integer | 4 | 60, 1440, 4320, 10080 | x-enumNames,x-enumDescriptions |
| ThreadChannelType | integer | 3 | 10, 11, 12 | x-enumNames,x-enumDescriptions |
| UserAuthenticatorTypes | integer | 2 | 0, 2 | x-enumNames,x-enumDescriptions |
| UserPremiumTypes | integer | 3 | 0, 1, 2 | x-enumNames,x-enumDescriptions |
| WebhookType | integer | 2 | 1, 2 | x-enumNames,x-enumDescriptions |
| AccountIdentityLockReasonSchema | string | 4 | setup_configured, existing_instance, admin_exists, accounts_exist | x-enumNames,x-enumDescriptions |
| AccountIdentityModeSchema | string | 2 | email, username | x-enumNames,x-enumDescriptions |
| AccountTierSchema | string | 3 | unclaimed, unverified, verified | x-enumNames,x-enumDescriptions |
| AccountVerificationNeedSchema | string | 3 | add_email, confirm_email, password | x-enumNames,x-enumDescriptions |
| CaptchaProviderSchema | string | 2 | none, altcha | x-enumNames,x-enumDescriptions |
| ConnectionType | string | 3 | bsky, domain, oauth | x-enumNames,x-enumDescriptions |
| EffectiveVerificationBasisSchema | string | 2 | confirmed_email, local_credential | x-enumNames,x-enumDescriptions |
| EmailDeliveryStateSchema | string | 4 | on, off_username_mode, off_disabled, off_incomplete | x-enumNames,x-enumDescriptions |
| ForumTagSettingSchema | string | 2 | match_some, match_all |  |
| GuildJoinGateSchema | string | 3 | off, visits_capable, always | x-enumNames,x-enumDescriptions |
| InstanceAgePolicyActionSchema | string | 2 | restrict, block |  |
| InstancePushDeliveryModeSchema | string | 3 | direct, external_relay, hybrid |  |
| InstanceRegistrationModeSchema | string | 3 | open, approval, closed | x-enumNames,x-enumDescriptions |
| InstantAccountAvailabilitySchema | string | 6 | available, disabled, captcha_off, registration_closed, approval_required, email_domains_restricted | x-enumNames,x-enumDescriptions |
| InteractionTierModeSchema | string | 2 | legacy, enforced | x-enumNames,x-enumDescriptions |
| MessageAuthorType | string | 3 | user, bot, webhook | x-enumNames,x-enumDescriptions |
| MessageContentType | string | 9 | image, sound, video, file, sticker, embed, link, poll | x-enumNames,x-enumDescriptions |
| MessageEmbedType | string | 4 | image, video, sound, article | x-enumNames,x-enumDescriptions |
| MessageSearchScope | string | 6 | current, open_dms, all_dms, all_guilds, all, open_dms_and_all_guilds | x-enumNames,x-enumDescriptions |
| MessageSortField | string | 2 | timestamp, relevance | x-enumNames,x-enumDescriptions |
| MessageSortOrder | string | 2 | asc, desc | x-enumNames,x-enumDescriptions |
| TagStyleSchema | string | 2 | none, random | x-enumNames,x-enumDescriptions |
| ThreadSearchSortBySchema | string | 4 | last_message_time, archive_time, relevance, creation_time |  |
| ThreadSearchSortOrderSchema | string | 2 | asc, desc |  |

Inline enum nodes (need synthesized names or dedup; most are `permission_overwrites[].type` = `ChannelOverwriteType` duplicated):

| Inline enum location | Type | # | Values | x-* |
|---|---|---|---|---|
| AllowedMentionsRequest.parse[] | string | 3 | users, roles, everyone | x-enumNames,x-enumDescriptions |
| ChannelResponse.default_tag_setting | string | 2 | match_some, match_all |  |
| ChannelUpdateForumRequestBody.permission_overwrites[].type | integer | 2 | 0, 1 | x-enumNames |
| ChannelUpdateMediaRequestBody.permission_overwrites[].type | integer | 2 | 0, 1 | x-enumNames |
| ChannelUpdateRequestBody/anyOf[0].permission_overwrites[].type | integer | 2 | 0, 1 | x-enumNames |
| ChannelUpdateRequestBody/anyOf[1].permission_overwrites[].type | integer | 2 | 0, 1 | x-enumNames |
| ChannelUpdateRequestBody/anyOf[2].permission_overwrites[].type | integer | 2 | 0, 1 | x-enumNames |
| ChannelUpdateRequestBody/anyOf[3].permission_overwrites[].type | integer | 2 | 0, 1 | x-enumNames |
| ChannelUpdateRequestBody/anyOf[4].permission_overwrites[].type | integer | 2 | 0, 1 | x-enumNames |
| ChannelUpdateRequestBody/anyOf[5].permission_overwrites[].type | integer | 2 | 0, 1 | x-enumNames |
| GuildAnnouncementChannelCreateRequest.permission_overwrites[].type | integer | 2 | 0, 1 | x-enumNames |
| GuildAnnouncementChannelCreateRequest.type | integer | 1 | 5 | x-enumNames,x-enumDescriptions |
| GuildCategoryChannelCreateRequest.permission_overwrites[].type | integer | 2 | 0, 1 | x-enumNames |
| GuildCategoryChannelCreateRequest.type | integer | 1 | 4 | x-enumNames,x-enumDescriptions |
| GuildDeleteRequest.mfa_method | string | 3 | totp, webauthn, email_code | x-enumNames,x-enumDescriptions |
| GuildExpressionSourceGuildResponse.features[] | string | 3 | VERIFIED, PARTNERED, DISCOVERABLE |  |
| GuildForumChannelCreateRequest.permission_overwrites[].type | integer | 2 | 0, 1 | x-enumNames |
| GuildForumChannelCreateRequest.type | integer | 1 | 15 | x-enumNames,x-enumDescriptions |
| GuildLinkChannelCreateRequest.permission_overwrites[].type | integer | 2 | 0, 1 | x-enumNames |
| GuildLinkChannelCreateRequest.type | integer | 1 | 998 | x-enumNames,x-enumDescriptions |
| GuildMediaChannelCreateRequest.permission_overwrites[].type | integer | 2 | 0, 1 | x-enumNames |
| GuildMediaChannelCreateRequest.type | integer | 1 | 16 | x-enumNames,x-enumDescriptions |
| GuildMemberSearchRequest.sort_by | string | 2 | joinedAt, relevance |  |
| GuildMemberSearchRequest.sort_order | string | 2 | asc, desc |  |
| GuildPartialResponse.splash_card_alignment | integer | 3 | 0, 1, 2 | x-enumNames,x-enumDescriptions |
| GuildResponse.splash_card_alignment | integer | 3 | 0, 1, 2 | x-enumNames,x-enumDescriptions |
| GuildStageVoiceChannelCreateRequest.permission_overwrites[].type | integer | 2 | 0, 1 | x-enumNames |
| GuildStageVoiceChannelCreateRequest.type | integer | 1 | 13 | x-enumNames,x-enumDescriptions |
| GuildTextChannelCreateRequest.permission_overwrites[].type | integer | 2 | 0, 1 | x-enumNames |
| GuildTextChannelCreateRequest.type | integer | 1 | 0 | x-enumNames,x-enumDescriptions |
| GuildTransferOwnershipWithVerificationRequest.mfa_method | string | 3 | totp, webauthn, email_code | x-enumNames,x-enumDescriptions |
| GuildUpdateRequest.splash_card_alignment | integer | 3 | 0, 1, 2 | x-enumNames,x-enumDescriptions |
| GuildUpdateRequest.mfa_method | string | 3 | totp, webauthn, email_code | x-enumNames,x-enumDescriptions |
| GuildVoiceChannelCreateRequest.permission_overwrites[].type | integer | 2 | 0, 1 | x-enumNames |
| GuildVoiceChannelCreateRequest.type | integer | 1 | 2 | x-enumNames,x-enumDescriptions |
| InstanceHiddenBuiltInGuildBadgesSchema[] | string | 3 | verified, partnered, discoverable |  |
| InstanceSetupSchema.install_method/anyOf[0] | string | 7 | rexctl, systemd, helm, compose, docker, podman, container |  |
| PollCreateRequest.layout_type | integer | 1 | 1 | x-enumNames,x-enumDescriptions |
| StartForumThreadResponse.default_tag_setting | string | 2 | match_some, match_all |  |
| SudoVerificationSchema.mfa_method | string | 3 | totp, webauthn, email_code | x-enumNames,x-enumDescriptions |
| ThreadChannelResponse.default_tag_setting | string | 2 | match_some, match_all |  |
| WebAuthnAuthenticationResponse.authenticatorAttachment | string | 2 | cross-platform, platform |  |

### 3.5 Bitfields / flags

| Bitflag schema | JSON type | format | #flags | highest flag value |
|---|---|---|---|---|
| BotFlags | integer | int32 | 2 | 32 |
| ConnectionVisibilityFlags | integer | int32 | 3 | 4 |
| EmbedMediaFlags | integer | int32 | 2 | 32 |
| GuildMemberProfileFlags | integer | int32 | 2 | 2 |
| GuildOperations | integer | int32 | 8 | 128 |
| MessageAttachmentFlags | integer | int32 | 3 | 32 |
| MessageFlags | integer | int32 | 7 | 16777216 |
| Permissions | string | int64 | 41 | 72057594037927936 |
| ProfileFieldPrivacyFlags | integer | int32 | 3 | 4 |
| PublicUserFlags | integer | int32 | 6 | 64 |
| SystemChannelFlags | integer | int32 | 1 | 1 |

Example (`Permissions`, abridged):
```json
{ "type": "string", "pattern": "^\\d+$", "format": "int64", "description": "Permission bitfield as string",
  "x-bitflagValues": [ { "name": "CREATE_INSTANT_INVITE", "value": "1", "description": "…" },
                       { "name": "KICK_MEMBERS", "value": "2", "description": "…" }, "… 41 total, up to 2^56" ] }
```
Request-side counterpart (`UnsignedInt64Type`, used by `GuildRoleCreateRequest.permissions`, `permission_overwrites[].allow/deny`, and others, 36 refs):
```json
{ "anyOf": [ { "type": "string" },
             { "type": "integer", "minimum": -9007199254740991, "maximum": 9007199254740991 } ],
  "format": "int64" }
```
Bitflag `value`s are **strings** even for int32 flags. Several `flags` fields are bare `Int32Type` with no flag schema (`ChannelResponse.flags`, `ThreadMemberResponse.flags`, the `*ChannelCreateRequest.flags` fields), so map them through config. `GuildOperations` gained `POLLS` and `Permissions` gained `SEND_POLLS`/`SEE_VOTES_ON_ANONYMOUS_POLLS` compared with the reference instance, so unknown bits must round-trip.

### 3.6 Formats, integer sizes, big numbers

| format on type | Count | Examples |
|---|---|---|
| `int32 on integer` | 44 | `AuditLogActionType`, `AuditLogActionTypeInput`, `AuthenticatorType` |
| `date-time on string` | 38 | `ChannelPinResponse.message.timestamp`, `ChannelPinResponse.message.edited_timestamp/anyOf[0]`, `ChannelPinResponse.message.call/anyOf[0].ended_timestamp/anyOf[0]` |
| `uri on string` | 12 | `ChannelResponse.url/anyOf[0]`, `EmbedAuthorResponse.url/anyOf[0]`, `EmbedAuthorResponse.icon_url/anyOf[0]` |
| `int64 on string` | 1 | `Permissions` |
| `snowflake on string` | 1 | `SnowflakeStringType` |
| `snowflake on anyOf` | 1 | `SnowflakeType` |
| `binary on string` | 1 | `StartThreadMultipartRequest.files[0]` |
| `int64 on anyOf` | 1 | `UnsignedInt64Type` |

Numeric node shapes (format / bounds):

| numeric node (format / min / max) | Count | Examples |
|---|---|---|
| `number fmt=None min=None max=None` | 36 | `AuditLogChangeSchema.old_value/anyOf[1]`, `AuditLogChangeSchema.old_value/anyOf[4][]` |
| `integer fmt=None min=None max=None` | 29 | `ChannelOverwriteType`, `ChannelUpdateForumRequestBody.permission_overwrites[].type` |
| `integer fmt=int32 min=0 max=2147483647` | 26 | `AuditLogActionTypeInput`, `BotFlags` |
| `integer fmt=None min=-9007199254740991 max=9007199254740991` | 24 | `ExperimentAssignmentsResponse.poll_interval_seconds`, `GatewayBotResponse.shards` |
| `integer fmt=int32 min=None max=None` | 17 | `AuditLogActionType`, `AuthenticatorType` |
| `integer fmt=None min=1 max=100` | 17 | `ChannelUpdateForumRequestBody.voice_connection_limit/anyOf[0]`, `ChannelUpdateMediaRequestBody.voice_connection_limit/anyOf[0]` |
| `integer fmt=None min=0 max=21600` | 16 | `ChannelUpdateForumRequestBody.rate_limit_per_user/anyOf[0]`, `ChannelUpdateMediaRequestBody.rate_limit_per_user/anyOf[0]` |
| `integer fmt=None min=8000 max=384000` | 14 | `ChannelUpdateForumRequestBody.bitrate/anyOf[0]`, `ChannelUpdateMediaRequestBody.bitrate/anyOf[0]` |
| `integer fmt=None min=0 max=99` | 14 | `ChannelUpdateForumRequestBody.user_limit/anyOf[0]`, `ChannelUpdateMediaRequestBody.user_limit/anyOf[0]` |
| `integer fmt=None min=0 max=9007199254740991` | 6 | `ChannelPositionUpdateRequest[].position`, `ChannelThreadsAssignmentResponse.config_version` |
| `integer fmt=None min=0 max=10000` | 3 | `ChannelUpdateRequestBody/anyOf[3].user_limit/anyOf[0]`, `DomainMigrationDiscoveryResponse.anonymous_rollout_basis_points` |
| `integer fmt=None min=0 max=604800` | 2 | `ChannelInviteCreateRequest.max_age/anyOf[0]`, `GuildBanCreateRequest.delete_message_seconds` |
| `integer fmt=None min=8000 max=64000` | 2 | `ChannelUpdateRequestBody/anyOf[3].bitrate/anyOf[0]`, `GuildStageVoiceChannelCreateRequest.bitrate/anyOf[0]` |
| `integer fmt=None min=0 max=8` | 2 | `DiscoveryApplicationPatchRequest.category_type`, `DiscoveryApplicationRequest.category_type` |
| `integer fmt=None min=1 max=25` | 2 | `GlobalSearchMessagesRequest.hits_per_page`, `GuildSelfAssignableRoleSectionsUpdateRequest.sections[].max_roles/anyOf[0]` |
| `integer fmt=None min=0 max=100` | 1 | `ChannelInviteCreateRequest.max_uses/anyOf[0]` |
| `integer fmt=None min=0 max=16777215` | 1 | `ColorType` |
| `integer fmt=None min=0 max=50` | 1 | `ExperimentAssignmentsResponse.poll_jitter_percent` |
| `integer fmt=None min=1 max=400` | 1 | `GlobalSearchMessagesRequest.page` |
| `integer fmt=None min=0 max=7` | 1 | `GuildBanCreateRequest.delete_message_days` |
| `integer fmt=None min=60 max=3600` | 1 | `GuildUpdateRequest.afk_timeout` |
| `integer fmt=None min=1 max=8760` | 1 | `InstanceFeaturesSchema.account_deletion_grace_period_hours` |
| `integer fmt=None min=0 max=8640000000000000` | 1 | `RichEmbedRequest.timestamp/anyOf[0]/anyOf[1]` |
| `integer fmt=int32 min=-2147483648 max=2147483647` | 1 | `SignedInt32Type` |
| `integer fmt=None min=2 max=4` | 1 | `VoiceP2pAssignmentResponse.max_participants` |

Mapping guidance:

| Spec shape | C# |
|---|---|
| `integer` + `int32` or bounds within int32 (`Int32Type`, `ColorType`, 0..99, …) | `int` |
| `integer` with ±2^53 bounds ("safe integer", `NonNegativeSafeIntegerType`) or no bounds | `long` |
| `number` with no format (36) | `double`, **but** several are really integers or ids: `DiscoveryCategoryResponse.id`, `DiscoveryGuildListResponse.guilds[].member_count`/`online_count`/`category_type`, `GuildMemberSearchResult.joined_at` (a number timestamp), `GuildAuditLogEntryResponse.options.*`, and the invite `type` const 0/1. These need an override map |
| `string` + `date-time` (38; all carry a huge leap-year regex `pattern`) | `DateTimeOffset`. Ignore `pattern` |
| `string` + `uri` (12) | `string`. `Uri` is optional, and strings are safer because some values may be relative |
| `string` + `int64` (`Permissions`), `anyOf` + `int64` (`UnsignedInt64Type`) | `Permissions` / `ulong` with a string-tolerant converter |
| `format: snowflake` (`SnowflakeType`, `SnowflakeStringType`) | `Snowflake` |
| `DiscriminatorType` `type: ["string","number"]` | `string` with a converter that also accepts a number |
| `string` + `binary` (`files[0]`) | upload stream (multipart only) |

There are no `float`/`double`/`int64`-on-integer formats, no `byte`, no `uuid`, and no `date`.

### 3.7 Arrays, maps, inline objects

- Arrays are everywhere (`items` 261, `maxItems` 131, `minItems` 12). There are no tuple arrays (`prefixItems`).
- There are **89** inline object nodes with `properties`, all needing synthesized names (`{Parent}{PropPascal}`, with `[]` → singular item). The major duplicates:
  - The `permission_overwrites[]` item (`{id, type, allow, deny}`) appears 15 times → one `PermissionOverwriteRequest` type.
  - `ChannelPinResponse.message` = `MessageResponseSchema` minus `reactions`/`referenced_message`.
  - `MessageResponseSchema.referenced_message` = `MessageResponseSchema` minus `referenced_message`. Map both to `MessageResponse` through config `inlineAliases`.
  - The `message_reference`/`call` inline objects repeat 3 times each.
  - `ApplicationResponse.bot` and `ApplicationsMeResponse.bot` are the same shape.
  - Poll emoji `{id, name, animated}` and `MessageReactionResponse.emoji` are the same shape.
- There are 8 schemas with no shape keyword (`{}` or description-only) → `JsonElement`: the `additionalProperties: {}` on `Error`/`ThrottledError`, `UserPrivateResponse.extensions{}`, the WebAuthn `{}` nodes, and `PollCreateRequest.answers[].answer_id` (`{"description": "Ignored. The server assigns answer IDs…"}`). The last one should simply be dropped.

| Inline object location | Properties (first 8) |
|---|---|
| ApplicationResponse.bot | id, username, discriminator, avatar, banner, bio, token, mfa_enabled |
| ApplicationsMeResponse.bot | id, username, discriminator, avatar, banner, bio, token, mfa_enabled |
| AuditLogChangeSchema.old_value/anyOf[5] | added, removed |
| AuditLogChangeSchema.new_value/anyOf[5] | added, removed |
| ChannelPartialResponse.recipients[] | username |
| ChannelPinResponse.message | id, channel_id, author, webhook_id, type, flags, content, timestamp |
| ChannelPinResponse.message.message_reference/anyOf[0] | channel_id, message_id, guild_id, type |
| ChannelPinResponse.message.call/anyOf[0] | participants, ended_timestamp |
| ChannelPositionUpdateRequest[] | id, position, parent_id, preceding_sibling_id, lock_permissions |
| ChannelUpdateForumRequestBody.permission_overwrites[] | id, type, allow, deny |
| ChannelUpdateMediaRequestBody.permission_overwrites[] | id, type, allow, deny |
| ChannelUpdateRequestBody/anyOf[0] | topic, url, parent_id, bitrate, user_limit, voice_connection_limit, permission_overwrites, rate_limit_per_user |
| ChannelUpdateRequestBody/anyOf[0].permission_overwrites[] | id, type, allow, deny |
| ChannelUpdateRequestBody/anyOf[1] | topic, url, parent_id, bitrate, user_limit, voice_connection_limit, permission_overwrites, rate_limit_per_user |
| ChannelUpdateRequestBody/anyOf[1].permission_overwrites[] | id, type, allow, deny |
| ChannelUpdateRequestBody/anyOf[2] | topic, url, parent_id, bitrate, user_limit, voice_connection_limit, permission_overwrites, rate_limit_per_user |
| ChannelUpdateRequestBody/anyOf[2].permission_overwrites[] | id, type, allow, deny |
| ChannelUpdateRequestBody/anyOf[3] | topic, url, parent_id, bitrate, user_limit, voice_connection_limit, permission_overwrites, rate_limit_per_user |
| ChannelUpdateRequestBody/anyOf[3].permission_overwrites[] | id, type, allow, deny |
| ChannelUpdateRequestBody/anyOf[4] | topic, url, parent_id, bitrate, user_limit, voice_connection_limit, permission_overwrites, rate_limit_per_user |
| ChannelUpdateRequestBody/anyOf[4].permission_overwrites[] | id, type, allow, deny |
| ChannelUpdateRequestBody/anyOf[5] | topic, url, parent_id, bitrate, user_limit, voice_connection_limit, permission_overwrites, rate_limit_per_user |
| ChannelUpdateRequestBody/anyOf[5].permission_overwrites[] | id, type, allow, deny |
| ChannelUpdateRequestBody/anyOf[6] | name, icon, owner_id, nicks, nsfw |
| DiscoveryGuildListResponse.guilds[] | id, name, icon, banner, description, category_type, primary_language, custom_tags |
| DiscoveryGuildListResponse.category_counts[] | category_type, count |
| DomainMigrationDiscoveryResponse.moved_web_origins[] | source, target |
| Error.errors[] | path, code, message |
| ExperimentAssignmentsResponse.assignments | domain_migration, channel_threads, plutonium_page, voice_p2p, guild_visits, self_assignable_roles, polls |
| GatewayBotResponse.session_start_limit | total, remaining, reset_after, max_concurrency |
| GuildAnnouncementChannelCreateRequest.permission_overwrites[] | id, type, allow, deny |
| GuildAuditLogEntryResponse.options | channel_id, count, delete_member_days, delete_message_seconds, id, integration_type, message_id, members_removed |
| GuildCategoryChannelCreateRequest.permission_overwrites[] | id, type, allow, deny |
| GuildEmojiBulkCreateResponse.failed[] | name, error |
| GuildForumChannelCreateRequest.permission_overwrites[] | id, type, allow, deny |
| GuildLinkChannelCreateRequest.permission_overwrites[] | id, type, allow, deny |
| GuildMediaChannelCreateRequest.permission_overwrites[] | id, type, allow, deny |
| GuildMemberSearchResult.supplemental | join_source_type, source_invite_code, inviter_id |
| GuildRoleHoistPositionsRequest[] | id, hoist_position |
| GuildRolePositionsRequest[] | id, position |
| GuildSelfAssignableRoleSectionsUpdateRequest.sections[] | id, content, roles, max_roles, required_role_ids |
| GuildSelfAssignableRoleSectionsUpdateRequest.sections[].roles[] | id, description |
| GuildStageVoiceChannelCreateRequest.permission_overwrites[] | id, type, allow, deny |
| GuildStickerBulkCreateResponse.failed[] | name, error |
| GuildTextChannelCreateRequest.permission_overwrites[] | id, type, allow, deny |
| GuildVoiceChannelCreateRequest.permission_overwrites[] | id, type, allow, deny |
| InstanceAppPublicSchema.legal | terms_url, privacy_url, guidelines_url |
| InstanceAppPublicSchema.registration | collect_date_of_birth |
| InstanceBadgesResponse.badges[] | id, name, description, asset_url, href, position |
| MessagePollResponse.question | text |
| MessagePollResponse.answers[] | answer_id, poll_media |
| MessagePollResponse.answers[].poll_media | text, emoji |
| MessagePollResponse.answers[].poll_media.emoji | id, name, animated |
| MessagePollResponse.results | is_finalized, answer_counts |
| MessagePollResponse.results.answer_counts[] | id, count, me_voted |
| MessageReactionResponse.emoji | id, name, animated |
| MessageResponseSchema.message_reference/anyOf[0] | channel_id, message_id, guild_id, type |
| MessageResponseSchema.call/anyOf[0] | participants, ended_timestamp |
| MessageResponseSchema.referenced_message/anyOf[0] | id, channel_id, author, webhook_id, type, flags, content, timestamp |
| MessageResponseSchema.referenced_message/anyOf[0].message_reference/anyOf[0] | channel_id, message_id, guild_id, type |
| MessageResponseSchema.referenced_message/anyOf[0].call/anyOf[0] | participants, ended_timestamp |
| MessageSearchResponse/anyOf[1] | indexing |
| MessageUpdateRequestSchema.message_snapshots[] | attachments |
| MessageUpdateRequestSchema.message_snapshots[].attachments[] | id, title, description |
| MultipartPresignedAttachmentUploadResponseItem.parts[] | part_number, upload_url |
| PollCreateRequest.question | text, emoji |
| PollCreateRequest.answers[] | answer_id, poll_media |
| PollCreateRequest.answers[].poll_media | text, emoji |
| PollCreateRequest.answers[].poll_media.emoji/anyOf[0] | id, name, animated |
| ProfileBadgeResponse.details/anyOf[0] | title, lines |
| RichEmbedAuthorRequest/anyOf[0] | name, url, icon_url |
| RichEmbedFooterRequest/anyOf[0] | text, icon_url |
| RichEmbedMediaRequest/anyOf[0] | url, description |
| RichEmbedRequest.fields/anyOf[0][] | name, value, inline |
| ThreadMemberResponse.mute_config/anyOf[0] | end_time, selected_time_window |
| ThrottledError.errors[] | path, code, message |
| UserPrivateResponse.pending_bulk_message_deletion/anyOf[0] | scheduled_at, channel_count, message_count |
| UserProfileFullResponse.user_profile | bio, pronouns, banner, banner_color, accent_color |
| UserProfileFullResponse.guild_member_profile/anyOf[0] | bio, pronouns, banner, accent_color |
| UserProfileFullResponse.mutual_guilds[] | id, nick |
| WebAuthnAuthenticationResponse.clientExtensionResults | appid, credProps, hmacCreateSecret |
| WebAuthnAuthenticationResponse.clientExtensionResults.credProps | rk |
| WebAuthnAuthenticationResponse.response | clientDataJSON, authenticatorData, signature, userHandle |
| WebhookMultipartMessageRequest.attachments[] | id, filename, description, content_type, size, url, proxy_url, height |
| WebhookResponse.source_guild | id, name, icon |
| WebhookResponse.source_channel | id, name |
| WellKnownFluxerResponse.limits | version, traitDefinitions, rules, defaultsHash |
| WellKnownFluxerResponse.limits.rules[] | id, filters, overrides |
| WellKnownFluxerResponse.limits.rules[].filters | traits, guildFeatures |

### 3.8 `const`, `default`, vendor extensions

- `const`: 15 nodes. Discriminator-like (`upload_mode`, invite `type`, `indexing: true`, `SearchIndexNotReadyResponse.code`), plus `ChannelThreadsAssignmentResponse.active`.
- `default`: 36 nodes (28 inline plus 8 next to a `$ref`). Examples: `ChannelInviteCreateRequest.max_age`/`max_uses`/`unique`/`temporary`, `GlobalSearchMessagesRequest.page`/`hits_per_page`, `MessageRequestSchema.flags = 0`, and query params `limit = "50"` and `wait = "false"`. Do not emit `default`s into request models, because "omitted" ≠ default. Use them as doc comments only.
- There are no `example(s)`, `readOnly`, `writeOnly`, or `deprecated` in the closure.

| Vendor extension | Count | Examples |
|---|---|---|
| `x-enumNames` | 86 | `AccountIdentityLockReasonSchema`, `AccountIdentityModeSchema`, `AccountTierSchema`, `AccountVerificationNeedSchema` |
| `x-enumDescriptions` | 70 | `AccountIdentityLockReasonSchema`, `AccountIdentityModeSchema`, `AccountTierSchema`, `AccountVerificationNeedSchema` |
| `x-fluxer-experiment` | 27 | `ChannelUpdateForumRequestBody`, `ChannelUpdateMediaRequestBody`, `ChannelUpdatePrivateThreadRequestBody`, `ChannelUpdatePublicThreadRequestBody` |
| `x-bitflagValues` | 11 | `BotFlags`, `ConnectionVisibilityFlags`, `EmbedMediaFlags`, `GuildMemberProfileFlags` |

`x-fluxer-experiment` (all `channel_threads`) sits on 17 in-scope ops and 19 closure schemas, e.g. `GuildForumChannelCreateRequest`. Emit it as `[FluxerExperiment("channel_threads")]` and/or `<remarks>`.

## 4. Naming

### 4.1 Schema-name suffixes (closure)

| Suffix | Count | Examples |
|---|---|---|
| Response | 117 | ActiveThreadsResponse, ApplicationListResponse, ApplicationResponse, ApplicationsMeResponse, ArchivedThreadsResponse, AuditLogWebhookResponse |
| Request | 75 | AbortMultipartAttachmentUploadRequest, AllowedMentionsRequest, BulkDeleteMessagesRequest, ChannelCreateRequest, ChannelFollowRequest, ChannelInviteCreateRequest |
| Schema | 43 | AccountIdentityLockReasonSchema, AccountIdentityModeSchema, AccountTierSchema, AccountVerificationNeedSchema, AuditLogChangeSchema, CaptchaProviderSchema |
| (none) | 30 | AuditLogActionTypeInput, ChannelNicknameOverrides, CompleteMultipartAttachmentUploadResult, ContentWarningLevel, ContentWarningLevelInput, DefaultMessageNotifications |
| Type | 27 | AuditLogActionType, AuthenticatorType, Base64ImageType, ChannelOverwriteType, ChannelType, ColorType |
| Flags | 9 | BotFlags, ConnectionVisibilityFlags, EmbedMediaFlags, GuildMemberProfileFlags, MessageAttachmentFlags, MessageFlags |
| Body | 7 | ChannelUpdateForumRequestBody, ChannelUpdateMediaRequestBody, ChannelUpdatePrivateThreadRequestBody, ChannelUpdatePublicThreadRequestBody, ChannelUpdateRequestBody, ChannelUpdateThreadParentRequestBody |
| Item | 5 | CompleteMultipartAttachmentUploadItem, MultipartPresignedAttachmentUploadResponseItem, PresignedAttachmentUploadRequestItem, PresignedAttachmentUploadResponseItem, SinglepartPresignedAttachmentUploadResponseItem |
| Error | 2 | Error, ThrottledError |
| ResponseSchema | 2 | InviteMetadataResponseSchema, MessageResponseSchema |
| RequestSchema | 2 | MessageRequestSchema, MessageUpdateRequestSchema |

All 319 names are already PascalCase ASCII (no `.`/`-`/`_`).

| Proposed rule | Collisions in closure |
|---|---|
| R1: `XResponseSchema`→`XResponse`, `XRequestSchema`→`XRequest`, `XSchemaInput`→`XInput`, strip trailing `Schema` | **none** |
| R1 + `RequestBody`→`Request` | **`StartThreadRequestBody` vs `StartThreadRequest`** (the body union vs one variant). Keep `*Body` for unions, or rename the union to `StartThreadOptions` |
| R1 + strip `Response` (`ChannelResponse`→`Channel`) | none inside the closure, **but** it produces `Channel`, `Guild`, `Message`, `Webhook`, and `Error`, which collide with the hand-written high-level entities and BCL-ish names. Recommendation: keep `…Response`/`…Request` in the generated REST layer (namespace `Fluxer.Sdk.Rest.Models`), or use a `Rest` prefix/suffix (`RestMessage`). Erase alias types instead of renaming them |
| R1 + strip `Input` | collides for all 11 enum twins, which is wanted (merge them) |
| `*Type` | is used both for real enums (`ChannelType`, `AuditLogActionType`, `JoinSourceType`, `WebhookType`, `ChannelOverwriteType`, `ThreadChannelType`, `MessageAuthorType`, `MessageContentType`, `MessageEmbedType`, `MessageReferenceType`) and for primitive aliases (`SnowflakeType`, `Int32Type`, `ColorType`, `Base64ImageType`, `UsernameType`, `PasswordType`, `HexString16Type`, `DiscriminatorType`, `UnsignedInt64Type`, …). Rule: an alias of a primitive is erased whatever its name, and enums keep `Type` |

Other naming notes:
- Property names: 12 non-snake_case ones (`rawId`, `clientDataJSON`, `authenticatorAttachment`, `traitDefinitions`, `defaultsHash`, `guildFeatures`, … and **`files[0]`**). Always emit `[JsonPropertyName]` and never rely on a naming policy. `files[0]` is not a valid identifier, so treat it as a multipart part rather than a property.
- No C# keyword collisions among property names (checked against the full keyword list). No property whose PascalCase name equals its containing type. No clash with `Equals`/`GetHashCode`/`ToString`/`ExtensionData`.
- Enum member names come from `x-enumNames` SCREAMING_CASE → PascalCase (`GUILD_TEXT`→`GuildText`, `DM_PERSONAL_NOTES`→`DmPersonalNotes`). Watch for acronyms (`MFA`, `NSFW`, `URL` in `GuildVanityURLUpdateRequest`). The rename map should handle them.

### 4.2 operationId style

All 157 are **snake_case** `verb_object` (`send_message`, `list_guild_members`, `get_current_user`). `Pascal(operationId)+"Async"` is collision-free across all 157. Verb distribution: get 31, list 25, update 18, delete 14, create 9, remove 9, bulk 5, add 5, search 4, edit 3, start 2, pin 2, unpin 2, leave 2, clone 2, preload 2, refresh 1, request 1, abort 1, complete 1, follow 1, send 1, clear 1, purge 1, crosspost 1, set 1, acknowledge 1, end 1, join 1, indicate 1, ban 1, unban 1, apply 1, withdraw 1, reset 1, transfer 1, check 1, execute 1.

Oddities worth renaming in config:
- `list_reaction_users` vs `list_reaction_users_v2`: two paths for the same thing. Only one should be exposed.
- `preload_messages_for_channels` vs `preload_messages_for_channels_alt`.
- `get_channel_post_data` is a POST.
- `get_current_user_applications` (`/applications/@me`, bot-only) vs `get_oauth_applications_me` (`/oauth2/applications/@me`, returning an array-or-object union).
- `indicate_typing` → `TriggerTypingAsync`.
- `send_message` → `CreateMessageAsync`, if Discord-familiar names are wanted.
- `get_well_known_fluxer` → `GetInstanceInfoAsync`.
- `bulk_delete_my_messages_in_guild`/`_channel`.
- Method names inside a resource client should drop the resource noun (`rest.Messages.SendAsync` rather than `SendMessageAsync`). That needs a per-op rename map, or the generator can strip the tag noun.

## 5. PATCH semantics

There are 19 PATCH ops. Four of them have bodies that are not a plain object: `update_channel` (the 12-variant `ChannelUpdateRequestBody` union) and three bare-array position bodies (`update_guild_channel_positions`, `update_guild_role_positions`, `update_role_hoist_positions`). No PATCH body property is "required + nullable".

| PATCH op | Body schema | #props | optional + nullable -> Optional<T?> | optional, non-null -> Optional<T> | required |
|---|---|---|---|---|---|
| `update_channel` | ChannelUpdateRequestBody | 0 | - | - | - |
| `edit_message` | MessageUpdateRequestSchema | 6 | content, allowed_mentions | embeds, flags, attachments, message_snapshots | - |
| `update_guild` | GuildUpdateRequest | 27 | icon, system_channel_id, afk_channel_id, content_warning_text, banner, splash, embed_splash, message_history_cutoff | name, system_channel_flags, afk_timeout, default_message_notifications, verification_level, mfa_level, nsfw_level, nsfw, content_warning_level, explicit_content_filter, splash_card_alignment, features, password, mfa_method, mfa_code, email_code_ticket, email_code, webauthn_response, webauthn_challenge | - |
| `update_guild_channel_positions` | ChannelPositionUpdateRequest | 0 | - | - | - |
| `edit_discovery_application` | DiscoveryApplicationPatchRequest | 4 | - | description, category_type, primary_language, custom_tags | - |
| `update_guild_emoji` | GuildEmojiUpdateRequest | 1 | - | - | name |
| `update_current_guild_member` | MyGuildMemberUpdateRequest | 14 | nick, avatar, banner, bio, pronouns, accent_color, profile_flags, mention_flags, communication_disabled_until, timeout_reason, channel_id, connection_id | mute, deaf | - |
| `update_guild_member` | GuildMemberUpdateRequest | 15 | nick, avatar, banner, bio, pronouns, accent_color, profile_flags, mention_flags, communication_disabled_until, timeout_reason, channel_id, connection_id | roles, mute, deaf | - |
| `update_guild_role_positions` | GuildRolePositionsRequest | 0 | - | - | - |
| `update_role_hoist_positions` | GuildRoleHoistPositionsRequest | 0 | - | - | - |
| `update_guild_role` | GuildRoleUpdateRequest | 8 | hoist_position, icon, unicode_emoji | name, color, permissions, hoist, mentionable | - |
| `update_guild_sticker` | GuildStickerUpdateRequest | 3 | description | tags | name |
| `update_guild_vanity_url` | GuildVanityURLUpdateRequest | 1 | code | - | - |
| `update_current_user_voice_state` | VoiceStateUpdateSelfRequest | 3 | request_to_speak_timestamp | suppress | channel_id |
| `update_user_voice_state` | VoiceStateUpdateUserRequest | 2 | - | suppress | channel_id |
| `update_stage_instance` | StageInstanceUpdateRequest | 2 | - | topic, privacy_level | - |
| `update_webhook` | WebhookUpdateRequest | 3 | avatar | name, channel_id | - |
| `update_webhook_with_token` | WebhookTokenUpdateRequest | 2 | avatar | name | - |
| `edit_webhook_message` | WebhookMessageEditRequest | 4 | content, allowed_mentions | embeds, flags | - |

**Optional+nullable in non-PATCH bodies too.** POST/PUT bodies have the same shape, and "explicit null" vs "omitted" matters there as well. For example, `ChannelInviteCreateRequest.max_age` is `anyOf[integer 0..604800, null]` with `default: 0`, described as "0 for never".

| Non-PATCH op | Body | optional + nullable props |
|---|---|---|
| `create_channel_invite` | ChannelInviteCreateRequest | max_uses, max_age, unique, temporary |
| `send_message` | MessageRequestSchema | content, poll, message_reference, allowed_mentions, favorite_meme_id, sticker_ids |
| `set_channel_permission_overwrite` | PermissionOverwriteCreateRequest | allow, deny |
| `create_forum_tag` | ForumTagRequest | emoji_id, emoji_name |
| `update_forum_tag` | ForumTagRequest | emoji_id, emoji_name |
| `create_webhook` | WebhookCreateRequest | avatar |
| `ban_guild_member` | GuildBanCreateRequest | reason |
| `create_guild_role` | GuildRoleCreateRequest | icon, unicode_emoji |
| `create_guild_sticker` | GuildStickerCreateRequest | description |
| `create_stage_instance` | StageInstanceCreateRequest | guild_scheduled_event_id |
| `execute_webhook` | WebhookMessageRequest | content, poll, message_reference, allowed_mentions, favorite_meme_id, sticker_ids, username, avatar_url |

Example (`GuildMemberUpdateRequest`, no `required`):
```json
"nick":   { "type": ["string", "null"], "description": "The nickname to set for the member (1-32 characters)" },
"roles":  { "type": "array", "items": { "$ref": "#/components/schemas/SnowflakeType" } },
"communication_disabled_until": { "anyOf": [ { "type": "string", "format": "date-time" }, { "type": "null" } ] },
"channel_id": { "anyOf": [ { "$ref": "#/components/schemas/SnowflakeType" }, { "type": "null" } ] },
"mute":   { "type": "boolean" }
```
→ `Optional<string?> Nick`, `Optional<IReadOnlyList<Snowflake>> Roles`, `Optional<DateTimeOffset?> CommunicationDisabledUntil`, `Optional<Snowflake?> ChannelId`, `Optional<bool> Mute`. A converter plus `JsonIgnoreCondition` (or a custom `IJsonTypeInfoResolver` modifier `ShouldSerialize = o => o.HasValue`) skips unset values.

## 6. Multipart / file uploads

| Op | Method | Path | Content types -> schema |
|---|---|---|---|
| `send_message` | POST | /channels/{channel_id}/messages | application/json: MessageRequestSchema; multipart/form-data: MessageRequestSchema |
| `edit_message` | PATCH | /channels/{channel_id}/messages/{message_id} | application/json: MessageUpdateRequestSchema; multipart/form-data: MessageUpdateRequestSchema |
| `start_thread` | POST | /channels/{channel_id}/threads | application/json: StartThreadRequestBody; multipart/form-data: StartThreadMultipartRequest |
| `execute_webhook` | POST | /webhooks/{webhook_id}/{token} | application/json: WebhookMessageRequest; multipart/form-data: WebhookMultipartMessageRequest |

- No `encoding` objects are present.
- `send_message` / `edit_message`: multipart schema == JSON schema (`MessageRequestSchema` / `MessageUpdateRequestSchema`). The file parts are not described. Use the Discord-style convention: `payload_json` + `files[n]`, where `attachments[i].id` = n.
- `start_thread` (multipart): `StartThreadMultipartRequest = { payload_json: string (required), "files[0]": string/binary }`. Its description says *"Further files go in files[1], files[2] and so on"*. This confirms the `payload_json` + `files[n]` convention.
- `execute_webhook` (multipart): `WebhookMultipartMessageRequest` = the JSON message fields + `attachments[]` inline items `{id: Snowflake|Int32, filename, description, content_type, size, url, proxy_url, height, …}`. Again there are no file parts.
- Attachment metadata variants: `ClientUploadedAttachmentRequest` (presigned: `upload_filename` + `file_size` required) vs `ClientAttachmentRequest` (multipart: `id` + `filename`).
- Presigned flow (JSON only):
  1. `request_presigned_message_attachment_uploads` → `PresignedAttachmentUploadResponseItem[]` (singlepart `upload_url`, or multipart `parts[]`).
  2. The client PUTs to S3-style URLs, then calls `complete_multipart_message_attachment_uploads` (or `abort_…`).
  3. The client sends the message with `attachments[].upload_filename`.

  `/.well-known` `features.presigned_attachment_uploads` says whether the instance supports it.
- Recommendation: config `multipart: { send_message: { payloadJson: true, files: "files[{n}]" }, … }`. Generate `SendAsync(channelId, MessageRequest, IEnumerable<FileUpload>)` overloads with a hand-written `MultipartContent` builder in Rest core. The presigned flow is hand-written (M2+).

## 7. Errors

| Status + schema | In-scope ops declaring it |
|---|---|
| 400 Error | 157 |
| 429 ThrottledError | 157 |
| 500 Error | 157 |
| 401 Error | 147 |
| 403 Error | 147 |

No in-scope op declares a 404, 409, 413, or 5xx other than 500. **Do not derive the exception mapping from declared responses.** Map by status at runtime.

429 response headers declared:

| Status + header | Ops |
|---|---|
| 429 Retry-After | 157 |
| 429 X-RateLimit-Limit | 157 |
| 429 X-RateLimit-Remaining | 157 |
| 429 X-RateLimit-Reset | 157 |

The spec does not declare `X-RateLimit-Bucket`, `-Scope`, `-Global`, or `-Reset-After`, even though the design doc lists them. Handle them by hand.

Exact shapes:
```json
"Error": { "type": "object", "required": ["code", "message"], "additionalProperties": {},
  "properties": {
    "code":    { "type": "string", "description": "Machine-readable error code. Known values are listed in the APIErrorCode schema" },
    "message": { "type": "string" },
    "errors":  { "type": "array", "items": { "type": "object", "additionalProperties": false,
                 "required": ["path", "message"],
                 "properties": { "path": {"type": "string"}, "code": {"type": "string"}, "message": {"type": "string"} } } } } }
"ThrottledError": Error + { "retry_after": { "type": "number" }, "global": { "type": "boolean" } }
```
- `APIErrorCode`: `type: string`, **405** `enum` values + `x-enumDescriptions` (no `x-enumNames`). It is not referenced from `Error.code`, so it is **outside** the closure. Add it through config (`extraSchemas: ["APIErrorCode"]`) and generate `FluxerErrorCode` as an extensible string struct (405 static properties). Examples: `UNKNOWN_CHANNEL`, `MISSING_PERMISSIONS`, `CANNOT_SEND_EMPTY_MESSAGE`, `BOTS_CANNOT_CREATE_GUILDS`, `SEARCH_INDEX_NOT_READY`.
- `SearchIndexNotReadyResponse` (202 on `search_threads`) is error-like: `{code: const "SEARCH_INDEX_NOT_READY", message, documents_indexed: Int32Type, retry_after: number}`, all required.

## 8. Pagination and bare arrays

| Query params | Operations (param types) |
|---|---|
| before,after,around,limit | `list_messages` (before:SnowflakeType, after:SnowflakeType, around:SnowflakeType, limit:string ='50') |
| before,limit | `list_pinned_messages` (before:string, limit:integer); `list_private_archived_threads` (before:string, limit:string ='50'); `list_public_archived_threads` (before:string, limit:string ='50'); `list_joined_private_archived_threads` (before:SnowflakeType, limit:string ='50') |
| after,limit | `list_reaction_users` (after:SnowflakeType, limit:integer); `list_reaction_users_v2` (after:SnowflakeType, limit:integer); `list_poll_answer_voters` (after:SnowflakeType, limit:integer); `list_thread_members` (after:SnowflakeType, limit:string ='100'); `list_guild_members` (after:SnowflakeType, limit:integer =1); `list_instance_badges` (after:CustomBadgeCursorType, limit:string ='100') |
| limit,offset | `search_threads` (limit:string ='25', offset:string ='0'); `search_discovery_guilds` (limit:integer =24, offset:integer =0) |
| before,after,limit | `list_guild_audit_logs` (before:SnowflakeType, after:SnowflakeType, limit:Int32Type); `list_guilds` (before:SnowflakeType, after:SnowflakeType, limit:integer =200) |

- The cursors are inconsistent. `before` is a `SnowflakeType` on messages and audit logs, but a **plain string** (timestamp) on `list_pinned_messages` and archived threads. `list_instance_badges` uses an opaque cursor (`CustomBadgeCursorType`, `^[gu]-?[0-9]{1,19}$`).
- `limit` has three different types: `string` with default `'50'`/`'100'`/`'25'`, `integer`, and `Int32Type`.
- Search pagination is limit/offset.
- Wrapped page responses: `ChannelPinsResponse {items, has_more}`, `ArchivedThreadsResponse {threads, members, has_more}`, `GuildMemberSearchResponse {…, page_result_count, total_result_count, indexing}`, and `DiscoveryGuildListResponse {guilds, total, …}`.

Query parameters (all in-scope ops). Note the **booleans typed as `string` with default `'false'`** (`wait`, `with_counts`, `with_member`, `silent`, `purge`, `delete_messages`, …):

| Query param : schema | Count |
|---|---|
| after: SnowflakeType | 8 |
| limit: string ='50' | 4 |
| before: SnowflakeType | 4 |
| limit: integer | 4 |
| thread_id: (string \| null) | 4 |
| delete_messages: string ='false' | 3 |
| before: string | 3 |
| session_id: string | 3 |
| silent: string ='false' | 2 |
| with_member: string ='false' | 2 |
| limit: string ='100' | 2 |
| purge: string ='false' | 2 |
| around: SnowflakeType | 1 |
| name: string | 1 |
| slop: string ='2' | 1 |
| tag: SnowflakeType[] | 1 |
| tag_setting: ForumTagSettingSchema | 1 |
| archived: string | 1 |
| sort_by: ThreadSearchSortBySchema ='last_message_time' | 1 |
| sort_order: ThreadSearchSortOrderSchema ='desc' | 1 |
| limit: string ='25' | 1 |
| offset: string ='0' | 1 |
| max_id: SnowflakeType | 1 |
| min_id: SnowflakeType | 1 |
| query: string | 1 |
| category: integer | 1 |
| language: string | 1 |
| tag: string | 1 |
| sort_by: string enum[3] | 1 |
| limit: integer =24 | 1 |
| offset: integer =0 | 1 |
| limit: Int32Type | 1 |
| user_id: SnowflakeType | 1 |
| action_type: AuditLogActionTypeInput | 1 |
| limit: integer =1 | 1 |
| ids: string | 1 |
| after: CustomBadgeCursorType | 1 |
| version: string | 1 |
| disconnect_all: string ='false' | 1 |
| limit: integer =200 | 1 |
| with_counts: string ='false' | 1 |
| username: UsernameType | 1 |
| discriminator: DiscriminatorType | 1 |
| guild_id: SnowflakeType | 1 |
| with_mutual_friends: string ='false' | 1 |
| with_mutual_guilds: string ='false' | 1 |
| wait: string ='false' | 1 |

→ Generator rule: a query `string` whose default is `'true'`/`'false'` becomes `bool?` (serialized lowercase). A query `string` named `limit`/`offset` becomes `int?`. Better still, put both rules in a config override list.

Bare-array success responses (via array-alias schemas):

| Operation | Status | Schema | Resolves to |
|---|---|---|---|
| list_channel_invites | 200 | InviteMetadataListResponse | InviteMetadataResponseSchema[] |
| list_messages | 200 | MessageListResponse | MessageResponseSchema[] |
| list_reaction_users | 200 | ReactionUsersListResponse | UserPartialResponse[] |
| list_thread_members | 200 | ThreadMemberListResponse | ThreadMemberResponse[] |
| list_channel_webhooks | 200 | WebhookListResponse | WebhookResponse[] |
| list_discovery_categories | 200 | DiscoveryCategoryListResponse | DiscoveryCategoryResponse[] |
| list_guild_bans | 200 | GuildBanListResponse | GuildBanResponse[] |
| list_guild_channels | 200 | ChannelListResponse | ChannelResponse[] |
| list_guild_emojis | 200 | GuildEmojiWithUserListResponse | GuildEmojiWithUserResponse[] |
| list_guild_invites | 200 | InviteMetadataListResponse | InviteMetadataResponseSchema[] |
| list_guild_members | 200 | GuildMemberListResponse | GuildMemberResponse[] |
| list_guild_roles | 200 | GuildRoleListResponse | GuildRoleResponse[] |
| update_guild_self_assignable_roles | 200 | GuildSelfAssignableRoleSectionListResponse | GuildSelfAssignableRoleSectionResponse[] |
| list_guild_stickers | 200 | GuildStickerWithUserListResponse | GuildStickerWithUserResponse[] |
| list_guild_webhooks | 200 | WebhookListResponse | WebhookResponse[] |
| list_private_channels | 200 | ChannelListResponse | ChannelResponse[] |
| list_guilds | 200 | GuildListResponse | GuildResponse[] |

Bare-array request bodies:

| Operation | Body schema | Resolves to |
|---|---|---|
| update_guild_channel_positions | ChannelPositionUpdateRequest | {inline object}[] |
| update_guild_role_positions | GuildRolePositionsRequest | {inline object}[] |
| update_role_hoist_positions | GuildRoleHoistPositionsRequest | {inline object}[] |

50 ops return no body (204/202): `delete_channel`, `abort_multipart_message_attachment_uploads`, `clear_channel_read_state`, `bulk_delete_messages`, `bulk_delete_my_messages_in_channel`, `delete_message`, `delete_message_attachment`, `remove_all_reactions`, `remove_all_reactions_for_emoji`, `add_reaction`, `remove_own_reaction`, `remove_reaction`, `set_channel_permission_overwrite`, `delete_channel_permission_overwrite`, `acknowledge_pins`, `pin_message`, `unpin_message`, `add_group_dm_recipient`, `remove_group_dm_recipient`, `join_thread`, `leave_thread`, `add_thread_member`, `remove_thread_member`, `ban_guild_member`, `unban_guild_member`, `update_guild_channel_positions`, `delete_guild`, `withdraw_discovery_application`, `delete_guild_emoji`, `add_current_guild_member_role`, `remove_current_guild_member_role`, `remove_guild_member`, `add_guild_member_role`, `remove_guild_member_role`, `update_guild_role_positions`, `update_role_hoist_positions`, `reset_role_hoist_positions`, `delete_guild_role`, `delete_guild_sticker`, `update_current_user_voice_state`, `update_user_voice_state`, `delete_invite`, `delete_stage_instance`, `pin_direct_message_channel`, `unpin_direct_message_channel`, `leave_guild`, `bulk_delete_my_messages_in_guild`, `delete_webhook`, `delete_webhook_with_token`, `delete_webhook_message`.

Ops with several success responses: `search_threads`: 200: ThreadSearchResult, 202: SearchIndexNotReadyResponse; `indicate_typing`: 200: (TypingCooldownResponse | null), 204: (no body).

Polymorphic success responses:

| Operation | Response schema | Resolves to |
|---|---|---|
| create_channel_invite | InviteMetadataResponseSchema | (GuildInviteMetadataResponse \| GroupDmInviteMetadataResponse) |
| search_threads | ThreadSearchResult | (ThreadSearchResponse \| SearchIndexNotReadyResponse) |
| indicate_typing | (TypingCooldownResponse \| null) | (TypingCooldownResponse \| null) |
| get_oauth_applications_me | OAuth2ApplicationsMeResponse | (ApplicationListResponse \| ApplicationsMeResponse) |
| search_messages | MessageSearchResponse | (MessageSearchResultsResponse \| {inline object}) |

## 9. Traps for a naive generator (checklist)

| # | Trap | Where | Handling |
|---|---|---|---|
| 1 | No `discriminator` and only implicit unions | §3.3 | Config `discriminators` map, otherwise `JsonElement` |
| 2 | `$ref` + duplicated sibling `properties` | 4 props | `$ref` wins |
| 3 | `$ref` + sibling `default`/`maximum`/`description` (3.1 style) | 375 | Keep as metadata. Microsoft.OpenApi 2.x exposes this as `OpenApiSchemaReference` with overridden `Description` and similar. Verify that sibling `default` survives parsing |
| 4 | Flattened recursion / inline copies of `MessageResponseSchema` | 2 + nested | `inlineAliases` config, or structural hash dedup |
| 5 | 15× identical inline `permission_overwrites[]` item | create/update channel | structural dedup → one named type |
| 6 | Nullable alias schemas (`RichEmbedAuthorRequest = anyOf[obj, null]`) | 3 | name the inner object, nullable usage |
| 7 | Primitive alias schemas named `*Type` | 14 | erase |
| 8 | Two snowflake encodings + 41 id fields without a snowflake marker | §3.6 | single converter + `snowflakeOverrides` list |
| 9 | `type: number` used for integers/ids/timestamps | ~20 | `typeOverrides` |
| 10 | Permissions string vs `anyOf[string, integer]` | §3.5 | one `Permissions` type |
| 11 | `*Input` enum twins | 11 | merge |
| 12 | Open string enum without `enum` (`GuildFeatureSchema`) | 1 | extensible struct from `x-enumNames` |
| 13 | Query booleans/ints typed as strings | ~25 params | coercion rules |
| 14 | `files[0]` property; multipart schema == JSON schema | 4 ops | multipart config |
| 15 | Array-or-object response (`OAuth2ApplicationsMeResponse`) | 1 | `JsonElement` or a custom converter (or exclude `get_oauth_applications_me`; prefer `get_current_user_applications`) |
| 16 | 200 + 204 (`indicate_typing`), 200 + 202 (`search_threads`) | 2 | return `T?` / a result union |
| 17 | 7-type `anyOf` (`AuditLogChangeSchema` old/new) | 2 | `JsonElement?` |
| 18 | Description-only `{}` schemas | 8 | `JsonElement` / drop `answer_id` |
| 19 | camelCase JSON names mixed with snake_case | 12 | always `[JsonPropertyName]` |
| 20 | Ops in two tags | 18 | first tag or path-based grouping |
| 21 | `APIErrorCode` unreachable | - | `extraSchemas` |
| 22 | Huge regex `pattern` on every date-time | 38 | ignore `pattern` |
| 23 | User-flavoured schemas pulled in by bot ops (`WebAuthnAuthenticationResponse`, `SudoVerificationSchema`, `mfa_method` on `delete_guild`/`transfer_guild_ownership`/`update_guild`; `Instance*Schema` via `/.well-known`) | ~25 schemas | keep (harmless) or prune with `excludeProperties` |
| 24 | `info.version` constant `1.0.0` | - | use `/.well-known` `version` for skew messages |
| 25 | No 404s declared | all | runtime status mapping |
| 26 | Experiment-gated ops and schemas | 17 ops / 19 schemas | attribute + docs |
| 27 | Deprecated op in scope (`clear_channel_read_state`) | 1 | `[Obsolete]` |

No ref cycles, no `allOf`, no 3.0 `nullable`, no `readOnly`/`writeOnly`, no C# keyword property names, and no non-PascalCase schema names.

## 10. Diff against the reference instance (`fluxer.janha.cz`, fetched earlier)

The reference spec has 459 ops and 772 schemas. Its `info.version` is also `1.0.0`. For every in-scope op that exists on both, the operationIds and security sets are identical. No in-scope op exists only on the reference instance.

In-scope ops missing on the reference instance (polls and self-assignable roles, both newer features):

| Method | Path | operationId |
|---|---|---|
| GET | /channels/{channel_id}/polls/{message_id}/answers/{answer_id} | list_poll_answer_voters |
| POST | /channels/{channel_id}/polls/{message_id}/expire | end_poll |
| PUT | /guilds/{guild_id}/members/@me/roles/{role_id} | add_current_guild_member_role |
| DELETE | /guilds/{guild_id}/members/@me/roles/{role_id} | remove_current_guild_member_role |
| PUT | /guilds/{guild_id}/self-assignable-roles | update_guild_self_assignable_roles |

Closure schemas that differ:

| Closure schema | Official vs reference instance |
|---|---|
| ChannelPinResponse | changed props: message (desc/constraints) |
| DomainMigrationDiscoveryResponse | official adds props: moved_web_origins, passkey_migration_rp_id; required differs (+['moved_web_origins', 'passkey_migration_rp_id'] -[]) |
| ExperimentAssignmentsResponse | changed props: assignments (desc/constraints) |
| ForumThreadMessageRequest | official adds props: poll |
| GuildAuditLogEntryResponse | changed props: options (desc/constraints) |
| GuildFeatureSchema | other keys: x-enumDescriptions, x-enumNames |
| GuildOperations | bitflags: +['POLLS'] -[] |
| GuildResponse | official adds props: self_assignable_role_sections; required differs (+['self_assignable_role_sections'] -[]) |
| GuildSelfAssignableRoleResponse | missing in janha |
| GuildSelfAssignableRoleSectionListResponse | missing in janha |
| GuildSelfAssignableRoleSectionResponse | missing in janha |
| GuildSelfAssignableRoleSectionsUpdateRequest | missing in janha |
| MessagePollResponse | missing in janha |
| MessageRequestSchema | official adds props: poll |
| MessageResponseSchema | official adds props: poll; changed props: referenced_message (desc/constraints) |
| MessageSearchResultsResponse | changed props: messages: {inline object}[] -> MessageResponseSchema[] |
| MessageType | enum: official 18 vs janha 17; +[46] -[] |
| Permissions | bitflags: +['SEND_POLLS', 'SEE_VOTES_ON_ANONYMOUS_POLLS'] -[] |
| PollAnswerVotersResponse | missing in janha |
| PollCreateRequest | missing in janha |
| PollsAssignmentResponse | missing in janha |
| ProfileBadgeResponse | changed props: count (desc/constraints) |
| SelfAssignableRolesAssignmentResponse | missing in janha |
| StartForumThreadRequest | changed props: message (desc/constraints) |
| UserPrivateResponse | official adds props: extensions; changed props: premium_grace_ends_at (desc/constraints) |
| WebhookMessageRequest | official adds props: poll |
| WebhookMultipartMessageRequest | official adds props: poll |

Takeaways for the version-skew rules:
- Every difference is **additive**: new props, new enum value `MessageType` 46, new flag bits, new schemas. The one exception is `MessageSearchResultsResponse.messages`, which on the reference instance is an inline object array instead of `MessageResponseSchema[]`. The shapes are compatible.
- `GuildResponse.self_assignable_role_sections` is **required** in official and absent on the reference instance. That confirms the rule of no `required` on response models: a missing value must stay at its default without failing.
- `DomainMigrationDiscoveryResponse` (inside `/.well-known`) gained 2 required props. The discovery model must tolerate their absence.

## 11. Suggested `generator.json` seeds (derived from the above)

```jsonc
{
  "include": { "security": ["botToken"], "operationIds": ["get_well_known_fluxer", "list_instance_badges", "get_gateway_bot",
    "get_webhook_with_token", "update_webhook_with_token", "delete_webhook_with_token", "execute_webhook",
    "get_webhook_message", "edit_webhook_message", "delete_webhook_message" /*, "get_invite" */] },
  "exclude": { "operationIds": ["logout_user", "list_reaction_users" /* keep _v2 */, "preload_messages_for_channels_alt"] },
  "extraSchemas": ["APIErrorCode"],
  "eraseAliases": ["SnowflakeType", "SnowflakeStringType", "Int32Type", "SignedInt32Type", "ColorType", "NonNegativeSafeIntegerType",
    "Base64ImageType", "UsernameType", "PasswordType", "HexString16Type", "CustomBadgeCursorType", "CustomBadgePositionType",
    "MessageContentRequest", "UnsignedInt64Type", "DiscriminatorType", "*ListResponse"],
  "typeMap": { "format:snowflake": "Snowflake", "Permissions": "Permissions", "UnsignedInt64Type": "Permissions|ulong",
    "MessageNonceRequest": "MessageNonce", "GuildFeatureSchema": "GuildFeature(extensible)" },
  "snowflakeOverrides": ["GuildMemberSearchResult.id", "GuildMemberSearchResult.user_id", "GuildMemberSearchResult.role_ids[]",
    "GuildAuditLogEntryResponse.target_id", "GuildAuditLogEntryResponse.options.*_id", "GuildMemberSearchRequest.role_ids[]", "…"],
  "typeOverrides": { "GuildMemberSearchResult.joined_at": "long", "DiscoveryGuildListResponse.guilds[].member_count": "int", "…": "…" },
  "inlineAliases": { "MessageResponseSchema.referenced_message": "MessageResponseSchema", "ChannelPinResponse.message": "MessageResponseSchema" },
  "mergeEnumTwins": "*Input",
  "discriminators": {
    "PresignedAttachmentUploadResponseItem": { "property": "upload_mode" },
    "InviteMetadataResponseSchema": { "property": "type" },
    "MessageSearchResponse": { "presence": "indexing" },
    "ChannelCreateRequest": { "property": "type", "requestOnly": true }
  },
  "mergeUnion": ["ChannelUpdateRequestBody"],
  "multipart": { "send_message": "payload_json+files[n]", "edit_message": "payload_json+files[n]",
                 "start_thread": "payload_json+files[n]", "execute_webhook": "payload_json+files[n]" },
  "queryCoercions": { "string+default(true|false)": "bool", "limit|offset:string": "int" },
  "requestOptionalWrapper": "Optional<T>"
}
```
