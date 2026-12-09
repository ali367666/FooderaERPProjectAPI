'use client';

import { useEffect, useMemo, useState } from 'react';
import { SummaryCard } from '@/components/summary-card';
import StoreDashboardOverview from '@/components/store/dashboard-overview';
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card';
import { Badge } from '@/components/ui/badge';
import { Button } from '@/components/ui/button';
import { PendingApprovalsWidget } from '@/components/pending-approvals-widget';
import { InventoryAlertsWidget } from '@/components/inventory-alerts-widget';
import { SystemActivityWidget } from '@/components/system-activity-widget';
import { ERPQuickActionsWidget } from '@/components/erp-quick-actions-widget';
import {
  LineChart,
  Line,
  XAxis,
  YAxis,
  CartesianGrid,
  Tooltip,
  Legend,
  ResponsiveContainer,
  PieChart,
  Pie,
  Cell,
} from 'recharts';
import { Calendar, TrendingUp, Package, AlertTriangle } from 'lucide-react';
import { toast } from 'sonner';
import { toDateInputValue } from '@/lib/report-period';
import { useSelectedCompany } from '@/contexts/selected-company-context';
import { resolveCompanyId } from '@/lib/resolve-company-id';
import { getWarehouses } from '@/lib/services/warehouse-service';
import {
  searchWarehouseStockBalancesForAllCompanies,
  type WarehouseStockBalanceRow,
} from '@/lib/services/warehouse-stock-balance-service';
import {
  getStockItemsForAllCompanies,
  type StockItem,
} from '@/lib/services/stock-item-service';
import {
  getAllStockCategoriesForAllCompanies,
  type StockCategory,
} from '@/lib/services/stock-category-service';
import {
  searchStockMovementsForAllCompanies,
  type StockMovementRow,
} from '@/lib/services/stock-movement-service';
import { formatUnit } from '@/lib/format-unit';
import {
  getStockRequests,
  approveStockRequest,
  rejectStockRequest,
  StockRequestStatus,
  type StockRequestDto,
} from '@/lib/services/stock-request-service';
import { getOrders, type OrderDto } from '@/lib/services/order-service';
import {
  type DashboardInventoryAlert,
  type DashboardPendingApproval,
  type DashboardRecentActivity,
} from '@/lib/dashboard-types';

const CHART_COLORS = ['#0f3d2e', '#556b3f', '#d97706', '#059669', '#84cc16', '#0891b2'];

type DashboardData = {
  pendingApprovalsCount: number;
  criticalAlertsCount: number;
  inventoryInStockCount: number;
  totalInventoryItemsCount: number;
  lowStockCount: number;
  pendingApprovals: DashboardPendingApproval[];
  inventoryAlerts: DashboardInventoryAlert[];
  recentActivities: DashboardRecentActivity[];
  stockMovementsByDay: { date: string; received: number; issued: number }[];
  orderStatusDistribution: { status: string; count: number }[];
  inventoryByCategory: { categoryName: string; quantity: number }[];
  topItemsByStock: { id: number; name: string; sku: string; quantity: number; unit: string }[];
};

const EMPTY_DASHBOARD_DATA: DashboardData = {
  pendingApprovalsCount: 0,
  criticalAlertsCount: 0,
  inventoryInStockCount: 0,
  totalInventoryItemsCount: 0,
  lowStockCount: 0,
  pendingApprovals: [],
  inventoryAlerts: [],
  recentActivities: [],
  stockMovementsByDay: [],
  orderStatusDistribution: [],
  inventoryByCategory: [],
  topItemsByStock: [],
};

const STATUS_LABELS_AZ: Record<string, string> = {
  open: 'Açıq',
  pending: 'Gözləmədə',
  draft: 'Qaralama',
  submitted: 'Göndərilib',
  approved: 'Təsdiqlənib',
  rejected: 'Rədd edilib',
  cancelled: 'Ləğv edilib',
  canceled: 'Ləğv edilib',
  completed: 'Tamamlanıb',
  fulfilled: 'İcra edilib',
  inprogress: 'İcrada',
  preparing: 'Hazırlanır',
  ready: 'Hazırdır',
  served: 'Verilib',
  paid: 'Ödənilib',
  closed: 'Bağlanıb',
  delivered: 'Çatdırılıb',
  confirmed: 'Təsdiqlənib',
};

