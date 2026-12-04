import { usePopup, type IBladeToolbar } from "@vc-shell/framework";
import { computed, ref, type Ref } from "vue";
import { useI18n } from "vue-i18n";

// Refresh, Add and Delete of the templates and layouts lists. Delete asks about an open child with unsaved
// changes first (kept open: nothing is deleted), then for the confirmation.
export function useListToolbar(o: {
  selection: Ref<unknown[]>;
  load: () => unknown;
  add: () => unknown;
  removeSelected: () => Promise<unknown>;
  closeChildren: (action: () => Promise<void>) => Promise<unknown>;
  permissions: { create: string; delete: string };
  deleteConfirmation: string;
}) {
  const { t } = useI18n({ useScope: "global" });
  const { showConfirmation } = usePopup();

  const remove = () =>
    o.closeChildren(async () => {
      if (!(await showConfirmation(t(o.deleteConfirmation, { count: o.selection.value.length })))) return;
      await o.removeSelected();
    });

  return ref<IBladeToolbar[]>([
    { id: "refresh", title: t("NOTIFICATIONS.TOOLBAR.REFRESH"), icon: "lucide-refresh-cw", clickHandler: () => o.load() },
    { id: "add", title: t("NOTIFICATIONS.TOOLBAR.ADD"), icon: "lucide-plus", permissions: [o.permissions.create], clickHandler: () => o.add() },
    {
      id: "delete",
      title: t("NOTIFICATIONS.TOOLBAR.DELETE"),
      icon: "lucide-trash-2",
      permissions: [o.permissions.delete],
      disabled: computed(() => !o.selection.value.length),
      clickHandler: remove,
    },
  ]);
}
