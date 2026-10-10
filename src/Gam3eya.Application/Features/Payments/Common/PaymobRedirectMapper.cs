using System.Text.Json.Nodes;

namespace Gam3eya.Application.Features.Payments.Common
{
    /// <summary>
    /// Reshapes Paymob's flat "Transaction Response Callback" redirect
    /// query string into the same nested JSON "obj" shape the async
    /// "Transaction Processed Callback" webhook posts as its body (see
    /// HandlePaymobWebhookCommand). Paymob signs both callback types with
    /// the same HMAC secret over the same field list
    /// (PaymobPaymentGatewayService.HmacFieldOrder) - it just flattens
    /// nested field names differently for a URL: "order.id" becomes the
    /// query key "order", while "source_data.pan" keeps its dot as a
    /// literal query key name.
    ///
    /// Building this adapter once here means the redirect-confirmation
    /// endpoint (PaymentsController.ConfirmPaymobRedirect) can hand its
    /// result straight to the exact same HandlePaymobWebhookCommand the
    /// real webhook uses - one crediting code path for wallet top-ups,
    /// installment payments, and subscriptions alike, not two that could
    /// silently drift apart from each other over time.
    /// </summary>
    public static class PaymobRedirectMapper
    {
        public static string ToWebhookObjJson(IReadOnlyDictionary<string, string?> query)
        {
            var obj = new JsonObject
            {
                ["id"] = ReadNumber(query, "id"),
                ["pending"] = ReadBool(query, "pending"),
                ["amount_cents"] = ReadNumber(query, "amount_cents"),
                ["success"] = ReadBool(query, "success"),
                ["is_auth"] = ReadBool(query, "is_auth"),
                ["is_capture"] = ReadBool(query, "is_capture"),
                ["is_standalone_payment"] = ReadBool(query, "is_standalone_payment"),
                ["is_voided"] = ReadBool(query, "is_voided"),
                ["is_refunded"] = ReadBool(query, "is_refunded"),
                ["is_3d_secure"] = ReadBool(query, "is_3d_secure"),
                ["integration_id"] = ReadNumber(query, "integration_id"),
                ["has_parent_transaction"] = ReadBool(query, "has_parent_transaction"),
                ["created_at"] = ReadString(query, "created_at"),
                ["currency"] = ReadString(query, "currency"),
                ["error_occured"] = ReadBool(query, "error_occured"),
                ["owner"] = ReadNumber(query, "owner"),
                ["order"] = new JsonObject
                {
                    // "order.id" in the webhook's nested JSON becomes the
                    // flat query key "order" here - Paymob's own
                    // convention for this one field, unlike source_data's
                    // sub-fields below which keep their dot literally.
                    ["id"] = ReadNumber(query, "order", "order_id"),
                    // The intention's "special_reference" comes back to the
                    // browser as merchant_order_id (Paymob docs); the
                    // special_reference spelling is accepted defensively.
                    ["merchant_order_id"] = ReadString(query, "merchant_order_id", "special_reference"),
                },
                ["source_data"] = new JsonObject
                {
                    // Paymob's docs and its real redirect URLs have both been
                    // seen spelling these with a dot or an underscore.
                    ["pan"] = ReadString(query, "source_data.pan", "source_data_pan"),
                    ["sub_type"] = ReadString(query, "source_data.sub_type", "source_data_sub_type"),
                    ["type"] = ReadString(query, "source_data.type", "source_data_type"),
                },
            };

            return obj.ToJsonString();
        }

        // A field absent from the query string becomes an absent/null
        // JSON property rather than an exception - PaymobPaymentGatewayService's
        // ReadFieldAsHmacString already treats both as the same empty
        // string for HMAC purposes (Paymob's own behavior for fields a
        // given payment method doesn't produce, e.g. source_data on a
        // wallet payment).
        // Each reader takes one or more alternative key spellings and uses
        // the first one present - a field absent under every spelling
        // still becomes null, exactly as before.
        private static JsonNode? ReadString(IReadOnlyDictionary<string, string?> query, params string[] keys)
        {
            foreach (var key in keys)
            {
                if (query.TryGetValue(key, out var v) && v is not null)
                {
                    return JsonValue.Create(v);
                }
            }

            return null;
        }

        private static JsonNode? ReadNumber(IReadOnlyDictionary<string, string?> query, params string[] keys)
        {
            foreach (var key in keys)
            {
                if (query.TryGetValue(key, out var v) && long.TryParse(v, out var n))
                {
                    return JsonValue.Create(n);
                }
            }

            return null;
        }

        private static JsonNode? ReadBool(IReadOnlyDictionary<string, string?> query, string key) =>
            query.TryGetValue(key, out var v) && bool.TryParse(v, out var b) ? JsonValue.Create(b) : null;
    }
}