function formatStatusLabel(status: string): string {
  const key = status.replace(/[\s_-]/g, '').toLowerCase();
  if (STATUS_LABELS_AZ[key]) return STATUS_LABELS_AZ[key];
  return status
    .replace(/_/g, ' ')
    .replace(/([a-z])([A-Z])/g, '$1 $2')
    .replace(/\b\w/g, (char) => char.toUpperCase());
}

export default function DashboardPage() {
  const [timeFilter, setTimeFilter] = useState<'7d' | '30d'>('7d');
  const [dashboardData, setDashboardData] = useState<DashboardData>(EMPTY_DASHBOARD_DATA);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [reloadToken, setReloadToken] = useState(0);
  const { companies, selectedCompanyId } = useSelectedCompany();

  const days = timeFilter === '7d' ? 7 : 30;

  useEffect(() => {
    let cancelled = false;

    async function loadDashboard() {
      try {
        setLoading(true);
        setError(null);
        // Cross-company listing (GET /companies) needs Company.View, which a regular tenant Admin
        // doesn't have by default — fall back to their own company instead of failing the whole
        // dashboard when the cross-company list from context is empty.
        let companyIds = companies.map((company) => company.id);
        if (companyIds.length === 0) {
          try {
            companyIds = [resolveCompanyId()];
          } catch {
            companyIds = [];
          }
        }
        if (companyIds.length === 0) {
          setDashboardData(EMPTY_DASHBOARD_DATA);
          return;
        }

        const movementsFrom = new Date();
        movementsFrom.setHours(0, 0, 0, 0);
        movementsFrom.setDate(movementsFrom.getDate() - (days - 1));
        const movementsFromUtc = movementsFrom.toISOString();

        const [
          warehouses,
          warehouseStocks,
          stockItems,
          stockCategories,
          stockMovements,
          stockRequests,
          orders,
        ] = await Promise.all([
          getWarehouses(),
          searchWarehouseStockBalancesForAllCompanies(companyIds),
          getStockItemsForAllCompanies(companyIds),
          getAllStockCategoriesForAllCompanies(companyIds),
          // Only the days the dashboard shows; the whole movement history is not needed here.
          searchStockMovementsForAllCompanies(companyIds, undefined, movementsFromUtc),
          getStockRequests(),
          // The orders of the shown days; the dashboard does not need the whole history.
          getOrders({ openedFromUtc: movementsFromUtc }),
        ]);

        const filtered = buildDashboardData({
          days,
          selectedCompanyId,
          warehouses,
          warehouseStocks,
          stockItems,
          stockCategories,
          stockMovements,
          stockRequests,
          orders,
        });

        if (!cancelled) {
          setDashboardData(filtered);
        }
      } catch (err) {
        if (!cancelled) {
          setError(err instanceof Error ? err.message : 'İdarə paneli məlumatları yüklənmədi');
          setDashboardData(EMPTY_DASHBOARD_DATA);
        }
      } finally {
        if (!cancelled) {
          setLoading(false);
        }
      }
    }

    void loadDashboard();

    return () => {
      cancelled = true;
    };
  }, [days, reloadToken, selectedCompanyId, companies]);

  const decide = async (approval: DashboardPendingApproval, action: (id: number) => Promise<unknown>) => {
    const id = Number(approval.id.split('-').pop());
    if (approval.type !== 'stock_request' || !Number.isFinite(id)) return;
    try {
      await action(id);
    } catch (e) {
      toast.error(e instanceof Error ? e.message : 'Sorğu yerinə yetirilmədi.');
    }
    // Also after a failure: somebody else may have decided it already.
    setReloadToken((value) => value + 1);
  };

  const stockMovementData = useMemo(() =>
      dashboardData.stockMovementsByDay.map((item) => ({
        date: new Date(item.date).toLocaleDateString(undefined, {
          month: 'short',
          day: 'numeric',
        }),
        received: item.received,
        issued: item.issued,
      })),
    [dashboardData.stockMovementsByDay]);

  const orderStatusData = useMemo(
    () =>
      dashboardData.orderStatusDistribution.map((item) => ({
        name: formatStatusLabel(item.status),
        value: item.count,
      })),
    [dashboardData.orderStatusDistribution],
  );

  const inventoryByCategoryData = useMemo(
    () =>
      dashboardData.inventoryByCategory.map((item, index) => ({
        name: item.categoryName,
        value: item.quantity,
        fill: CHART_COLORS[index % CHART_COLORS.length],
      })),
    [dashboardData.inventoryByCategory],
  );

  const maxTopItemQuantity = useMemo(
    () => Math.max(...dashboardData.topItemsByStock.map((item) => item.quantity), 0),
    [dashboardData.topItemsByStock],
  );

  const isEmpty = useMemo(
    () =>
      dashboardData.pendingApprovalsCount === 0 &&
      dashboardData.criticalAlertsCount === 0 &&
      dashboardData.inventoryInStockCount === 0 &&
      dashboardData.totalInventoryItemsCount === 0 &&
      dashboardData.lowStockCount === 0 &&
      dashboardData.pendingApprovals.length === 0 &&
      dashboardData.inventoryAlerts.length === 0 &&
      dashboardData.recentActivities.length === 0 &&
      dashboardData.stockMovementsByDay.every((item) => item.received === 0 && item.issued === 0) &&
      dashboardData.orderStatusDistribution.length === 0 &&
      dashboardData.inventoryByCategory.length === 0 &&
      dashboardData.topItemsByStock.length === 0,
    [dashboardData],
  );

  const renderEmptyChart = (message: string) => (
    <div className="flex h-[300px] items-center justify-center text-sm text-muted-foreground">
      {message}
    </div>
  );

  return (
    <div className="space-y-6">
      <StoreDashboardOverview />
      <div className="flex items-center justify-between">
        <div>
          <h1 className="text-3xl font-bold">Əməliyyatlar paneli</h1>
          <p className="text-muted-foreground mt-1">
            ERP sisteminin real vaxt icmalı və iş axınlarının idarə edilməsi
          </p>
        </div>
        <div className="flex gap-2">
          <Button
            variant={timeFilter === '7d' ? 'default' : 'outline'}
            size="sm"
            onClick={() => setTimeFilter('7d')}
            className="gap-2"
          >
            <Calendar className="w-4 h-4" />
            Son 7 gün
          </Button>
          <Button
            variant={timeFilter === '30d' ? 'default' : 'outline'}
            size="sm"
            onClick={() => setTimeFilter('30d')}
          >
            Son 30 gün
          </Button>
        </div>
      </div>

      {loading ? (
        <Card>
          <CardContent className="py-12 text-center text-muted-foreground">
            İdarə paneli məlumatları yüklənir...
          </CardContent>
        </Card>
      ) : error ? (
        <Card>
          <CardHeader>
            <CardTitle>İdarə paneli yüklənmədi</CardTitle>
            <CardDescription>{error}</CardDescription>
          </CardHeader>
          <CardContent>
            <Button onClick={() => setReloadToken((value) => value + 1)}>Yenidən cəhd et</Button>
          </CardContent>
        </Card>
      ) : isEmpty ? (
        <Card>
          <CardHeader>
            <CardTitle>İdarə paneli üçün məlumat yoxdur</CardTitle>
            <CardDescription>
              {selectedCompanyId == null
                ? 'Seçilmiş tarix aralığında heç bir fəaliyyət tapılmadı.'
                : 'Seçilmiş tarix aralığında bu şirkət üçün məlumat yoxdur.'}
            </CardDescription>
          </CardHeader>
        </Card>
      ) : (
        <>
          <div className="grid grid-cols-1 md:grid-cols-2 lg:grid-cols-4 gap-4">
            <SummaryCard
              title="Təsdiq gözləyənlər"
              value={dashboardData.pendingApprovalsCount}
              icon={AlertTriangle}
              description="Əməliyyat tələb edir"
            />
            <SummaryCard
              title="Kritik xəbərdarlıqlar"
              value={dashboardData.criticalAlertsCount}
              icon={AlertTriangle}
              description="Risk altında olan ehtiyat"
            />
            <SummaryCard
              title="Ehtiyat vəziyyəti"
              value={`${dashboardData.inventoryInStockCount}/${dashboardData.totalInventoryItemsCount}`}
              icon={Package}
              description="Stokda olan mallar"
            />
            <SummaryCard
              title="Az qalan stok"
              value={dashboardData.lowStockCount}
              icon={TrendingUp}
              description="Ehtiyata nəzarət"
            />
          </div>

          <div className="grid grid-cols-1 lg:grid-cols-3 gap-6">
            <div className="lg:col-span-2">
              <PendingApprovalsWidget
                approvals={dashboardData.pendingApprovals}
                onApprove={(approval) => decide(approval, approveStockRequest)}
                onReject={(approval) => decide(approval, rejectStockRequest)}
              />
            </div>

            <div>
              <ERPQuickActionsWidget />
            </div>
          </div>

          <div className="grid grid-cols-1 lg:grid-cols-3 gap-6">
            <InventoryAlertsWidget alerts={dashboardData.inventoryAlerts} />
            <div className="lg:col-span-2">
              <SystemActivityWidget activities={dashboardData.recentActivities} />
            </div>
          </div>

          <div className="grid grid-cols-1 lg:grid-cols-2 gap-6">
            <Card>
              <CardHeader>
                <CardTitle className="flex items-center gap-2">
                  <TrendingUp className="w-5 h-5 text-primary" />
                  Stok hərəkətləri
                </CardTitle>
                <CardDescription>
                  {timeFilter === '7d' ? 'Son 7 gün' : 'Son 30 gün'} - Mədaxil və məxaric
                </CardDescription>
              </CardHeader>
              <CardContent>
                {stockMovementData.length === 0 ? (
                  renderEmptyChart('Bu dövr üçün stok hərəkəti yoxdur')
                ) : (
                  <ResponsiveContainer width="100%" height={300}>
                    <LineChart data={stockMovementData}>
                      <CartesianGrid strokeDasharray="3 3" />
                      <XAxis dataKey="date" />
                      <YAxis />
                      <Tooltip
                        contentStyle={{
                          backgroundColor: 'var(--card)',
                          border: '1px solid var(--border)',
                        }}
                      />
                      <Legend />
                      <Line
                        type="monotone"
                        dataKey="received"
                        stroke="#0f3d2e"
                        strokeWidth={2}
                        name="Mədaxil"
                        dot={{ fill: '#0f3d2e', r: 4 }}
                      />
                      <Line
                        type="monotone"
                        dataKey="issued"
                        stroke="#d97706"
                        strokeWidth={2}
                        name="Məxaric"
                        dot={{ fill: '#d97706', r: 4 }}
                      />
                    </LineChart>
                  </ResponsiveContainer>
                )}
              </CardContent>
            </Card>

            <Card>
              <CardHeader>
                <CardTitle className="flex items-center gap-2">
                  <Package className="w-5 h-5 text-primary" />
                  Sifarişlərin status üzrə bölgüsü
                </CardTitle>
                <CardDescription>
                  Sistemdəki bütün sifarişlərin cari statusu
                </CardDescription>
              </CardHeader>
              <CardContent>
                {orderStatusData.length === 0 ? (
                  renderEmptyChart('Bu dövr üçün sifariş tapılmadı')
                ) : (
                  <div className="flex items-center justify-center">
                    <ResponsiveContainer width="100%" height={300}>
                      <PieChart>
                        <Pie
                          data={orderStatusData}
                          cx="50%"
                          cy="50%"
                          labelLine={false}
                          label={({ name, value }) => `${name}: ${value}`}
                          outerRadius={100}
                          fill="#8884d8"
                          dataKey="value"
                        >
                          {orderStatusData.map((_, index) => (
                            <Cell key={`order-status-${index}`} fill={CHART_COLORS[index % CHART_COLORS.length]} />
                          ))}
                        </Pie>
                        <Tooltip
                          contentStyle={{
                            backgroundColor: 'var(--card)',
                            border: '1px solid var(--border)',
                          }}
                        />
                      </PieChart>
                    </ResponsiveContainer>
                  </div>
                )}
              </CardContent>
            </Card>

            <Card>
              <CardHeader>
                <CardTitle className="flex items-center gap-2">
                  <Package className="w-5 h-5 text-primary" />
                  Kateqoriyalar üzrə ehtiyat
                </CardTitle>
                <CardDescription>
                  Malların kateqoriyalar üzrə bölgüsü
                </CardDescription>
              </CardHeader>
              <CardContent>
                {inventoryByCategoryData.length === 0 ? (
                  renderEmptyChart('Kateqoriyalar üzrə ehtiyat məlumatı yoxdur')
                ) : (
                  <ResponsiveContainer width="100%" height={300}>
                    <PieChart>
                      <Pie
                        data={inventoryByCategoryData}
                        cx="50%"
                        cy="50%"
                        labelLine={false}
                        label={({ name, value }) => `${name}: ${value}`}
                        outerRadius={100}
                        fill="#8884d8"
                        dataKey="value"
                      >
                        {inventoryByCategoryData.map((entry, index) => (
                          <Cell key={`inventory-category-${entry.name}-${index}`} fill={entry.fill} />
                        ))}
                      </Pie>
                      <Tooltip
                        contentStyle={{
                          backgroundColor: 'var(--card)',
                          border: '1px solid var(--border)',
                        }}
                      />
                    </PieChart>
                  </ResponsiveContainer>
                )}
              </CardContent>
            </Card>

            <Card>
              <CardHeader>
                <CardTitle className="flex items-center gap-2">
                  <TrendingUp className="w-5 h-5 text-primary" />
                  Stoku ən çox olan mallar
                </CardTitle>
                <CardDescription>
                  Bütün mallar arasında ən yüksək ehtiyat səviyyəsi
                </CardDescription>
              </CardHeader>
              <CardContent>
                {dashboardData.topItemsByStock.length === 0 ? (
                  <div className="py-8 text-center text-muted-foreground">
                    Ehtiyatda mal yoxdur
                  </div>
                ) : (
                  <div className="space-y-4">
                    {dashboardData.topItemsByStock.map((item) => (
                      <div key={item.id} className="space-y-2">
                        <div className="flex items-center justify-between">
                          <div>
                            <p className="font-medium text-sm">{item.name}</p>
                            <p className="text-xs text-muted-foreground">{item.sku}</p>
                          </div>
                          <Badge variant="secondary">
                            {item.quantity} {item.unit}
                          </Badge>
                        </div>
                        <div className="w-full bg-gray-200 rounded-full h-2">
                          <div
                            className="h-2 rounded-full bg-primary"
                            style={{
                              width: `${maxTopItemQuantity > 0 ? (item.quantity / maxTopItemQuantity) * 100 : 0}%`,
                            }}
                          ></div>
                        </div>
                      </div>
                    ))}
                  </div>
                )}
              </CardContent>
            </Card>
          </div>
        </>
      )}
    </div>
  );
}

