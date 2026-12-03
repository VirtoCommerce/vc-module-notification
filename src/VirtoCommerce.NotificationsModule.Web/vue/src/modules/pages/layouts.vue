<template>
  <VcBlade
    :title="$t('NOTIFICATIONS.PAGES.LAYOUTS.TITLE')"
    :toolbar-items="bladeToolbar"
    :loading="loading"
    width="50%"
  >
    <VcDataTable
      v-model:search-value="searchValue"
      v-model:selection="selection"
      selection-mode="multiple"
      :items="items"
      :total-count="totalCount"
      :pagination="pagination"
      :searchable="true"
      :state-key="'NOTIFICATION_LAYOUTS'"
      :active-item-id="activeChildParam"
      :empty-state="{ icon: 'lucide-layout-template', title: $t('NOTIFICATIONS.PAGES.LAYOUTS.EMPTY') }"
      @row-click="(e: { data: NotificationLayout }) => open(e.data)"
      @pagination-click="pagination.goToPage"
    >
      <VcColumn
        id="name"
        :title="$t('NOTIFICATIONS.PAGES.LAYOUTS.COLUMNS.NAME')"
        body-class="ntf-list__name"
        always-visible
      />
      <VcColumn
        id="isDefault"
        :title="$t('NOTIFICATIONS.PAGES.LAYOUTS.COLUMNS.DEFAULT')"
      >
        <template #body="{ data }">
          <VcStatus
            v-if="data.isDefault"
            variant="success"
            >{{ $t("NOTIFICATIONS.PAGES.LAYOUTS.DEFAULT") }}</VcStatus
          >
        </template>
      </VcColumn>
      <VcColumn
        id="modifiedDate"
        :title="$t('NOTIFICATIONS.PAGES.TEMPLATES.COLUMNS.MODIFIED')"
        type="datetime"
      />
    </VcDataTable>
  </VcBlade>
</template>

<script setup lang="ts">
import { useAsync, useBlade, useDataTablePagination, useFunctions, useLoading, useTableSearch } from "@vc-shell/framework";
import { useListToolbar } from "../listToolbar";
import { VcBlade, VcColumn, VcDataTable, VcStatus } from "@vc-shell/framework/ui";
import { onMounted, ref, watch } from "vue";
import type { NotificationLayout } from "../../api_client/virtocommerce.notifications";
import { useNotificationClients } from "../api";

defineBlade({
  url: "/notification-layouts",
  name: "NotificationLayouts",
  permissions: ["notifications:read"],
});

const PAGE_SIZE = 20;

const { openBlade, exposeToChildren, closeChildren, activeChildParam } = useBlade();
const { debounce } = useFunctions();
const clients = useNotificationClients();

const items = ref<NotificationLayout[]>([]);
const selection = ref<NotificationLayout[]>([]);
const totalCount = ref(0);
const { searchValue } = useTableSearch({ stateKey: "NOTIFICATION_LAYOUTS" });
const pagination = useDataTablePagination({ stateKey: "NOTIFICATION_LAYOUTS", pageSize: PAGE_SIZE, totalCount });

const { loading: loadLoading, action: load } = useAsync(async () => {
  const result = await (await clients.layouts()).searchNotificationLayouts({
    keyword: searchValue.value || undefined,
    sort: "name",
    skip: pagination.skip,
    take: PAGE_SIZE,
  });
  items.value = result.results ?? [];
  totalCount.value = result.totalCount ?? 0;
  selection.value = [];
});

function open(layout?: NotificationLayout) {
  openBlade({ name: "NotificationLayoutDetails", param: layout?.id });
}

const { loading: removeLoading, action: removeSelected } = useAsync(async () => {
  await (await clients.layouts()).deleteNotificationLayout(selection.value.map((x) => x.id!));
  await load();
});

const loading = useLoading(loadLoading, removeLoading);

const bladeToolbar = useListToolbar({
  selection,
  load,
  add: () => open(),
  removeSelected,
  closeChildren,
  permissions: { create: "notifications:create", delete: "notifications:delete" },
  deleteConfirmation: "NOTIFICATIONS.ALERTS.DELETE_LAYOUTS",
});

watch(searchValue, () => pagination.setPage(1));
watch([searchValue, () => pagination.skip], debounce(load, 300));
onMounted(load);

exposeToChildren({ reload: load });
</script>
