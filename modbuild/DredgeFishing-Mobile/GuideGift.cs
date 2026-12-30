using System;
using UnityEngine;

namespace DredgeFishing
{
    // The handbook is a separate document. It never carries dex progress or accepts clue scraps.
    internal static class GuideGift
    {
        internal const string Id = "dredge_forge_guide";
        internal const int Pending = 1, Delivered = 2;
        private static bool delivering;

        internal static void Register(ModItemDirectory dir)
        {
            if (ReferenceEquals(dir, null) || dir.factoryDictionary == null || dir.Has(Id)) return;
            if (DirectoryMaster.GetFactory<GameItem>(Id) == null) dir.Add(Id, Create);
        }

        private static GameItem Create()
        {
            DredgeFishingMod.EnsureSpritePPU();
            GameItemElement book = new GameItemElement(Id, "Items/itematlas", "unknown");
            book.SetSpriteAndShapeFromMod(DredgeFishingMod.ModId, Id);
            book.SetShape(CodexBook.NewCanonicalShape());
            book.EnableTag("IS_OWNED_TAG");
            book.EnableTag("DOCUMENT");
            book.SetGameItemType("DOCUMENT");
            book.EnableTag("IMPORTANT_TAG");
            book.EnableTag("GUIDE_PAPER_TAG");
            book.EnableTag("NOT_FOR_RESALE");
            book.unitValue = 0L;
            BookHelper.InitPaperGuide(book);
            Bind(book);
            book.onLoaded = (Action<GameItem>)Delegate.Combine(book.onLoaded, (Action<GameItem>)Bind);
            try { ModHelper.SetSource(book, DredgeFishingMod.ModId, Loc.T("mod.name")); } catch { }
            return book;
        }

        private static void Bind(GameItem book)
        {
            if (book == null || book.identifier != Id) return;
            book.SetName(Loc.T("forgebook.name"));
            book.shortDescription = Loc.T("forgebook.desc");
            book.flavorText = Loc.T("forgebook.story");
            book.activateDefault = false;
            book.canActivateSlotItemFunc = (s, inv, slot) => HealthData.CanRead();
            book.mayActivateSlotItemFunc = (s, inv, slot) => HealthData.CanRead();
            book.onActivateSlotItemFunc = (s, inv, slot) => ForgeGuide.Open();
            if (book is GameItemElement view)
            {
                try { view.ValidatePartialSprite(); } catch { }
                try { view.background.image.alphaHitTestMinimumThreshold = 0f; } catch { }
            }
        }

        private static void Notify(string key)
        {
            try { StoreUIManager.Instance.Notify(Loc.T(key)); } catch { }
        }

        // The appointment and unlock alone are not visits. Called only after stock has been accepted.
        internal static void OnStocked()
        {
            if (!TideRoomState.IsReadyForSave || !DredgeMerchant.IsUnlocked() || SaveManager.IsDecoding) return;
            TryDeliver();
        }

        private static void TryDeliver()
        {
            if (delivering || TideRoomState.GuideGiftState == Delivered) return;
            delivering = true;
            GameItem book = null;
            try
            {
                var shop = EmporiumEntry.Instance;
                if (shop == null || shop.invElement == null) return;
                // The book itself also proves delivery after importing a save without the new field.
                var owned = shop.GetAllOwnedItems();
                if (owned != null)
                    foreach (GameItem it in owned)
                        if (it != null && it.identifier == Id && GeneralHelper.IsItemOwned(it))
                        {
                            TideRoomState.SetGuideGiftState(Delivered);
                            return;
                        }
                book = DirectoryMaster.Item(Id);
                if (book == null || book.identifier != Id) throw new InvalidOperationException("guide factory unavailable");
                GeneralHelper.SetItemOwned(book, true);
                GraphUtils.TryAcceptAll(shop.invElement, book);
                if (book.parentInventory == shop.invElement)
                {
                    TideRoomState.SetGuideGiftState(Delivered);
                    Notify("forgebook.received");
                    return;
                }
                TideRoomState.SetGuideGiftState(Pending);
                Notify("forgebook.noSpace");
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[DredgeFishing] handbook delivery deferred: " + ex.Message);
                TideRoomState.SetGuideGiftState(Pending);
            }
            finally
            {
                if (book != null && book.parentInventory == null) { try { book.Destroy(); } catch { } }
                delivering = false;
            }
        }
    }
}