function buildDashboardData(input: {
  days: number;
  selectedCompanyId: number | null;
  warehouses: Awaited<ReturnType<typeof getWarehouses>>;
  warehouseStocks: WarehouseStockBalanceRow[];
  stockItems: StockItem[];
  stockCategories: StockCategory[];
  stockMovements: StockMovementRow[];
  stockRequests: StockRequestDto[];
  orders: OrderDto[];
}): DashboardData {
  const {
    days,
    selectedCompanyId,
    warehouses,
    warehouseStocks,
    stockItems,
    stockCategories,
    stockMovements,
    stockRequests,
    orders,
  } = input;

  const warehouseById = new Map(warehouses.map((warehouse) => [warehouse.id, warehouse]));
  const stockItemById = new Map(stockItems.map((stockItem) => [stockItem.id, stockItem]));
  const categoryById = new Map(stockCategories.map((category) => [category.id, category]));
  const selectedWarehouseIds = new Set(
    selectedCompanyId == null
      ? warehouses.map((warehouse) => warehouse.id)
      : warehouses.filter((warehouse) => warehouse.companyId === selectedCompanyId).map((warehouse) => warehouse.id),
  );

  const isCompanyVisible = (companyId: number | null | undefined): boolean =>
    selectedCompanyId == null || (companyId ?? 0) === selectedCompanyId;

  const visibleWarehouseStocks = warehouseStocks.filter(
    (stock) =>
      selectedWarehouseIds.has(stock.warehouseId) ||
      isCompanyVisible(stock.companyId),
  );

  const visibleStockItems = stockItems.filter((item) => isCompanyVisible(item.companyId));
  const visibleStockRequests = stockRequests.filter((request) => {
    if (isCompanyVisible(request.companyId)) return true;
    return selectedWarehouseIds.has(request.requestingWarehouseId) || selectedWarehouseIds.has(request.supplyingWarehouseId);
  });
  const visibleOrders = orders.filter((order) => isCompanyVisible(order.companyId));

  const now = new Date();
  const rangeStart = new Date(now);
  rangeStart.setHours(0, 0, 0, 0);
  rangeStart.setDate(rangeStart.getDate() - (days - 1));

  const visibleStockMovements = stockMovements.filter((movement) => {
    if (!isCompanyVisible(movement.companyId)) return false;
    const movementDate = new Date(movement.movementDate);
    return movementDate >= rangeStart;
  });

  const getThreshold = (stock: WarehouseStockBalanceRow): number => {
    const threshold = stock.minimumQuantity ?? stock.reorderLevel ?? 0;
    return Number.isFinite(threshold) ? threshold : 0;
  };

  const inventoryAlerts: DashboardInventoryAlert[] = visibleWarehouseStocks
    .filter((stock) => stock.quantity <= getThreshold(stock))
    .map((stock) => ({
      id: stock.id,
      itemName: stock.stockItemName,
      sku: stockItemById.get(stock.stockItemId)?.barcode ?? `ITEM-${stock.stockItemId}`,
      currentStock: stock.quantity,
      minimumStock: getThreshold(stock),
      alertType: (stock.quantity <= 0 ? 'critical' : 'low_stock') as DashboardInventoryAlert['alertType'],
      unit: stock.unitLabel,
    }))
    .sort((a, b) => a.currentStock - b.currentStock);

  const pendingApprovals: DashboardPendingApproval[] = [
    ...visibleStockRequests
      .filter((request) => request.status === StockRequestStatus.Submitted)
      .map((request) => ({
        id: `stock-request-${request.id}`,
        type: 'stock_request' as const,
        title: `Stok sorğusu #${request.id}`,
        createdBy: request.requestingWarehouseName || 'Anbar',
        status: 'pending' as const,
        createdAt: request.createdAtUtc ?? new Date().toISOString(),
        items: request.lines.slice(0, 3).map((line) => line.stockItemName).join(', ') || null,
        quantity: request.lines.reduce((sum, line) => sum + line.quantity, 0),
        actionable: true,
      })),
    ...visibleOrders
      .filter((order) => order.status === 'draft')
      .map((order) => ({
        id: `order-${order.id}`,
        type: 'order' as const,
        title: `Sifariş ${order.orderNumber}`,
        createdBy: order.waiterName ?? 'Sifariş axını',
        status: 'pending' as const,
        createdAt: order.openedAt,
        items: null,
        quantity: null,
        actionable: false,
      })),
  ]
    .sort((a, b) => new Date(b.createdAt).getTime() - new Date(a.createdAt).getTime())
    .slice(0, 10);

  const recentActivities: DashboardRecentActivity[] = [
    ...visibleStockMovements.map((movement) => ({
      id: `stock-movement-${movement.id}`,
      type: 'stock_movement' as const,
      description: movement.movementType,
      details: (() => {
        const u = formatUnit(movement.stockItemUnit ?? undefined);
        const qty = u ? `${movement.quantity} ${u}` : String(movement.quantity);
        return `${movement.stockItemName} - ${qty}`;
      })(),
      user: movement.warehouseName || movement.fromWarehouseName || movement.toWarehouseName || 'Sistem',
      timestamp: movement.movementDate,
      status: 'completed' as const,
    })),
    ...visibleOrders.map((order) => ({
      id: `order-${order.id}`,
      type: 'order_update' as const,
      description: `Sifariş ${order.orderNumber} ${formatStatusLabel(order.status)}`,
      details: order.restaurantName ?? 'Restoran sifarişi',
      user: order.waiterName ?? 'Sistem',
      timestamp: order.openedAt,
      status: (order.status === 'paid' || order.status === 'served' ? 'completed' : 'in_progress') as DashboardRecentActivity['status'],
    })),
    ...visibleStockRequests.map((request) => ({
      id: `stock-request-${request.id}`,
      type: 'approval' as const,
      description: `Stok sorğusu #${request.id} ${formatStatusLabel(String(request.status))}`,
      details: `${request.requestingWarehouseName} -> ${request.supplyingWarehouseName}`,
      user: request.requestingWarehouseName || 'Sistem',
      timestamp: request.createdAtUtc ?? new Date().toISOString(),
      status: (request.status === StockRequestStatus.Approved ? 'completed' : 'pending') as DashboardRecentActivity['status'],
    })),
  ]
    .sort((a, b) => new Date(b.timestamp).getTime() - new Date(a.timestamp).getTime())
    .slice(0, 10);

  const stockMovementsByDay = Array.from({ length: days }, (_, index) => {
    const date = new Date(rangeStart);
    date.setDate(rangeStart.getDate() + index);
    // The user's own calendar day on both sides: the UTC date of a local midnight is the day before east of Greenwich.
    const dateKey = toDateInputValue(date);
    const dayRows = visibleStockMovements.filter(
      (movement) => toDateInputValue(new Date(movement.movementDate)) === dateKey,
    );
    return {
      date: date.toISOString(),
      received: dayRows
        .filter((movement) =>
          movement.movementType.toLowerCase().includes('in') ||
          movement.movementType.toLowerCase().includes('received'),
        )
        .reduce((sum, movement) => sum + movement.quantity, 0),
      issued: dayRows
        .filter((movement) =>
          movement.movementType.toLowerCase().includes('out') ||
          movement.movementType.toLowerCase().includes('issued'),
        )
        .reduce((sum, movement) => sum + movement.quantity, 0),
    };
  });

  const orderStatusDistribution = Object.entries(
    visibleOrders.reduce<Record<string, number>>((acc, order) => {
      acc[order.status] = (acc[order.status] ?? 0) + 1;
      return acc;
    }, {}),
  ).map(([status, count]) => ({ status, count }));

  const inventoryByCategory = Object.entries(
    visibleWarehouseStocks.reduce<Record<string, number>>((acc, stock) => {
      const stockItem = stockItemById.get(stock.stockItemId);
      const categoryName = stockItem
        ? categoryById.get(stockItem.categoryId)?.name ?? stockItem.categoryName ?? 'Kateqoriyasız'
        : 'Kateqoriyasız';
      acc[categoryName] = (acc[categoryName] ?? 0) + stock.quantity;
      return acc;
    }, {}),
  )
    .map(([categoryName, quantity]) => ({ categoryName, quantity }))
    .sort((a, b) => b.quantity - a.quantity);

  const topItemsByStock = Object.values(
    visibleWarehouseStocks.reduce<Record<number, { id: number; name: string; sku: string; quantity: number; unit: string }>>(
      (acc, stock) => {
        const stockItem = stockItemById.get(stock.stockItemId);
        const existing = acc[stock.stockItemId] ?? {
          id: stock.stockItemId,
          name: stock.stockItemName,
          sku: stockItem?.barcode ?? `ITEM-${stock.stockItemId}`,
          quantity: 0,
          unit: stock.unitLabel,
        };
        existing.quantity += stock.quantity;
        acc[stock.stockItemId] = existing;
        return acc;
      },
      {},
    ),
  )
    .sort((a, b) => b.quantity - a.quantity)
    .slice(0, 5);

  return {
    pendingApprovalsCount: pendingApprovals.length,
    criticalAlertsCount: inventoryAlerts.filter((alert) => alert.alertType === 'critical').length,
    inventoryInStockCount: visibleWarehouseStocks.filter((stock) => stock.quantity > 0).length,
    totalInventoryItemsCount: visibleStockItems.length,
    lowStockCount: inventoryAlerts.length,
    pendingApprovals,
    inventoryAlerts,
    recentActivities,
    stockMovementsByDay,
    orderStatusDistribution,
    inventoryByCategory,
    topItemsByStock,
  };
}
